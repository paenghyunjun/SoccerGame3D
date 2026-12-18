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
        private UnityEngine.UI.Image _titleCardCurrentBg;
        private UnityEngine.UI.Image _titleCardLegendsBg;
        private UnityEngine.UI.Image _titleCardCurrentBorder;
        private UnityEngine.UI.Image _titleCardLegendsBorder;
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
        private readonly UnityEngine.UI.Image[] _rosterRowPosBgs = new UnityEngine.UI.Image[11];
        private readonly UnityEngine.UI.Text[] _rosterRowPosTexts = new UnityEngine.UI.Text[11];
        private readonly UnityEngine.UI.Text[] _rosterRowOvrTexts = new UnityEngine.UI.Text[11];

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

        // 하단 좌측(블루 1P 커서) / 우측(레드 AI 커서) FC 온라인 슬림 선수 카드 (이름 + 스테미나 + 슛 파워 게이지)
        private UnityEngine.UI.Image _leftCursorPosBg;
        private UnityEngine.UI.Text _leftCursorPosText;
        private UnityEngine.UI.Text _leftCursorNameText;
        private UnityEngine.UI.Text _leftCursorMetaText;
        private UnityEngine.UI.Image _leftStaminaFill;
        private UnityEngine.UI.Image _leftPowerFill;
        private UnityEngine.UI.Image _leftCursorBorderBar;
        private UnityEngine.UI.Text _leftCrestLabel;
        private UnityEngine.UI.Image _leftSkillAccentBar;
        private UnityEngine.UI.Text _leftSkillText;

        private UnityEngine.UI.Image _rightCursorPosBg;
        private UnityEngine.UI.Text _rightCursorPosText;
        private UnityEngine.UI.Text _rightCursorNameText;
        private UnityEngine.UI.Text _rightCursorMetaText;
        private UnityEngine.UI.Image _rightStaminaFill;
        private UnityEngine.UI.Image _rightPowerFill;
        private UnityEngine.UI.Image _rightCursorBorderBar;
        private UnityEngine.UI.Text _rightCrestLabel;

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
        private SoccerPlayerController _cachedOverheadHuman;

        // 조작법 토글 오버레이 ([H] 키 또는 우측 상단 버튼으로 열기/닫기)
        private GameObject _controlsGuidePanel;

        // FC 온라인 미니멀 퀵 전술 피드백 (평상시 숨김, 전술 변경·호출·침투 발동 시에만 잠깐 표시!)
        private GameObject _quickCalloutRoot;
        private UnityEngine.UI.Image _quickCalloutAccentImg;
        private UnityEngine.UI.Text _quickCalloutText;
        private float _quickCalloutTimer;
        private int _lastTacticsMentality = int.MinValue;
        private bool _lastTacticsOffsideTrap;
        private bool _lastTacticsTeamPress;
        private string _lastTacticsFormation;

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
        private const float MinimapPitchWidthPx = 268f;
        private const float MinimapPitchHeightPx = 152f;

        // 직접 프리킥 전용 조준 에임 & 안내 HUD (EA FC / FIFA 24~25 스타일)
        private GameObject _freeKickHudRoot;
        private UnityEngine.UI.Text _freeKickBannerText;
        private RectTransform _freeKickReticleRect;
        private UnityEngine.UI.Image[] _freeKickCrosshairParts;
        private GameObject _freeKickGaugeObj;
        private UnityEngine.UI.Image _freeKickGaugeFill;
        private UnityEngine.UI.Text _freeKickModeLabel;

        // FC 온라인 / EA FC 24~25 스타일 직접 프리킥 전용 위젯:
        // (골대 상단 원형 거리 배지 · 공 중앙 밀착 스핀 링 & 4칸 파워바 & 하단 2줄 키힌트 · 우측 상단 미니멀 조작 스택 · 좌측 키커 요약 바)
        private GameObject _fkDistBadgeRoot;
        private RectTransform _fkDistBadgeRect;
        private UnityEngine.UI.Text _fkDistBadgeText;

        private GameObject _fkKickerCardRoot;
        private UnityEngine.UI.Text _fkKickerNameText;
        private UnityEngine.UI.Text _fkKickerMetaText;

        private GameObject _fkSpinDialRoot;
        private RectTransform _fkSpinDialRect;
        private GameObject _fkSpinRingCluster;
        private GameObject _fkSpinKeyHintsGroup;
        private RectTransform _fkSpinDotRect;
        private UnityEngine.UI.Image _fkSpinDotImg;
        private RectTransform _fkSpinArrowRightRect;
        private RectTransform _fkSpinArrowBottomRect;
        private UnityEngine.UI.Text _fkSpinStyleText;

        private GameObject _fkPowerBarRoot;
        private UnityEngine.UI.Image _fkPowerBarFill;
        private UnityEngine.UI.Text _fkTimedFlashText;

        private GameObject _fkControlsBarRoot;
        private UnityEngine.UI.Text[] _fkRightHintKeys;
        private UnityEngine.UI.Text[] _fkRightHintLabels;

        // FC 온라인 스타일 프리킥 '키커 변경하기' 우측 선택 모달 패널
        private sealed class FkKickerRowUi
        {
            public GameObject root;
            public UnityEngine.UI.Image bgImg;
            public GameObject confirmBadgeObj;
            public UnityEngine.UI.Image posPillBg;
            public UnityEngine.UI.Text posPillText;
            public UnityEngine.UI.Text nameText;
            public UnityEngine.UI.Text fkText;
            public UnityEngine.UI.Text pwrText;
            public UnityEngine.UI.Text longText;
            public UnityEngine.UI.Text crvText;
            public UnityEngine.UI.Image leftFootBg;
            public UnityEngine.UI.Text leftFootText;
            public UnityEngine.UI.Image rightFootBg;
            public UnityEngine.UI.Text rightFootText;
            public UnityEngine.UI.Image[] ratingBars = new UnityEngine.UI.Image[5];
        }
        private GameObject _fkKickerSelectPanel;
        private UnityEngine.UI.Image _fkSwapCurBadgeBg;
        private UnityEngine.UI.Text _fkSwapCurNumText;
        private UnityEngine.UI.Text _fkSwapCurPosText;
        private UnityEngine.UI.Text _fkSwapCurNameText;
        private UnityEngine.UI.Image _fkSwapNextBadgeBg;
        private UnityEngine.UI.Text _fkSwapNextNumText;
        private UnityEngine.UI.Text _fkSwapNextPosText;
        private UnityEngine.UI.Text _fkSwapNextNameText;
        private readonly FkKickerRowUi[] _fkKickerRows = new FkKickerRowUi[5];
        private int _fkKickerScrollStart;
        private Action<int> _onFkKickerRowClicked;
        private Action _onFkKickerCloseClicked;
        public bool IsFreeKickKickerSelectOpen => _fkKickerSelectPanel != null && _fkKickerSelectPanel.activeSelf;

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

            // 1. 왼쪽 위(Top-Left): FC 온라인 브로드캐스트 스코어보드 (초슬림 34px, 군더더기 완전 제거!)
            //    [홈 컬러바] [홈팀명] [라임-옐로우 스코어: 0 | 0] [원정팀명] [원정 컬러바]  [라임-옐로우 매치 타이머]
            Color fcBarDark = new Color(0.08f, 0.10f, 0.14f, 0.92f);
            Color fcLimeYellow = new Color(0.78f, 0.95f, 0.16f, 1.0f);
            Color fcInkDark = new Color(0.06f, 0.08f, 0.10f, 1.0f);

            GameObject topBar = CreateUiElement("TopLeftScoreboard", _hudRoot.transform);
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(0f, 1f);
            topRt.pivot = new Vector2(0f, 1f);
            topRt.anchoredPosition = new Vector2(24f, -18f);
            topRt.sizeDelta = new Vector2(490f, 34f);

            // 메인 팀/스코어 바 배경 (x: 0 .. 404)
            GameObject scoreMainBar = CreatePanel("ScoreMainBar", topBar.transform, fcBarDark,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(404f, 0f), PanelShape.Sharp);
            CreatePanel("ScoreTopHairline", scoreMainBar.transform, new Color(1f, 1f, 1f, 0.12f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), PanelShape.Sharp);

            // 좌측 홈팀 컬러 바 (x: 0 .. 4)
            _scoreLeftAccentBar = CreatePanel("BlueAccent", scoreMainBar.transform, new Color(0.95f, 0.97f, 1.0f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(4f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

            // 좌측 홈팀명 (x: 4 .. 170)
            _scoreLeftName = CreateText("PlayerNameScore", scoreMainBar.transform, "2025 월드 XI", 14, FontStyle.Bold,
                new Color(0.96f, 0.98f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(8f, 0f), new Vector2(166f, 0f),
                useSportsFont: false, bestFitSingleLine: true);

            // 중앙 스코어 박스 (FC 온라인 형광 라임-옐로우, x: 170 .. 234)
            GameObject scorePill = CreatePanel("ScoreCenterPill", scoreMainBar.transform, fcLimeYellow,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(170f, 0f), new Vector2(64f, 0f), PanelShape.Sharp);
            CreatePanel("ScoreCenterDivider", scorePill.transform, new Color(0.08f, 0.12f, 0.08f, 0.30f),
                new Vector2(0.5f, 0.18f), new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1.5f, 0f), PanelShape.Sharp);

            _scoreNumbersText = CreateText("ScoreDigits", scorePill.transform, "0   0", 19, FontStyle.Bold,
                fcInkDark, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f),
                useSportsFont: true, bestFitSingleLine: true);

            // 우측 원정팀명 (x: 234 .. 400)
            _scoreRightName = CreateText("AiNameScore", scoreMainBar.transform, "발롱도르 레전드", 14, FontStyle.Bold,
                new Color(0.96f, 0.98f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(238f, 0f), new Vector2(396f, 0f),
                useSportsFont: false, bestFitSingleLine: true);

            // 우측 원정팀 컬러 바 (x: 400 .. 404)
            _scoreRightAccentBar = CreatePanel("RedAccent", scoreMainBar.transform, new Color(0.96f, 0.78f, 0.20f, 1f),
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(4f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

            // 우측 독립 매치 타이머 박스 (x: 408 .. 490)
            GameObject clockBox = CreatePanel("MatchClockBox", topBar.transform, fcLimeYellow,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(408f, 0f), new Vector2(82f, 0f), PanelShape.Sharp);
            _timerText = CreateText("MatchTimer", clockBox.transform, "03:00", 17, FontStyle.Bold,
                fcInkDark, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(3f, 0f), new Vector2(-3f, 0f),
                useSportsFont: true, bestFitSingleLine: true);

            // 1-A. 우리 팀 선수 머리 위 이름표 레이어 (HUD 최하단 레이어에 배치해 점수판·미니맵·카드 UI를 가리지 않음)
            BuildOverheadPlayerTagsLayer(_hudRoot.transform);

            // 1-B. 하단 양옆 가운데(Bottom-Center): FC 온라인 반투명 전술 레이더 미니맵
            BuildTacticalMinimap(_hudRoot.transform);

            // 1-C. 하단 좌측(왼쪽 진영 커서 선수) & 하단 우측(오른쪽 진영 커서 선수) FC 온라인 슬림 이름표 + 스테미나 + 파워 게이지
            BuildFifaPlayerNameplates(_hudRoot.transform);
            BuildFifaQuickTacticsBar(_hudRoot.transform);

            // 2. 토글형 조작 가이드 패널 ([H] 키로 필요할 때만 열기/닫기 — FC 온라인 샤프 글래스 디자인 통일)
            _controlsGuidePanel = CreatePanel("ControlsMiniBox", _hudRoot.transform,
                new Color(0.05f, 0.07f, 0.11f, 0.94f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -24f), new Vector2(704f, 446f), PanelShape.Sharp);
            CreatePanel("ControlsBorderL", _controlsGuidePanel.transform, new Color(1f, 1f, 1f, 0.12f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("ControlsBorderR", _controlsGuidePanel.transform, new Color(1f, 1f, 1f, 0.12f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("ControlsBorderB", _controlsGuidePanel.transform, new Color(0.10f, 0.84f, 0.37f, 0.95f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2.5f));
            GameObject guideHeader = CreatePanel("ControlsHeaderBar", _controlsGuidePanel.transform,
                new Color(0.11f, 0.37f, 0.85f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 38f), PanelShape.Sharp);
            CreateText("ControlsHeaderTitle", guideHeader.transform, "EA FC 온라인 키보드 조작 가이드", 15, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0.75f, 1f), new Vector2(16f, 0f), Vector2.zero);
            CreateText("ControlsHeaderClose", guideHeader.transform, "[H] 닫기", 13, FontStyle.Bold,
                new Color(0.84f, 0.92f, 1.0f), TextAnchor.MiddleRight, new Vector2(0.75f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-14f, 0f));

            string guideStr =
                "• <b>↑↓←→</b> : 일반 드리블  |  <b>E</b> : 질주  |  <b>E+Shift / E×2</b> : <color=#67E8F9><b>즉각 치달</b></color>  |  <b>C(홀드)</b> : 페이스업·등지기  |  <b>C→E</b> : 폭발 돌파\n" +
                "• <b>Z(홀드)</b> : 골문 정렬 급정지 · 테크니컬 드리블  |  <b>Q(홀드/단타)</b> : 제자리 볼 스톱 · 침투  |  <b>E+C</b> : <color=#93C5FD><b>슈퍼·스킬 캔슬</b></color>\n" +
                "• <b>Shift+방향키</b> : <color=#FDE047><b>성급별 개인기</b></color> (좌우:볼롤·바디페인트 · 앞대각/C+Shift:라크로케타 · C+Z:드래그백 · 뒤:룰렛 · Shift×2:힐투힐 · 5★:엘라스티코)\n" +
                "• <b>S</b> : 짧은 패스  |  <b>Z+S</b> : 강한 땅볼 패스  |  <b>Q+S</b> : <color=#86EFAC><b>2대1 패스(주고 뛰기)</b></color>  |  <b>트래핑 방향+E/C/Shift</b> : 퍼스트터치\n" +
                "• <b>W</b> : 스루패스  |  <b>Z+W</b> : 강한 스루패스  |  <b>Q+W</b> : <color=#86EFAC><b>로빙 스루패스</b></color>\n" +
                "• <b>A</b> : 크로스  |  <b>Z+A</b> : 낮고 빠른 땅볼 크로스  |  <b>Q+A</b> : 얼리 크로스\n" +
                "• <b>D</b> : 기본 슛  |  <b>Z+D</b> : 감아차기  |  <b>Q+D</b> : <color=#C8F228><b>칩 슛</b></color>  |  <b>D+D (연타)</b> : <color=#C8F228><b>드리븐 슛</b></color>\n" +
                "• <b>D→S / A→S</b> : 슛·크로스 페이크  |  <b>Q(단타)</b> : 동료 침투  |  <b>Z / C(단타)</b> : 동료 지원 부르기\n" +
                "• <b>[프리킥]</b> <b>Shift+방향키</b> 공 타점 | <b>D</b> 슛 · <b>Z+D</b> 감차 · <b>Q+D</b> 드라이브 | <b>E</b> 키커변경 · <b>C/Z</b> 추가키커 · <b>R</b> 시점\n" +
                "• <b>[세트피스]</b> <b>C</b> 선수 부르기 | 코너 <b>A / Z+A</b> | 스로인 <b>S/A/W</b> (<b>A+S</b> 페이크) | PK <b>D / Z+D / Q+D / C+D / E+D</b>\n" +
                "• <b>[퀵 전술] F1/F2</b> : 공수 멘탈리티  |  <b>F3</b> : <color=#FBBF24><b>오프사이드 트랩</b></color>  |  <b>F4</b> : <color=#F87171><b>전원 압박</b></color>  |  <b>G</b> : 포메이션\n" +
                "• <b>[수비] C(홀드)</b> : 자키(<b>E+C</b> 스피드)  |  <b>Space(단타)/D/R</b> : 스탠딩 태클  |  <b>Space(홀드)/F</b> : 몸싸움  |  <b>A</b> : 슬라이딩\n" +
                "• <b>[수비] Q(홀드)</b> : 협력 수비  |  <b>W(홀드)</b> : 골키퍼 전진  |  <b>[수비벽]</b> <b>W</b> 점프 · <b>D</b> 돌진 · <b>C/E</b> 이동 · <b>Z</b> 전진\n" +
                "• <b>[전환·시점] S / Shift+방향키 / 2~0</b> : 커서 변경  |  <b>V</b> : 시점 전환 · 1인칭 볼 포커스(홀드) · <color=#18D65E><b>VAR 판독</b></color>\n" +
                "• <b>[필살기] 1</b> : <color=#C8F228><b>선수별 고유 스킬</b></color>  |  <b>[GK 캐치]</b> 방향키 이동 · <b>S</b> 던지기 · <b>D/A</b> 롱킥";

            CreateText("ControlsGuideText", _controlsGuidePanel.transform, guideStr, 13, FontStyle.Normal,
                new Color(0.88f, 0.91f, 0.95f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(18f, 12f), new Vector2(-16f, -44f));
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

            // 4-A. FC 온라인 스타일 골대 상단 원형 거리 배지 (20.5m / 28.8m — 골대 크로스바 위 월드 투영!)
            _fkDistBadgeRoot = CreateUiElement("FcFkGoalDistanceBadge", _freeKickHudRoot.transform);
            _fkDistBadgeRect = _fkDistBadgeRoot.GetComponent<RectTransform>();
            _fkDistBadgeRect.anchorMin = new Vector2(0.5f, 0.5f);
            _fkDistBadgeRect.anchorMax = new Vector2(0.5f, 0.5f);
            _fkDistBadgeRect.pivot = new Vector2(0.5f, 0.5f);
            _fkDistBadgeRect.sizeDelta = new Vector2(88f, 88f);
            _fkDistBadgeRect.anchoredPosition = new Vector2(0f, 220f);

            Color fkLimeMint = new Color(0.76f, 0.94f, 0.54f, 0.96f);
            // 하단 크로스바 연결 세로 선
            CreatePanel("FkDistStem", _fkDistBadgeRoot.transform, new Color(0.76f, 0.94f, 0.54f, 0.62f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(1.5f, 28f), PanelShape.Sharp);
            // 반투명 다크 원형 배경 + 연라임 얇은 원형 테두리
            GameObject distFill = CreatePanel("FkDistCircleBg", _fkDistBadgeRoot.transform,
                new Color(0.05f, 0.07f, 0.09f, 0.72f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            distFill.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleSprite();
            GameObject distRing = CreatePanel("FkDistCircleRing", _fkDistBadgeRoot.transform, fkLimeMint,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            distRing.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();
            // 원 내부 미니 골대 프레임(┌────┐) 브래킷
            CreatePanel("FkDistGoalTop", _fkDistBadgeRoot.transform, fkLimeMint,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 15f), new Vector2(56f, 2f), PanelShape.Sharp);
            CreatePanel("FkDistGoalLeft", _fkDistBadgeRoot.transform, fkLimeMint,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-27f, 2f), new Vector2(2f, 26f), PanelShape.Sharp);
            CreatePanel("FkDistGoalRight", _fkDistBadgeRoot.transform, fkLimeMint,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(27f, 2f), new Vector2(2f, 26f), PanelShape.Sharp);
            _fkDistBadgeText = CreateText("FkDistValueText", _fkDistBadgeRoot.transform, "20.5m", 17, FontStyle.Bold,
                new Color(0.86f, 0.97f, 0.68f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -6f),
                useSportsFont: true, bestFitSingleLine: true);
            _fkDistBadgeRoot.SetActive(false);

            // 4-B. 좌측 상단 컴팩트 1줄 키커 요약 바 (34px 스코어보드 바로 아래 깔끔 정렬)
            _fkKickerCardRoot = CreatePanel("FifaFkKickerCard", _freeKickHudRoot.transform,
                new Color(0.08f, 0.10f, 0.14f, 0.80f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -58f), new Vector2(344f, 26f), PanelShape.Sharp);
            CreatePanel("FkCardLeftAccent", _fkKickerCardRoot.transform, new Color(0.78f, 0.95f, 0.16f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(3.5f, 0f), PanelShape.Sharp);
            _fkKickerNameText = CreateText("FkKickerName", _fkKickerCardRoot.transform, "#10 메시", 13, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.38f, 1f), new Vector2(10f, 0f), Vector2.zero, bestFitSingleLine: true);
            _fkKickerMetaText = CreateText("FkKickerMeta", _fkKickerCardRoot.transform, "FK 96 · 커브 99 · 파워 91 · 왼발", 11, FontStyle.Bold,
                new Color(0.84f, 0.94f, 0.72f), TextAnchor.MiddleRight,
                new Vector2(0.36f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-10f, 0f), bestFitSingleLine: true);
            _fkKickerCardRoot.SetActive(false);

            // 4-C. FC 온라인 공 중앙 밀착 Composed Ballistics 스핀 링 + 플로팅 킥 스타일 + 슬림 4칸 파워바 + 하단 2줄 키힌트
            _fkSpinDialRoot = CreateUiElement("FifaFkBallCenterRig", _freeKickHudRoot.transform);
            _fkSpinDialRect = _fkSpinDialRoot.GetComponent<RectTransform>();
            _fkSpinDialRect.anchorMin = new Vector2(0.5f, 0.5f);
            _fkSpinDialRect.anchorMax = new Vector2(0.5f, 0.5f);
            _fkSpinDialRect.pivot = new Vector2(0.5f, 0.5f);
            _fkSpinDialRect.sizeDelta = new Vector2(260f, 110f);
            _fkSpinDialRect.anchoredPosition = new Vector2(0f, -210f);

            // (1) 공 위에 겹쳐지는 반투명 유리 원형 스핀 링 (106 x 106 — 실제 3D 축구공이 중앙으로 비침!)
            _fkSpinRingCluster = CreateUiElement("FkBallRingCluster", _fkSpinDialRoot.transform);
            RectTransform ringClRt = _fkSpinRingCluster.GetComponent<RectTransform>();
            ringClRt.anchorMin = new Vector2(0.5f, 0.5f);
            ringClRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringClRt.pivot = new Vector2(0.5f, 0.5f);
            ringClRt.anchoredPosition = Vector2.zero;
            ringClRt.sizeDelta = new Vector2(106f, 106f);

            GameObject glassFill = CreatePanel("FkBallGlassFill", _fkSpinRingCluster.transform,
                new Color(0.05f, 0.08f, 0.10f, 0.28f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            glassFill.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleSprite();

            GameObject outerWhiteRing = CreatePanel("FkBallOuterRing", _fkSpinRingCluster.transform,
                new Color(0.94f, 0.97f, 1.0f, 0.88f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            outerWhiteRing.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();

            // 우측 수직 스핀 눈금선 + 미세 포인터 (◀)
            CreatePanel("FkSpinRightScale", _fkSpinRingCluster.transform, new Color(1f, 1f, 1f, 0.36f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(8f, 0f), new Vector2(1.5f, 88f), PanelShape.Sharp);
            GameObject arrowR = CreateUiElement("FkSpinArrowRight", _fkSpinRingCluster.transform);
            _fkSpinArrowRightRect = arrowR.GetComponent<RectTransform>();
            _fkSpinArrowRightRect.anchorMin = new Vector2(1f, 0.5f);
            _fkSpinArrowRightRect.anchorMax = new Vector2(1f, 0.5f);
            _fkSpinArrowRightRect.pivot = new Vector2(0.5f, 0.5f);
            _fkSpinArrowRightRect.anchoredPosition = new Vector2(16f, 0f);
            _fkSpinArrowRightRect.sizeDelta = new Vector2(16f, 16f);
            CreateText("FkSpinArrowRTxt", arrowR.transform, "◀", 10, FontStyle.Bold,
                new Color(0.92f, 0.96f, 0.98f, 0.85f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 하단 좌우 스핀 포인터 (▲)
            GameObject arrowB = CreateUiElement("FkSpinArrowBottom", _fkSpinRingCluster.transform);
            _fkSpinArrowBottomRect = arrowB.GetComponent<RectTransform>();
            _fkSpinArrowBottomRect.anchorMin = new Vector2(0.5f, 0f);
            _fkSpinArrowBottomRect.anchorMax = new Vector2(0.5f, 0f);
            _fkSpinArrowBottomRect.pivot = new Vector2(0.5f, 0.5f);
            _fkSpinArrowBottomRect.anchoredPosition = new Vector2(0f, -12f);
            _fkSpinArrowBottomRect.sizeDelta = new Vector2(16f, 16f);
            CreateText("FkSpinArrowBTxt", arrowB.transform, "▲", 10, FontStyle.Bold,
                new Color(0.92f, 0.96f, 0.98f, 0.85f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 공 위를 움직이는 선명한 화이트 타점 링 레티클 (레퍼런스 이미지 1/2의 흰 원형 타점!)
            GameObject spinDotObj = CreatePanel("FkSpinImpactDot", _fkSpinRingCluster.transform,
                Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(22f, 22f));
            spinDotObj.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();
            GameObject spinDotCore = CreatePanel("FkSpinImpactCore", spinDotObj.transform,
                new Color(0.24f, 0.96f, 1.0f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(8f, 8f));
            spinDotCore.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleSprite();
            _fkSpinDotRect = spinDotObj.GetComponent<RectTransform>();
            _fkSpinDotImg = spinDotCore.GetComponent<UnityEngine.UI.Image>();

            // (2) 링 바로 아래 플로팅 화이트 킥 스타일 이름 ('인사이드 커브 킥' / '낮은 직선 킥')
            _fkSpinStyleText = CreateText("FkSpinStyle", _fkSpinDialRoot.transform, "인사이드 커브 킥", 16, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-140f, -94f), new Vector2(140f, -66f),
                bestFitSingleLine: true);

            // (3) 킥 스타일 바로 아래 슬림 라운드 4칸 파워 게이지 (레퍼런스 이미지 1/2의 얇은 4분할 파워 바!)
            _fkPowerBarRoot = CreatePanel("FifaFkPowerBar", _fkSpinDialRoot.transform,
                new Color(0.85f, 0.90f, 0.94f, 0.45f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -104f), new Vector2(248f, 13f), PanelShape.Pill);
            GameObject fkPowerTrack = CreatePanel("FkPowerTrack", _fkPowerBarRoot.transform,
                new Color(0.08f, 0.11f, 0.13f, 0.82f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-3f, -3f), PanelShape.Pill);
            GameObject fkPowerFillObj = CreatePanel("FkPowerFill", fkPowerTrack.transform,
                new Color(0.72f, 0.95f, 0.24f, 1f),
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);
            _fkPowerBarFill = fkPowerFillObj.GetComponent<UnityEngine.UI.Image>();
            _fkPowerBarFill.type = UnityEngine.UI.Image.Type.Filled;
            _fkPowerBarFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _fkPowerBarFill.fillOrigin = 0;
            _fkPowerBarFill.fillAmount = 0f;
            for (int seg = 1; seg <= 3; seg++)
            {
                float frac = seg * 0.25f;
                CreatePanel($"FkPowerTick_{seg}", fkPowerTrack.transform, new Color(0.04f, 0.06f, 0.08f, 0.90f),
                    new Vector2(frac, 0f), new Vector2(frac, 1f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(1.5f, 0f), PanelShape.Sharp);
            }
            _fkTimedFlashText = CreateText("FkTimedFlash", _fkPowerBarRoot.transform, "", 16, FontStyle.Bold,
                new Color(0.24f, 1.0f, 0.48f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, 24f), new Vector2(170f, 52f));
            _fkPowerBarRoot.SetActive(false);

            // (4) 파워 바 바로 아래 반투명 2줄 키 힌트 박스 (레퍼런스 이미지 1/2의 'SHIFT+방향키 공 스핀 변경 / R 카메라 시점 전환')
            _fkSpinKeyHintsGroup = CreateUiElement("FkBallKeyHints", _fkSpinDialRoot.transform);
            RectTransform hintsRt = _fkSpinKeyHintsGroup.GetComponent<RectTransform>();
            hintsRt.anchorMin = new Vector2(0.5f, 0.5f);
            hintsRt.anchorMax = new Vector2(0.5f, 0.5f);
            hintsRt.pivot = new Vector2(0.5f, 1f);
            hintsRt.anchoredPosition = new Vector2(0f, -118f);
            hintsRt.sizeDelta = new Vector2(248f, 60f);

            BuildFkInlineKeyHintRow(_fkSpinKeyHintsGroup.transform, 0f, "SHIFT+↑↓←→", "공 스핀 변경", 98f);
            BuildFkInlineKeyHintRow(_fkSpinKeyHintsGroup.transform, -30f, "R", "카메라 시점 전환", 34f);

            _fkSpinDialRoot.SetActive(false);

            // 4-D. 우측 상단 미니멀 반투명 프리킥 조작 스택 (레퍼런스 이미지 2 우측 키 가이드 그대로!)
            _fkControlsBarRoot = CreateUiElement("FifaFkRightKeyStack", _freeKickHudRoot.transform);
            RectTransform rStackRt = _fkControlsBarRoot.GetComponent<RectTransform>();
            rStackRt.anchorMin = new Vector2(1f, 1f);
            rStackRt.anchorMax = new Vector2(1f, 1f);
            rStackRt.pivot = new Vector2(1f, 1f);
            rStackRt.anchoredPosition = new Vector2(-26f, -78f);
            rStackRt.sizeDelta = new Vector2(238f, 158f);

            _fkRightHintKeys = new UnityEngine.UI.Text[5];
            _fkRightHintLabels = new UnityEngine.UI.Text[5];
            string[] defaultKeys = { "E", "C", "Z", "D", "S/A" };
            string[] defaultLabels = { "키커 변경", "두 번째 키커 부르기", "세 번째 키커 부르기", "직접 슛 / 타임드 피니싱", "패스 / 크로스" };
            for (int r = 0; r < 5; r++)
            {
                GameObject row = CreatePanel("FkRightRow_" + r, _fkControlsBarRoot.transform,
                    new Color(0.05f, 0.07f, 0.10f, 0.50f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -r * 31f), new Vector2(0f, 28f), PanelShape.Sharp);

                GameObject capOuter = CreatePanel("KeyCapBorder", row.transform,
                    new Color(0.90f, 0.94f, 0.98f, 0.72f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(8f, 0f), new Vector2(40f, 21f), PanelShape.Rounded);
                GameObject capInner = CreatePanel("KeyCapInner", capOuter.transform,
                    new Color(0.08f, 0.10f, 0.14f, 0.90f),
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-2f, -2f), PanelShape.Rounded);
                _fkRightHintKeys[r] = CreateText("KeyTxt", capInner.transform, defaultKeys[r], 11, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                _fkRightHintLabels[r] = CreateText("LabelTxt", row.transform, defaultLabels[r], 13, FontStyle.Bold,
                    new Color(0.92f, 0.95f, 0.98f, 0.95f), TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(58f, 0f), new Vector2(-8f, 0f),
                    bestFitSingleLine: true);
            }
            _fkControlsBarRoot.SetActive(false);

            // 4-E. FC 온라인 스타일 우측 '키커 변경하기' 선수 선택 패널 ([E] 키 토글!)
            BuildFreeKickKickerSelectPanel(_freeKickHudRoot.transform);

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

            // 평상시엔 완전히 숨겨 경기 화면을 깔끔하게 유지하고,
            // 전술 변경(F1~F4/G) · 선수 부르기(Z) · 침투(Q) · 키커 변경 등 실제 이벤트 시에만 2.1초간 슬림하게 표시!
            _quickCalloutRoot = CreatePanel("FifaQuickCalloutPill", hudParent,
                new Color(0.08f, 0.10f, 0.14f, 0.88f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -58f), new Vector2(316f, 26f), PanelShape.Sharp);

            _quickCalloutAccentImg = CreatePanel("QuickCalloutAccent", _quickCalloutRoot.transform,
                new Color(0.10f, 0.84f, 0.37f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(3.5f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

            _quickCalloutText = CreateText("QuickCalloutText", _quickCalloutRoot.transform,
                "", 12, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-8f, 0f),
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
            _quickCalloutTimer = 2.15f;
        }

        public void UpdateFifaQuickTacticsHud(int mentalityLevel, bool offsideTrapActive, bool teamPressActive, string formationName)
        {
            if (_lastTacticsMentality == int.MinValue)
            {
                _lastTacticsMentality = mentalityLevel;
                _lastTacticsOffsideTrap = offsideTrapActive;
                _lastTacticsTeamPress = teamPressActive;
                _lastTacticsFormation = formationName;
                return;
            }

            bool changed = mentalityLevel != _lastTacticsMentality
                || offsideTrapActive != _lastTacticsOffsideTrap
                || teamPressActive != _lastTacticsTeamPress
                || formationName != _lastTacticsFormation;
            if (!changed) return;

            _lastTacticsMentality = mentalityLevel;
            _lastTacticsOffsideTrap = offsideTrapActive;
            _lastTacticsTeamPress = teamPressActive;
            _lastTacticsFormation = formationName;

            string mentalityLabel;
            Color accent;
            switch (mentalityLevel)
            {
                case -2: mentalityLabel = "전원 수비"; accent = new Color(0.24f, 0.58f, 0.98f); break;
                case -1: mentalityLabel = "수비적"; accent = new Color(0.32f, 0.78f, 0.98f); break;
                case 1: mentalityLabel = "공격적"; accent = new Color(0.98f, 0.64f, 0.20f); break;
                case 2: mentalityLabel = "전원 공격"; accent = new Color(0.96f, 0.28f, 0.28f); break;
                default: mentalityLabel = "균형"; accent = new Color(0.10f, 0.84f, 0.37f); break;
            }

            string msg;
            if (offsideTrapActive)
            {
                msg = "오프사이드 트랩 발동 [F3]";
                accent = new Color(0.98f, 0.76f, 0.16f);
            }
            else if (teamPressActive)
            {
                msg = "전원 압박 ON [F4]";
                accent = new Color(0.96f, 0.32f, 0.32f);
            }
            else
            {
                string formTag = string.IsNullOrEmpty(formationName) ? "" : $"{formationName}  ·  ";
                msg = $"전술 변경  ▶  {formTag}{mentalityLabel}";
            }

            ShowFifaQuickCallout(msg, accent);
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
            rt.sizeDelta = new Vector2(88f, 18f);

            UnityEngine.UI.Image bgImg = root.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = MaterialHelper.GetWhiteSprite();
            bgImg.type = UnityEngine.UI.Image.Type.Simple;
            bgImg.color = new Color(0.04f, 0.06f, 0.10f, 0.38f);
            bgImg.raycastTarget = false;

            UnityEngine.UI.HorizontalLayoutGroup hlg = root.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(3, 5, 2, 2);
            hlg.spacing = 4f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            UnityEngine.UI.ContentSizeFitter csf = root.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            // 1) 왼쪽: 포지션 배지 (FW 빨강 / MF 초록 / DF 파랑 / GK 골드)
            GameObject posObj = new GameObject("PosBadge");
            posObj.transform.SetParent(root.transform, false);
            RectTransform posRt = posObj.AddComponent<RectTransform>();
            posRt.sizeDelta = new Vector2(25f, 14f);
            UnityEngine.UI.LayoutElement posLe = posObj.AddComponent<UnityEngine.UI.LayoutElement>();
            posLe.minWidth = 24f;
            posLe.preferredWidth = 26f;
            posLe.preferredHeight = 14f;
            UnityEngine.UI.Image posBg = posObj.AddComponent<UnityEngine.UI.Image>();
            posBg.sprite = MaterialHelper.GetWhiteSprite();
            posBg.color = new Color(0.14f, 0.48f, 0.94f, 0.96f);
            posBg.raycastTarget = false;

            UnityEngine.UI.Text posTxt = CreateText("PosText", posObj.transform, "ST", 9, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                useSportsFont: true, bestFitSingleLine: true);
            posTxt.raycastTarget = false;

            // 2) 가운데: 선수 이름 (선명한 순백색 + 얇은 외곽선으로 잔디 위 가독성 최적화)
            GameObject nameObj = new GameObject("PlayerNameText");
            nameObj.transform.SetParent(root.transform, false);
            RectTransform nameRt = nameObj.AddComponent<RectTransform>();
            nameRt.sizeDelta = new Vector2(52f, 15f);
            UnityEngine.UI.Text nameTxt = nameObj.AddComponent<UnityEngine.UI.Text>();
            Font nameFont = _koreanSemiBoldFont != null ? _koreanSemiBoldFont : _koreanFont;
            nameTxt.font = nameFont != null ? nameFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nameTxt.text = "선수";
            nameTxt.fontSize = 11;
            nameTxt.fontStyle = _koreanUsesBundledWeight ? FontStyle.Normal : FontStyle.Bold;
            nameTxt.color = Color.white;
            nameTxt.alignment = TextAnchor.MiddleCenter;
            nameTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            nameTxt.verticalOverflow = VerticalWrapMode.Overflow;
            nameTxt.raycastTarget = false;
            UnityEngine.UI.Outline nameOutline = nameObj.AddComponent<UnityEngine.UI.Outline>();
            nameOutline.effectColor = new Color(0f, 0f, 0f, 0.88f);
            nameOutline.effectDistance = new Vector2(0.9f, -0.9f);

            // 3) 오른쪽: 옐로카드 아이콘 (경고 1장 이상 받았을 때만 활성화)
            GameObject cardObj = new GameObject("YellowCardIcon");
            cardObj.transform.SetParent(root.transform, false);
            RectTransform cardRt = cardObj.AddComponent<RectTransform>();
            cardRt.sizeDelta = new Vector2(9f, 13f);
            UnityEngine.UI.LayoutElement cardLe = cardObj.AddComponent<UnityEngine.UI.LayoutElement>();
            cardLe.minWidth = 9f;
            cardLe.preferredWidth = 9f;
            cardLe.preferredHeight = 13f;
            UnityEngine.UI.Image cardImg = cardObj.AddComponent<UnityEngine.UI.Image>();
            cardImg.sprite = MaterialHelper.GetWhiteSprite();
            cardImg.color = new Color(1.0f, 0.86f, 0.08f, 1.0f);
            cardImg.raycastTarget = false;
            UnityEngine.UI.Outline cardOutline = cardObj.AddComponent<UnityEngine.UI.Outline>();
            cardOutline.effectColor = new Color(0.05f, 0.05f, 0.05f, 0.94f);
            cardOutline.effectDistance = new Vector2(0.8f, -0.8f);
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
            _cachedOverheadHuman = humanPlayer;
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
                // [유저 요구사항] 우리 팀(1P 진영) 선수만 머리 위 이름표 표시! 상대 AI 선수는 화면 깔끔함을 위해 생략
                if (p == null || p.isAI || p.IsSentOff || !p.gameObject.activeInHierarchy || p.Profile == null)
                    continue;
                if (!isBroadcast && p == _cachedOverheadHuman)
                    continue;

                float hScale = p.Profile.HeightScale;
                Vector3 worldHead = p.transform.position + Vector3.up * (2.34f * hScale);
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
                SetTextIfChanged(slot.nameText, shortName);

                bool isHuman = p == _cachedOverheadHuman;
                slot.nameText.fontSize = isHuman ? 12 : 11;
                slot.nameText.color = isHuman ? new Color(0.86f, 1.0f, 0.42f) : Color.white;
                slot.bgImg.color = isHuman
                    ? new Color(0.05f, 0.12f, 0.18f, 0.72f)
                    : new Color(0.04f, 0.06f, 0.10f, 0.38f);

                bool hasYellow = p.YellowCardCount > 0;
                if (slot.yellowCardObj.activeSelf != hasYellow)
                    slot.yellowCardObj.SetActive(hasYellow);
            }

            // 우리 팀 골키퍼 머리 위에도 동일하게 [GK] + 하얀 이름 표시 (상대 골키퍼 제외)
            TryPlaceGoalkeeperOverheadTag(_cachedOverheadBlueGk, isBlueTeam: true, canvasRt, ref slotIdx);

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
            // FC 온라인 브로드캐스트 하단 좌/우 슬림 선수 이름표 (372 x 52px, 군더더기 완전 제거!)
            Color fcPlateDark = new Color(0.08f, 0.10f, 0.14f, 0.88f);
            Color fcCrestLight = new Color(0.92f, 0.94f, 0.96f, 0.96f);
            Color fcSubStripBg = new Color(0.06f, 0.08f, 0.11f, 0.68f);
            Color barTrackCol = new Color(0.04f, 0.05f, 0.08f, 0.94f);
            Color fcTagBg = new Color(0.22f, 0.27f, 0.34f, 0.92f);

            // =====================================================================
            // 왼쪽 밑 (Bottom-Left): 1P 커서 선수 카드
            // =====================================================================
            GameObject leftCard = CreateUiElement("LeftCursorPlayerCard", hudParent);
            RectTransform lrt = leftCard.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(0f, 0f);
            lrt.pivot = new Vector2(0f, 0f);
            lrt.anchoredPosition = new Vector2(24f, 28f);
            lrt.sizeDelta = new Vector2(372f, 52f);

            // 외곽 좌측 포인트 바 (4px)
            _leftCursorBorderBar = CreatePanel("LeftTeamAccent", leftCard.transform,
                new Color(0.78f, 0.95f, 0.16f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(4f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

            // 좌측 클린 엠블럼 사각 박스 (46 x 52)
            GameObject leftCrest = CreatePanel("LeftCrestBox", leftCard.transform, fcCrestLight,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(4f, 0f), new Vector2(46f, 0f), PanelShape.Sharp);
            CreatePanel("LeftCrestStripe", leftCrest.transform, new Color(0.11f, 0.37f, 0.85f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 4f), PanelShape.Sharp);
            _leftCrestLabel = CreateText("LeftCrestLabel", leftCrest.transform, "25", 17, FontStyle.Bold,
                new Color(0.09f, 0.14f, 0.24f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 4f), new Vector2(-2f, 0f),
                useSportsFont: true, bestFitSingleLine: true);

            // 메인 다크 반투명 이름표 본체 (x: 50 .. 372, width 322)
            GameObject leftMain = CreatePanel("LeftMainBar", leftCard.transform, fcPlateDark,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(25f, 0f), new Vector2(-50f, 0f), PanelShape.Sharp);
            CreatePanel("LeftTopHairline", leftMain.transform, new Color(1f, 1f, 1f, 0.14f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), PanelShape.Sharp);

            // 소형 OVR / DRIBBLE STANCE 태그
            GameObject leftMetaTag = CreatePanel("LeftMetaTag", leftMain.transform, fcTagBg,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(10f, -6f), new Vector2(86f, 18f), PanelShape.Sharp);
            _leftCursorMetaText = CreateText("LeftCursorMeta", leftMetaTag.transform, "OVR 94", 10, FontStyle.Bold,
                new Color(0.92f, 0.95f, 1.0f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f),
                useSportsFont: true, bestFitSingleLine: true);

            // 선수 등번호 + 이름
            _leftCursorNameText = CreateText("LeftCursorName", leftMain.transform, "#9\u00A0음바페", 16, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(102f, -27f), new Vector2(-52f, -3f),
                useSportsFont: false, bestFitSingleLine: true);

            // 우측 컬러 포지션 배지 (FW 빨강 / MF 초록 / DF 파랑 / GK 골드)
            GameObject leftPosPill = CreatePanel("LeftPosPill", leftMain.transform, new Color(0.88f, 0.20f, 0.26f, 0.96f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -6f), new Vector2(36f, 18f), PanelShape.Sharp);
            _leftCursorPosBg = leftPosPill.GetComponent<UnityEngine.UI.Image>();
            _leftCursorPosText = CreateText("LeftPosText", leftPosPill.transform, "ST", 10, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                useSportsFont: true, bestFitSingleLine: true);

            // 스태미나 게이지 (실버-화이트 슬림 바)
            GameObject leftStaBg = CreatePanel("LeftStaminaBg", leftMain.transform, barTrackCol,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 15f), new Vector2(-20f, 5f), PanelShape.Sharp);
            GameObject leftStaFillObj = CreatePanel("LeftStaminaFill", leftStaBg.transform,
                new Color(0.92f, 0.95f, 0.99f, 1f),
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);
            _leftStaminaFill = leftStaFillObj.GetComponent<UnityEngine.UI.Image>();
            _leftStaminaFill.type = UnityEngine.UI.Image.Type.Filled;
            _leftStaminaFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _leftStaminaFill.fillOrigin = 0;
            _leftStaminaFill.fillAmount = 1f;

            // 슛/패스 파워 게이지 (4칸 눈금)
            GameObject leftPwrBg = CreatePanel("LeftPowerBg", leftMain.transform, barTrackCol,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(-20f, 6.5f), PanelShape.Sharp);
            GameObject leftPwrFillObj = CreatePanel("LeftPowerFill", leftPwrBg.transform,
                new Color(0.78f, 0.95f, 0.16f, 1f),
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);
            _leftPowerFill = leftPwrFillObj.GetComponent<UnityEngine.UI.Image>();
            _leftPowerFill.type = UnityEngine.UI.Image.Type.Filled;
            _leftPowerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _leftPowerFill.fillOrigin = 0;
            _leftPowerFill.fillAmount = 0f;
            AddPowerBarTicks(leftPwrBg.transform);

            // 좌측 카드 하단 슬림 고유 스킬 스트립 ([1] 필살기 상태)
            GameObject skillBar = CreatePanel("LeftHissatsuSkillBar", leftCard.transform, fcSubStripBg,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f),
                new Vector2(25f, -2f), new Vector2(-50f, 19f), PanelShape.Sharp);
            _leftSkillAccentBar = CreatePanel("LeftSkillAccent", skillBar.transform,
                new Color(0.10f, 0.84f, 0.37f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(3.5f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();
            _leftSkillText = CreateText("LeftSkillText", skillBar.transform, "[1] 고유 필살기 · READY", 11, FontStyle.Bold,
                new Color(0.84f, 0.96f, 0.44f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-8f, 0f),
                useSportsFont: false, bestFitSingleLine: true);

            // =====================================================================
            // 오른쪽 밑 (Bottom-Right): AI 상대 커서 선수 카드 (완벽 좌우 대칭, 불필요한 하단 서브바 제거!)
            // =====================================================================
            GameObject rightCard = CreateUiElement("RightCursorPlayerCard", hudParent);
            RectTransform rrt = rightCard.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(1f, 0f);
            rrt.anchorMax = new Vector2(1f, 0f);
            rrt.pivot = new Vector2(1f, 0f);
            rrt.anchoredPosition = new Vector2(-24f, 28f);
            rrt.sizeDelta = new Vector2(372f, 52f);

            // 외곽 우측 포인트 바 (4px)
            _rightCursorBorderBar = CreatePanel("RightTeamAccent", rightCard.transform,
                new Color(0.95f, 0.74f, 0.18f, 1f),
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(4f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

            // 우측 클린 엠블럼 사각 박스 (46 x 52)
            GameObject rightCrest = CreatePanel("RightCrestBox", rightCard.transform, fcCrestLight,
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-4f, 0f), new Vector2(46f, 0f), PanelShape.Sharp);
            CreatePanel("RightCrestStripe", rightCrest.transform, new Color(0.86f, 0.22f, 0.24f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 4f), PanelShape.Sharp);
            _rightCrestLabel = CreateText("RightCrestLabel", rightCrest.transform, "XI", 17, FontStyle.Bold,
                new Color(0.24f, 0.09f, 0.10f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 4f), new Vector2(-2f, 0f),
                useSportsFont: true, bestFitSingleLine: true);

            // 메인 다크 반투명 이름표 본체 (x: 0 .. 322)
            GameObject rightMain = CreatePanel("RightMainBar", rightCard.transform, fcPlateDark,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-25f, 0f), new Vector2(-50f, 0f), PanelShape.Sharp);
            CreatePanel("RightTopHairline", rightMain.transform, new Color(1f, 1f, 1f, 0.14f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), PanelShape.Sharp);

            // 좌측 컬러 포지션 배지
            GameObject rightPosPill = CreatePanel("RightPosPill", rightMain.transform, new Color(0.88f, 0.20f, 0.26f, 0.96f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(10f, -6f), new Vector2(36f, 18f), PanelShape.Sharp);
            _rightCursorPosBg = rightPosPill.GetComponent<UnityEngine.UI.Image>();
            _rightCursorPosText = CreateText("RightPosText", rightPosPill.transform, "ST", 10, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                useSportsFont: true, bestFitSingleLine: true);

            // 선수 이름 + 등번호 (우측 정렬)
            _rightCursorNameText = CreateText("RightCursorName", rightMain.transform, "호나우두\u00A0#9", 16, FontStyle.Bold,
                Color.white, TextAnchor.MiddleRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(52f, -27f), new Vector2(-102f, -3f),
                useSportsFont: false, bestFitSingleLine: true);

            // 우측 소형 OVR / DRIBBLE STANCE 태그
            GameObject rightMetaTag = CreatePanel("RightMetaTag", rightMain.transform, fcTagBg,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -6f), new Vector2(86f, 18f), PanelShape.Sharp);
            _rightCursorMetaText = CreateText("RightCursorMeta", rightMetaTag.transform, "OVR 97", 10, FontStyle.Bold,
                new Color(1.0f, 0.84f, 0.84f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f),
                useSportsFont: true, bestFitSingleLine: true);

            // 스태미나 게이지 (우 -> 좌)
            GameObject rightStaBg = CreatePanel("RightStaminaBg", rightMain.transform, barTrackCol,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 15f), new Vector2(-20f, 5f), PanelShape.Sharp);
            GameObject rightStaFillObj = CreatePanel("RightStaminaFill", rightStaBg.transform,
                new Color(0.92f, 0.95f, 0.99f, 1f),
                Vector2.zero, Vector2.one, new Vector2(1f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);
            _rightStaminaFill = rightStaFillObj.GetComponent<UnityEngine.UI.Image>();
            _rightStaminaFill.type = UnityEngine.UI.Image.Type.Filled;
            _rightStaminaFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _rightStaminaFill.fillOrigin = 1;
            _rightStaminaFill.fillAmount = 1f;

            // 슛 파워 게이지 (우 -> 좌, 4칸 눈금)
            GameObject rightPwrBg = CreatePanel("RightPowerBg", rightMain.transform, barTrackCol,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(-20f, 6.5f), PanelShape.Sharp);
            GameObject rightPwrFillObj = CreatePanel("RightPowerFill", rightPwrBg.transform,
                new Color(1.0f, 0.56f, 0.22f, 1f),
                Vector2.zero, Vector2.one, new Vector2(1f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);
            _rightPowerFill = rightPwrFillObj.GetComponent<UnityEngine.UI.Image>();
            _rightPowerFill.type = UnityEngine.UI.Image.Type.Filled;
            _rightPowerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _rightPowerFill.fillOrigin = 1;
            _rightPowerFill.fillAmount = 0f;
            AddPowerBarTicks(rightPwrBg.transform);
        }

        private void BuildTacticalMinimap(Transform hudParent)
        {
            // 하단 중앙(Bottom-Center): FC 온라인 투명 글래스 전술 레이더 (268 x 152, 경기 시야를 가리지 않는 컴팩트 비율!)
            GameObject pitchBg = CreatePanel("MinimapPitch", hudParent,
                new Color(0.04f, 0.08f, 0.05f, 0.34f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(MinimapPitchWidthPx, MinimapPitchHeightPx), PanelShape.Sharp);
            _minimapPitchRect = pitchBg.GetComponent<RectTransform>();

            Color lineCol = new Color(0.96f, 0.98f, 0.97f, 0.62f);

            // 외곽 터치라인 & 골라인 (얇고 선명한 1.2px 방송 라인)
            CreatePanel("LineTop", pitchBg.transform, lineCol, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1.2f));
            CreatePanel("LineBottom", pitchBg.transform, lineCol, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1.2f));
            CreatePanel("LineLeft", pitchBg.transform, lineCol, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1.2f, 0f));
            CreatePanel("LineRight", pitchBg.transform, lineCol, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1.2f, 0f));

            // 하프라인 & 센터서클
            CreatePanel("HalfwayLine", pitchBg.transform, lineCol,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1.2f, 0f));
            GameObject centerRing = CreatePanel("CenterCircle", pitchBg.transform, lineCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            centerRing.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();

            // 좌·우 페널티박스 & 6야드 골 에어리어
            float penW = (16.5f / 105f) * MinimapPitchWidthPx;
            float penH = (40.32f / 68f) * MinimapPitchHeightPx;
            CreateMinimapBoxOutline("LeftPenaltyBox", pitchBg.transform, new Vector2(-MinimapPitchWidthPx * 0.5f + penW * 0.5f, 0f), new Vector2(penW, penH), lineCol);
            CreateMinimapBoxOutline("RightPenaltyBox", pitchBg.transform, new Vector2(MinimapPitchWidthPx * 0.5f - penW * 0.5f, 0f), new Vector2(penW, penH), lineCol);

            float goalBoxW = (5.5f / 105f) * MinimapPitchWidthPx;
            float goalBoxH = (18.32f / 68f) * MinimapPitchHeightPx;
            CreateMinimapBoxOutline("LeftGoalArea", pitchBg.transform, new Vector2(-MinimapPitchWidthPx * 0.5f + goalBoxW * 0.5f, 0f), new Vector2(goalBoxW, goalBoxH), lineCol);
            CreateMinimapBoxOutline("RightGoalArea", pitchBg.transform, new Vector2(MinimapPitchWidthPx * 0.5f - goalBoxW * 0.5f, 0f), new Vector2(goalBoxW, goalBoxH), lineCol);

            // 좌·우 골문 표시
            CreatePanel("BlueGoalBar", pitchBg.transform, new Color(0.95f, 0.98f, 1.0f, 0.88f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(3.5f, 20f), PanelShape.Sharp);
            CreatePanel("RedGoalBar", pitchBg.transform, new Color(0.95f, 0.98f, 1.0f, 0.88f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(3.5f, 20f), PanelShape.Sharp);

            // 골키퍼 마커 2개
            _minimapBlueGkDot = CreateMinimapDot("BlueGKDot", pitchBg.transform, new Color(0.28f, 0.88f, 1.0f, 1f), 8f);
            _minimapRedGkDot = CreateMinimapDot("RedGKDot", pitchBg.transform, new Color(1.0f, 0.56f, 0.20f, 1f), 8f);

            // 홈팀(1P) 동료 필드 선수 9명 마커 (순백색 도트)
            _minimapBlueMateDots.Clear();
            for (int i = 0; i < 9; i++)
                _minimapBlueMateDots.Add(CreateMinimapDot("BlueMateDot_" + i, pitchBg.transform, new Color(0.97f, 0.98f, 1.0f, 0.96f), 8f));

            // 원정팀(AI) 필드 선수 10명 마커 (고대비 골드-옐로우 도트)
            _minimapRedDots.Clear();
            for (int i = 0; i < 10; i++)
                _minimapRedDots.Add(CreateMinimapDot("RedPlayerDot_" + i, pitchBg.transform, new Color(0.98f, 0.82f, 0.16f, 0.96f), 8f));

            // 상대 커서 선수 하이라이트 링
            GameObject redRingObj = CreatePanel("RedCursorHighlightRing", pitchBg.transform,
                new Color(1.0f, 0.36f, 0.22f, 0.92f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(14f, 14f));
            redRingObj.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();
            _minimapRedCursorRing = redRingObj.GetComponent<RectTransform>();
            redRingObj.SetActive(false);

            // 1P 커서 선수 마커 + 슬림 시선 방향 팁
            _minimapHumanDot = CreateMinimapDot("HumanPlayerDot", pitchBg.transform, new Color(0.78f, 0.95f, 0.16f, 1f), 10.5f);
            GameObject viewArrowObj = CreatePanel("HumanViewArrow", _minimapHumanDot,
                new Color(0.10f, 0.88f, 0.42f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.12f),
                Vector2.zero, new Vector2(9.5f, 13f));
            _minimapHumanViewArrow = viewArrowObj.GetComponent<RectTransform>();
            viewArrowObj.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetArrowSprite();

            // 최상단 레이어: 공 마커 (오렌지 후광 + 순백 코어)
            _minimapBallHalo = CreateMinimapDot("BallHaloDot", pitchBg.transform, new Color(1.0f, 0.48f, 0.12f, 0.60f), 16f);
            _minimapBallDot = CreateMinimapDot("BallCoreDot", pitchBg.transform, Color.white, 8.5f);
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
            // FC 온라인 브로드캐스트 선발 11인 선수 소개 화면
            // (좌측 x: 24..850 라인업+2D전술판 / 우측 x: 876..1896 3D 스포트라이트 선수 + 하단 스탯 카드 — 절대 겹치지 않는 286px 여유 공간!)
            Color fcBarBlack = new Color(0.04f, 0.06f, 0.09f, 0.94f);
            Color fcModalBg = new Color(0.06f, 0.08f, 0.12f, 0.90f);
            Color fcSidebarBg = new Color(0.05f, 0.07f, 0.11f, 0.95f);
            Color fcRoyalBlue = new Color(0.11f, 0.37f, 0.85f, 1.0f);
            Color fcNeonGreen = new Color(0.10f, 0.84f, 0.37f, 1.0f);
            Color fcHairline = new Color(1f, 1f, 1f, 0.12f);
            Color fcBtnDark = new Color(0.12f, 0.15f, 0.21f, 0.96f);
            Color fcInkDark = new Color(0.04f, 0.08f, 0.06f, 1.0f);

            _preMatchPanel = CreatePanel("PreMatchStatsOverlay", canvasRoot,
                new Color(0.02f, 0.03f, 0.05f, 0.22f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _preMatchPanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;

            // 최상단 FC 온라인 슬림 탑 바 (42px)
            GameObject topBar = CreatePanel("BroadcastTopStrip", _preMatchPanel.transform, fcBarBlack,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 42f), PanelShape.Sharp);
            CreatePanel("PreTopBotBorder", topBar.transform, fcHairline,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 1f), PanelShape.Sharp);

            _preMatchHeaderTitle = CreateText("HeaderTitle", topBar.transform,
                "FC ONLINE 3D  ·  선수 소개 및 선발 라인업 (GK → DF → MF → FW)", 15, FontStyle.Bold,
                new Color(0.92f, 0.95f, 1.0f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.78f, 1f), new Vector2(24f, 0f), Vector2.zero,
                bestFitSingleLine: true);

            GameObject liveBadge = CreatePanel("TopLivePill", topBar.transform, fcNeonGreen,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f), new Vector2(96f, 22f), PanelShape.Sharp);
            CreateText("TopLiveTxt", liveBadge.transform, "STARTING XI", 11, FontStyle.Bold,
                fcInkDark, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

            // =========================================================================
            // 1) 좌측 패널 (x: 24 .. 850, 826 x 780): 선발 11인 명단 + 2D 미니 전술판
            // =========================================================================
            GameObject broadcastFrame = CreatePanel("BroadcastLineupFrame", _preMatchPanel.transform, fcModalBg,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(24f, 10f), new Vector2(826f, 780f), PanelShape.Sharp);

            // FC 온라인 로열 블루 상단 헤더 바 (56px)
            GameObject teamHeader = CreatePanel("BroadcastTeamHeader", broadcastFrame.transform, fcRoyalBlue,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 56f), PanelShape.Sharp);
            _broadcastHeaderBg = teamHeader.GetComponent<UnityEngine.UI.Image>();
            CreatePanel("TeamHeaderSheen", teamHeader.transform, new Color(0.50f, 0.80f, 1.0f, 0.18f),
                new Vector2(0f, 0.50f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);

            GameObject flagBox = CreatePanel("TeamFlagBox", teamHeader.transform,
                new Color(0.05f, 0.12f, 0.28f, 0.94f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(104f, 0f), PanelShape.Sharp);
            GameObject flagCircle = CreatePanel("TaegeukCircle", flagBox.transform,
                fcNeonGreen,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(104f, 3.5f), PanelShape.Sharp);
            _broadcastFlagAccent = flagCircle.GetComponent<UnityEngine.UI.Image>();
            _broadcastFlagCodeText = CreateText("FlagCodeText", flagBox.transform, "NOW · 1P", 12, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f), useSportsFont: true, bestFitSingleLine: true);

            _broadcastTeamTitleText = CreateText("TeamTitleText", teamHeader.transform,
                "현재 베스트 11 (2025 FIFPRO XI)", 20, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.73f, 1f), new Vector2(118f, 0f), Vector2.zero,
                bestFitSingleLine: true);

            GameObject switchTeamBtn = CreateButton("BtnSwitchInspectTeam", teamHeader.transform,
                "상대팀 명단 [Tab]", 13,
                new Color(0.06f, 0.13f, 0.26f, 0.96f), Color.white,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-12f, 0f), new Vector2(174f, 34f),
                ToggleInspectedTeam, PanelShape.Sharp);
            _switchTeamBtnLabel = switchTeamBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            // 좌측 컬럼: 11인 선발 명단 (너비 356px)
            GameObject leftRosterCol = CreatePanel("LeftRosterColumn", broadcastFrame.transform, fcSidebarBg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(356f, -56f), PanelShape.Sharp);

            // 11명 선수 행 (각 행 45px, 컬러 포지션 배지 + 등번호 + 이름 + OVR, 선택 시 FC 온라인 순백색 바!)
            for (int i = 0; i < 11; i++)
            {
                int capturedIdx = i;
                float rowY = -6f - i * 49f;
                Color baseRowCol = (i % 2 == 0)
                    ? new Color(0.08f, 0.10f, 0.14f, 0.92f)
                    : new Color(0.10f, 0.13f, 0.18f, 0.92f);

                GameObject rowObj = CreatePanel("RosterRow_" + i, leftRosterCol.transform, baseRowCol,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, rowY), new Vector2(-8f, 45f), PanelShape.Sharp);

                UnityEngine.UI.Image rowImg = rowObj.GetComponent<UnityEngine.UI.Image>();
                rowImg.raycastTarget = true;
                _rosterRowBgs[i] = rowImg;

                UnityEngine.UI.Button rowBtn = rowObj.AddComponent<UnityEngine.UI.Button>();
                rowBtn.targetGraphic = rowImg;
                rowBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                rowBtn.onClick.AddListener(() => SelectLineupPlayerIndex(capturedIdx, manualClick: true));

                CreatePanel("RowDivider", rowObj.transform, new Color(1f, 1f, 1f, 0.06f),
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 1f));

                // 컬러 포지션 필 (FW 빨강 / MF 초록 / DF 파랑 / GK 골드)
                GameObject posPill = CreatePanel("RowPosPill", rowObj.transform, new Color(0.14f, 0.48f, 0.94f, 0.96f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(8f, 0f), new Vector2(40f, 22f), PanelShape.Sharp);
                _rosterRowPosBgs[i] = posPill.GetComponent<UnityEngine.UI.Image>();
                _rosterRowPosTexts[i] = CreateText("RowPosCode", posPill.transform,
                    i == 0 ? "GK" : "ST", 11, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // 등번호
                _rosterRowNumTexts[i] = CreateText("RowJerseyNum", rowObj.transform,
                    (i + 1).ToString(), 14, FontStyle.Bold,
                    new Color(0.74f, 0.80f, 0.88f), TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(52f, 0f), new Vector2(86f, 0f),
                    useSportsFont: true);

                // 선수 이름
                _rosterRowNameTexts[i] = CreateText("RowPlayerName", rowObj.transform,
                    "선수명", 16, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(90f, 0f), new Vector2(-54f, 0f),
                    bestFitSingleLine: true);

                // 우측 OVR 숫자
                _rosterRowOvrTexts[i] = CreateText("RowOvr", rowObj.transform,
                    "92", 16, FontStyle.Bold,
                    new Color(0.78f, 0.95f, 0.16f), TextAnchor.MiddleRight,
                    new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-52f, 0f), new Vector2(-12f, 0f),
                    useSportsFont: true);
            }

            // 좌측 하단 감독 & 포메이션 박스 (144px)
            GameObject managerBox = CreatePanel("ManagerFooterBox", leftRosterCol.transform,
                new Color(0.07f, 0.09f, 0.13f, 0.98f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 144f), PanelShape.Sharp);

            GameObject mgrHeader = CreatePanel("ManagerSecHeader", managerBox.transform,
                new Color(0.11f, 0.14f, 0.20f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 32f), PanelShape.Sharp);
            CreateText("ManagerTitleLabel", mgrHeader.transform, "감독 (MANAGER)", 12, FontStyle.Bold,
                new Color(0.80f, 0.86f, 0.94f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(14f, 0f), Vector2.zero);

            _managerNameText = CreateText("ManagerNameValue", managerBox.transform,
                "루이스 엔리케 (Luis Enrique)", 17, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.36f), new Vector2(1f, 0.74f), new Vector2(10f, 0f), new Vector2(-10f, 0f),
                bestFitSingleLine: true);

            _formationTacticSubText = CreateText("FormationTacticSub", managerBox.transform,
                "드림매치 전술: 4-3-3 어택", 13, FontStyle.Bold,
                new Color(0.36f, 0.82f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.08f), new Vector2(1f, 0.36f), new Vector2(10f, 0f), new Vector2(-10f, 0f),
                bestFitSingleLine: true);

            // 중앙 2D 미니 축구장 전술판 영역 (너비 470px)
            GameObject pitchCol = CreatePanel("CenterPitchColumn", broadcastFrame.transform,
                new Color(0.05f, 0.08f, 0.10f, 0.44f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(178f, -28f), new Vector2(-356f, -56f), PanelShape.Sharp);

            BuildBroadcast2DPitchGraphic(pitchCol.transform);

            // 외곽 미세 헤어라인 + 하단 네온 그린 라인
            CreatePanel("SlateBorderLeft", broadcastFrame.transform, fcHairline, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("SlateBorderMid", broadcastFrame.transform, fcHairline, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0f), new Vector2(356f, 0f), new Vector2(1f, -56f));
            CreatePanel("SlateBorderRight", broadcastFrame.transform, fcHairline, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("SlateBorderBottom", broadcastFrame.transform, fcNeonGreen, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2.5f));

            // =========================================================================
            // 2) 우측 하단 (x: 1136 .. 1896): 3D 스포트라이트 선수 아래 깔끔하게 배치된 스탯 카드 (좌측 패널과 286px 여유!)
            // =========================================================================
            _playerCard = BuildSpotlightLowerThirdCard(_preMatchPanel.transform, new Vector2(-24f, 82f));
            _aiCard = _playerCard;

            // =========================================================================
            // 3) 최하단 FC 온라인 컨트롤 바 (64px, 좌/중/우 깔끔한 기능 그룹화!)
            // =========================================================================
            GameObject bottomBar = CreatePanel("BroadcastBottomControlBar", _preMatchPanel.transform, fcBarBlack,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 64f), PanelShape.Sharp);
            CreatePanel("PreBotTopBorder", bottomBar.transform, fcHairline,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), PanelShape.Sharp);

            // 좌측 그룹: 선수 탐색
            CreateButton("BtnPrevLineupPlayer", bottomBar.transform, "◀ 이전 (←)", 14,
                fcBtnDark, new Color(0.92f, 0.95f, 1.0f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(24f, 0f), new Vector2(126f, 40f),
                () => StepLineupPlayer(-1, manualClick: true), PanelShape.Sharp);

            GameObject autoBtn = CreateButton("BtnToggleAutoIntro", bottomBar.transform, "자동소개 일시정지", 14,
                fcBtnDark, new Color(0.92f, 0.95f, 1.0f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(160f, 0f), new Vector2(154f, 40f),
                ToggleAutoAdvanceLineup, PanelShape.Sharp);
            _autoPlayBtnLabel = autoBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            CreateButton("BtnNextLineupPlayer", bottomBar.transform, "다음 (→) ▶", 14,
                fcBtnDark, new Color(0.92f, 0.95f, 1.0f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(324f, 0f), new Vector2(126f, 40f),
                () => StepLineupPlayer(1, manualClick: true), PanelShape.Sharp);

            // 중앙 그룹: 포메이션 & 플레이 팀 전환
            GameObject formationBtn = CreateButton("BtnCycleFormationLineup", bottomBar.transform, "포메이션: 4-3-3 (G)", 14,
                new Color(0.10f, 0.22f, 0.40f, 0.98f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-154f, 0f), new Vector2(226f, 40f),
                () => _onFormationCycleCallback?.Invoke(1), PanelShape.Sharp);
            _lineupFormationBtnLabel = formationBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            GameObject switchPlayBtn = CreateButton("BtnSwitchPlayableTeam", bottomBar.transform, "옛날 베스트 11로 플레이 변경 (F1/F2)", 14,
                new Color(0.14f, 0.18f, 0.26f, 0.98f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(138f, 0f), new Vector2(330f, 40f),
                () => _onRerollPlayersCallback?.Invoke(), PanelShape.Sharp);
            _selectPlayTeamBtnLabel = switchPlayBtn.GetComponentInChildren<UnityEngine.UI.Text>();
            _selectPlayTeamBtnBg = switchPlayBtn.GetComponent<UnityEngine.UI.Image>();

            // 우측 Primary CTA: FC 온라인 네온 그린 경기 시작 버튼
            GameObject mainStartBtn = CreateButton("BtnExitAndStartMatch", bottomBar.transform,
                "현재 베스트 11로 경기 시작  ▶", 17,
                fcNeonGreen, fcInkDark,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f), new Vector2(360f, 44f),
                HandleCloseStatWindowClicked, PanelShape.Sharp);
            _closeBtnLabel = mainStartBtn.GetComponentInChildren<UnityEngine.UI.Text>();
        }

        private void BuildBroadcast2DPitchGraphic(Transform parent)
        {
            // 중앙 2D 미니 축구장 그래픽 (FC 온라인 다크 택티컬 피치 — 390 x 560)
            GameObject pitchRoot = CreatePanel("TacticalPitch2D", parent,
                new Color(0.06f, 0.12f, 0.09f, 0.88f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 4f), new Vector2(390f, 560f), PanelShape.Sharp);

            for (int s = 0; s < 5; s++)
            {
                float stripeY = -224f + s * 112f;
                CreatePanel("TurfStripe_" + s, pitchRoot.transform,
                    new Color(0.09f, 0.17f, 0.12f, 0.42f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, stripeY), new Vector2(386f, 54f));
            }

            Color lineCol = new Color(0.92f, 0.96f, 0.94f, 0.44f);
            CreatePanel("PitchBorderTop", pitchRoot.transform, lineCol, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1.5f));
            CreatePanel("PitchBorderBottom", pitchRoot.transform, lineCol, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1.5f));
            CreatePanel("PitchBorderLeft", pitchRoot.transform, lineCol, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1.5f, 0f));
            CreatePanel("PitchBorderRight", pitchRoot.transform, lineCol, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1.5f, 0f));

            CreatePanel("HalfwayLine", pitchRoot.transform, lineCol,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 1.5f));
            GameObject centerCircleOuter = CreatePanel("CenterCircleOuter", pitchRoot.transform, lineCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
            centerCircleOuter.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();

            CreateHollowBox("TopPenaltyBox", pitchRoot.transform, lineCol, new Vector2(0f, 232f), new Vector2(204f, 92f), 1.5f);
            CreateHollowBox("TopGoalBox", pitchRoot.transform, lineCol, new Vector2(0f, 260f), new Vector2(102f, 36f), 1.5f);
            CreateHollowBox("BottomPenaltyBox", pitchRoot.transform, lineCol, new Vector2(0f, -232f), new Vector2(204f, 92f), 1.5f);
            CreateHollowBox("BottomGoalBox", pitchRoot.transform, lineCol, new Vector2(0f, -260f), new Vector2(102f, 36f), 1.5f);

            // 11명 포메이션 원형 등번호 노드 (포지션 컬러 외곽 링 + 다크 코어 + 깔끔한 이름)
            for (int i = 0; i < 11; i++)
            {
                int capturedIdx = i;
                GameObject badgeRoot = CreateUiElement("PitchBadge_" + i, pitchRoot.transform);
                RectTransform rt = badgeRoot.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, -210f + i * 38f);
                rt.sizeDelta = new Vector2(40f, 40f);
                _pitchBadgeRects[i] = rt;

                GameObject wingBg = CreatePanel("WingBg", badgeRoot.transform,
                    new Color(0.14f, 0.48f, 0.94f, 0.98f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(38f, 38f));
                wingBg.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleSprite();
                _pitchBadgeWingBgs[i] = wingBg.GetComponent<UnityEngine.UI.Image>();

                GameObject innerBg = CreatePanel("InnerNumBox", badgeRoot.transform,
                    new Color(0.06f, 0.09f, 0.14f, 0.96f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(30f, 30f));
                UnityEngine.UI.Image innerImg = innerBg.GetComponent<UnityEngine.UI.Image>();
                innerImg.sprite = MaterialHelper.GetCircleSprite();
                innerImg.raycastTarget = true;
                _pitchBadgeInnerBgs[i] = innerImg;

                UnityEngine.UI.Button bBtn = innerBg.AddComponent<UnityEngine.UI.Button>();
                bBtn.targetGraphic = innerImg;
                bBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                bBtn.onClick.AddListener(() => SelectLineupPlayerIndex(capturedIdx, manualClick: true));

                _pitchBadgeNumTexts[i] = CreateText("BadgeNumText", innerBg.transform,
                    (i + 1).ToString(), 14, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

                _pitchBadgeNameTexts[i] = CreateText("BadgeSubName", badgeRoot.transform,
                    "", 11, FontStyle.Bold,
                    new Color(0.92f, 0.95f, 1.0f), TextAnchor.UpperCenter,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-56f, -18f), new Vector2(56f, -1f),
                    bestFitSingleLine: true);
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
        /// 우측 하단(Bottom-Right)에 깔끔하게 배치되는 FC 온라인 스타일 선수 프로필 & 8대 능력치 카드!
        /// </summary>
        private StatCardRefs BuildSpotlightLowerThirdCard(Transform parent, Vector2 bottomRightOffset)
        {
            StatCardRefs refs = new StatCardRefs();
            Color fcCardBg = new Color(0.06f, 0.08f, 0.12f, 0.92f);
            Color fcRoyalBlue = new Color(0.11f, 0.37f, 0.85f, 1.0f);
            Color fcNeonGreen = new Color(0.10f, 0.84f, 0.37f, 1.0f);
            Color fcHairline = new Color(1f, 1f, 1f, 0.12f);

            GameObject card = CreatePanel("SpotlightLowerThirdCard", parent, fcCardBg,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                bottomRightOffset, new Vector2(760f, 330f), PanelShape.Sharp);
            CreatePanel("CardBorderL", card.transform, fcHairline, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("CardBorderR", card.transform, fcHairline, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("CardBorderB", card.transform, fcNeonGreen, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2.5f));

            // 상단 FC 온라인 로열 블루 진행 헤더 바 + 네온 그린 자동진행 게이지
            GameObject stepHeader = CreatePanel("StepProgressHeader", card.transform, fcRoyalBlue,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 36f), PanelShape.Sharp);
            CreatePanel("StepHeaderSheen", stepHeader.transform, new Color(0.50f, 0.80f, 1.0f, 0.18f),
                new Vector2(0f, 0.50f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);

            _spotlightStepLabel = CreateText("SpotlightStepLabel", stepHeader.transform,
                "STARTING XI 선수 소개  [ 1 / 11 — 골키퍼 (GK) ]", 13, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(14f, 4f), new Vector2(-14f, -2f),
                bestFitSingleLine: true);

            GameObject timerBarBg = CreatePanel("StepTimerBarBg", stepHeader.transform,
                new Color(0.04f, 0.07f, 0.12f, 0.92f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                Vector2.zero, new Vector2(0f, 3.5f), PanelShape.Sharp);

            GameObject timerBarFill = CreatePanel("StepTimerBarFill", timerBarBg.transform,
                fcNeonGreen,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, PanelShape.Sharp);
            _spotlightTimerFill = timerBarFill.GetComponent<UnityEngine.UI.Image>();
            _spotlightTimerFill.type = UnityEngine.UI.Image.Type.Filled;
            _spotlightTimerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _spotlightTimerFill.fillOrigin = 0;

            // 좌측 포지션 & 등번호 배지
            GameObject posBox = CreatePanel("SpotlightPosBox", card.transform,
                new Color(0.10f, 0.62f, 0.96f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -46f), new Vector2(96f, 68f), PanelShape.Sharp);
            _spotlightPosBadgeBg = posBox.GetComponent<UnityEngine.UI.Image>();

            _spotlightPosNumText = CreateText("SpotlightPosNum", posBox.transform,
                "GK\n#1", 21, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

            refs.nameText = CreateText("PlayerFamousName", card.transform,
                "조현우 (Jo Hyeon-woo)", 25, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(126f, -82f), new Vector2(-114f, -46f),
                bestFitSingleLine: true);

            refs.archetypeText = CreateText("ArchetypeBadge", card.transform,
                "월드클래스 수문장 (GK)", 13, FontStyle.Bold,
                new Color(0.58f, 0.80f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(126f, -112f), new Vector2(-114f, -84f),
                bestFitSingleLine: true);

            // 우측 OVR 배지
            GameObject ovrBox = CreatePanel("OvrBox", card.transform,
                new Color(0.11f, 0.14f, 0.20f, 1f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -46f), new Vector2(86f, 68f), PanelShape.Sharp);
            refs.ovrBadgeBg = ovrBox.GetComponent<UnityEngine.UI.Image>();
            CreatePanel("OvrTopLine", ovrBox.transform, new Color(0.78f, 0.95f, 0.16f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f));

            CreateText("OvrSmall", ovrBox.transform, "OVR", 11, FontStyle.Bold,
                new Color(0.76f, 0.84f, 0.92f), TextAnchor.UpperCenter,
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -5f), useSportsFont: true);

            refs.ovrText = CreateText("OvrNum", ovrBox.transform, "90", 29, FontStyle.Bold,
                new Color(0.78f, 0.95f, 0.16f), TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0f, 4f), Vector2.zero, useSportsFont: true);

            // 신체 / 주발 / 특화 정보 스트립
            GameObject bioStrip = CreatePanel("BioSpecialtyStrip", card.transform,
                new Color(0.10f, 0.13f, 0.18f, 0.95f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -124f), new Vector2(-32f, 50f), PanelShape.Sharp);

            refs.physicalInfoText = CreateText("PhysicalInfo", bioStrip.transform, "", 12, FontStyle.Bold,
                new Color(0.90f, 0.94f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.50f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, -2f),
                bestFitSingleLine: true);

            refs.feelSummaryText = CreateText("FeelSummary", bioStrip.transform, "", 12, FontStyle.Bold,
                new Color(0.72f, 0.80f, 0.90f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0.50f), new Vector2(12f, 2f), new Vector2(-12f, 0f),
                bestFitSingleLine: true);

            // 하단 2열 x 4행 깔끔한 FC 온라인 능력치 바
            for (int i = 0; i < 8; i++)
            {
                int col = i / 4;
                int row = i % 4;
                float colX = col == 0 ? 18f : 390f;
                float rowY = -184f - row * 33f;

                GameObject statRow = CreateUiElement("StatRow_" + i, card.transform);
                RectTransform rt = statRow.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(colX, rowY);
                rt.sizeDelta = new Vector2(352f, 28f);

                CreateText("StatName", statRow.transform, StatLabels[i], 13, FontStyle.Bold,
                    new Color(0.80f, 0.85f, 0.92f), TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(0.46f, 1f), Vector2.zero, Vector2.zero,
                    bestFitSingleLine: true);

                GameObject barBg = CreatePanel("BarBg", statRow.transform,
                    new Color(0.04f, 0.06f, 0.09f, 1f),
                    new Vector2(0.47f, 0.32f), new Vector2(0.86f, 0.68f), new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.Sharp);

                GameObject barFill = CreatePanel("BarFill", barBg.transform,
                    fcNeonGreen,
                    Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, PanelShape.Sharp);
                UnityEngine.UI.Image fillImg = barFill.GetComponent<UnityEngine.UI.Image>();
                fillImg.type = UnityEngine.UI.Image.Type.Filled;
                fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                fillImg.fillOrigin = 0;
                refs.statBarFills[i] = fillImg;

                refs.statValueTexts[i] = CreateText("StatVal", statRow.transform, "85", 15, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleRight,
                    new Vector2(0.87f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, useSportsFont: true);
            }

            return refs;
        }

        private void BuildMatchEndOverlay(Transform canvasRoot)
        {
            Color fcRoyalBlue = new Color(0.11f, 0.37f, 0.85f, 1.0f);
            Color fcNeonGreen = new Color(0.10f, 0.84f, 0.37f, 1.0f);
            Color fcLimeYellow = new Color(0.78f, 0.95f, 0.16f, 1.0f);
            Color fcHairline = new Color(1f, 1f, 1f, 0.12f);
            Color fcInkDark = new Color(0.04f, 0.08f, 0.06f, 1.0f);

            _matchEndPanel = CreatePanel("MatchEndOverlay", canvasRoot,
                new Color(0.02f, 0.03f, 0.05f, 0.78f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _matchEndPanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;

            GameObject box = CreatePanel("ResultCard", _matchEndPanel.transform,
                new Color(0.06f, 0.08f, 0.12f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 410f), PanelShape.Sharp);
            CreatePanel("ResBorderL", box.transform, fcHairline, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("ResBorderR", box.transform, fcHairline, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("ResBorderB", box.transform, fcNeonGreen, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2.5f));

            GameObject header = CreatePanel("ResultRoyalHeader", box.transform, fcRoyalBlue,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 54f), PanelShape.Sharp);
            CreatePanel("ResultHeaderSheen", header.transform, new Color(0.50f, 0.80f, 1.0f, 0.18f),
                new Vector2(0f, 0.50f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            CreateText("ResultHeaderLabel", header.transform, "FULL TIME  ·  경기 결과", 20, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _matchEndTitle = CreateText("ResultTitle", box.transform, "경기 종료 — 승리!", 32, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.62f), new Vector2(1f, 0.84f), Vector2.zero, Vector2.zero);

            GameObject scoreBadge = CreatePanel("ResultScoreBadge", box.transform, fcLimeYellow,
                new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(264f, 84f), PanelShape.Sharp);
            _matchEndScore = CreateText("ResultScore", scoreBadge.transform, "3   :   1", 52, FontStyle.Bold,
                fcInkDark, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                useSportsFont: true);

            CreateButton("BtnPlayNextRandomMatch", box.transform,
                "다음 경기 시작  ▶", 20,
                fcNeonGreen, fcInkDark,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 38f), new Vector2(360f, 50f),
                () =>
                {
                    _matchEndPanel.SetActive(false);
                    _onNextMatchCallback?.Invoke();
                }, PanelShape.Sharp);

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
                    ? new Color(0.12f, 0.34f, 0.68f, 0.98f)
                    : new Color(0.24f, 0.21f, 0.14f, 0.98f);
            }
            if (_closeBtnLabel != null && !_isMidGamePeek)
            {
                _closeBtnLabel.text = _playerPlaysLegendsTeam
                    ? "옛날 베스트 11로 경기 시작  ▶"
                    : "현재 베스트 11로 경기 시작  ▶";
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
                // FC 온라인 시그니처 로열 블루 헤더 바 유지 (레전드 팀 열람 시 딥 로열 인디고로 구분)
                _broadcastHeaderBg.color = viewingLegends
                    ? new Color(0.10f, 0.30f, 0.68f, 1.0f)
                    : new Color(0.12f, 0.41f, 0.87f, 1.0f);
            }

            if (_broadcastFlagAccent != null)
            {
                _broadcastFlagAccent.color = viewingLegends
                    ? new Color(0.95f, 0.74f, 0.20f, 1f)
                    : new Color(0.10f, 0.83f, 0.37f, 1f);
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
                int formTagSize = 18 * _textSupersampleFactor;
                _broadcastTeamTitleText.text = $"{teamName}   <size={formTagSize}><color=#BFE0FF>[{formName}]</color></size>";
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

                // 1) 좌측 11인 명단 행 업데이트 (선택 행: FC 온라인 순백색 바 + 다크 텍스트 / 컬러 포지션 필!)
                Color whiteRowBg = new Color(0.98f, 0.99f, 1.0f, 0.98f);
                Color darkInk = new Color(0.06f, 0.08f, 0.12f, 1f);
                if (_rosterRowBgs[i] != null)
                {
                    _rosterRowBgs[i].color = isSelected
                        ? whiteRowBg
                        : ((i % 2 == 0) ? new Color(0.08f, 0.10f, 0.14f, 0.92f) : new Color(0.10f, 0.13f, 0.18f, 0.92f));
                }

                if (_rosterRowPosBgs[i] != null && prof != null)
                {
                    _rosterRowPosBgs[i].color = entry.isGoalkeeper
                        ? GetPositionBadgeColor("GK", PositionLine.Goalkeeper)
                        : GetPositionBadgeColor(prof.positionCode, prof.positionLine);
                }

                if (_rosterRowPosTexts[i] != null && prof != null)
                {
                    _rosterRowPosTexts[i].text = entry.isGoalkeeper ? "GK" : (string.IsNullOrEmpty(prof.positionCode) ? "FW" : prof.positionCode);
                    _rosterRowPosTexts[i].color = Color.white;
                }

                if (_rosterRowNumTexts[i] != null && prof != null)
                {
                    _rosterRowNumTexts[i].text = $"#{prof.jerseyNumber}";
                    _rosterRowNumTexts[i].color = isSelected
                        ? darkInk
                        : new Color(0.72f, 0.78f, 0.86f, 1f);
                }

                if (_rosterRowNameTexts[i] != null && prof != null)
                {
                    _rosterRowNameTexts[i].text = FormatShortPlayerName(prof.playerName);
                    _rosterRowNameTexts[i].color = isSelected
                        ? darkInk
                        : new Color(0.92f, 0.95f, 0.99f, 1f);
                }

                if (_rosterRowOvrTexts[i] != null && prof != null)
                {
                    _rosterRowOvrTexts[i].text = prof.overall.ToString();
                    _rosterRowOvrTexts[i].color = isSelected
                        ? new Color(0.06f, 0.56f, 0.24f, 1f)
                        : new Color(0.78f, 0.95f, 0.16f, 1f);
                }

                // 2) 중앙 2D 미니 전술판 위 원형 등번호 노드 위치 & 하이라이트 업데이트
                if (_pitchBadgeRects[i] != null && prof != null)
                {
                    float px = entry.pitchNormPos.x * 155f;
                    float py = entry.pitchNormPos.y * 238f;
                    _pitchBadgeRects[i].anchoredPosition = new Vector2(px, py);
                    _pitchBadgeRects[i].localScale = isSelected ? new Vector3(1.26f, 1.26f, 1f) : Vector3.one;

                    if (_pitchBadgeWingBgs[i] != null)
                    {
                        Color lineCol = entry.isGoalkeeper
                            ? GetPositionBadgeColor("GK", PositionLine.Goalkeeper)
                            : GetPositionBadgeColor(prof.positionCode, prof.positionLine);
                        _pitchBadgeWingBgs[i].color = isSelected
                            ? new Color(0.10f, 0.86f, 0.40f, 1f)
                            : lineCol;
                    }

                    if (_pitchBadgeInnerBgs[i] != null)
                    {
                        _pitchBadgeInnerBgs[i].color = isSelected
                            ? Color.white
                            : new Color(0.06f, 0.09f, 0.14f, 0.96f);
                    }

                    if (_pitchBadgeNumTexts[i] != null)
                    {
                        _pitchBadgeNumTexts[i].text = prof.jerseyNumber.ToString();
                        _pitchBadgeNumTexts[i].color = isSelected
                            ? darkInk
                            : Color.white;
                    }

                    if (_pitchBadgeNameTexts[i] != null)
                    {
                        string shortKorName = FormatShortPlayerName(prof.playerName);
                        string[] parts = shortKorName.Split(' ');
                        string compactName = parts.Length > 1 ? parts[parts.Length - 1] : shortKorName;
                        _pitchBadgeNameTexts[i].text = compactName;
                        _pitchBadgeNameTexts[i].color = isSelected
                            ? new Color(0.78f, 0.96f, 0.24f, 1f)
                            : new Color(0.90f, 0.93f, 0.98f);
                    }
                }
            }
        }

        public void PopulatePlayerProfiles(PlayerProfile playerProf, PlayerProfile aiProf, bool playerPlaysLegends = false)
        {
            _playerPlaysLegendsTeam = playerPlaysLegends;

            if (_scoreLeftName != null)
                _scoreLeftName.text = playerPlaysLegends ? "발롱도르 레전드" : "2025 월드 XI";
            if (_scoreRightName != null)
                _scoreRightName.text = playerPlaysLegends ? "2025 월드 XI" : "발롱도르 레전드";

            Color homeCol = new Color(0.95f, 0.97f, 1.0f, 1f);
            Color awayCol = new Color(0.96f, 0.78f, 0.18f, 1f);
            if (_scoreLeftAccentBar != null)
                _scoreLeftAccentBar.color = playerPlaysLegends ? awayCol : homeCol;
            if (_scoreRightAccentBar != null)
                _scoreRightAccentBar.color = playerPlaysLegends ? homeCol : awayCol;
            if (_leftCrestLabel != null)
                _leftCrestLabel.text = playerPlaysLegends ? "XI" : "25";
            if (_rightCrestLabel != null)
                _rightCrestLabel.text = playerPlaysLegends ? "25" : "XI";

            if (playerProf != null)
            {
                string pPos = string.IsNullOrEmpty(playerProf.positionCode) ? "1P" : playerProf.positionCode;
                SetTextIfChanged(_leftCursorPosText, pPos);
                if (_leftCursorPosBg != null) _leftCursorPosBg.color = GetPositionBadgeColor(pPos, playerProf.positionLine);
                SetTextIfChanged(_leftCursorNameText, ToSingleLineSafe($"#{playerProf.jerseyNumber} {FormatShortPlayerName(playerProf.playerName)}"));
                SetTextIfChanged(_leftCursorMetaText, $"OVR {playerProf.overall}");
            }
            if (aiProf != null)
            {
                string aPos = string.IsNullOrEmpty(aiProf.positionCode) ? "AI" : aiProf.positionCode;
                SetTextIfChanged(_rightCursorPosText, aPos);
                if (_rightCursorPosBg != null) _rightCursorPosBg.color = GetPositionBadgeColor(aPos, aiProf.positionLine);
                SetTextIfChanged(_rightCursorNameText, ToSingleLineSafe($"{FormatShortPlayerName(aiProf.playerName)} #{aiProf.jerseyNumber}"));
                SetTextIfChanged(_rightCursorMetaText, $"OVR {aiProf.overall}");
            }
        }

        public static string FormatDribbleStatusLabel(SoccerPlayerController player)
        {
            if (player == null)
                return "BALL";

            DribbleStance stance = player.ActiveDribbleStance;
            if (stance == DribbleStance.SkillMove || player.IsPerformingSkillMove)
            {
                SkillMoveType move = player.ActiveSkillMove;
                return move != SkillMoveType.None ? $"SKILL · {move}" : "SKILL";
            }

            switch (stance)
            {
                case DribbleStance.Shielding:
                    return "SHIELD";
                case DribbleStance.PrecisionFaceUp:
                    return "FACE-UP";
                case DribbleStance.Technical:
                    return "TECH";
                case DribbleStance.BallStopFaceGoal:
                case DribbleStance.BallStopInPlace:
                    return "STOP";
                case DribbleStance.KnockOnBurst:
                    return "KNOCK-ON";
                case DribbleStance.Sprint:
                    return "SPRINT";
                case DribbleStance.Normal:
                    return "BALL";
                default:
                    if (player.IsShieldingBall) return "SHIELD";
                    if (player.IsPrecisionDribbling) return "FACE-UP";
                    if (player.IsBallStopFaceGoal || player.IsBallStopInPlace) return "STOP";
                    if (player.IsTechnicalDribbling) return "TECH";
                    if (player.IsSprintingNow) return "SPRINT";
                    return "BALL";
            }
        }

        private static Color GetDribbleStatusAccentColor(SoccerPlayerController player)
        {
            if (player == null)
                return new Color(0.78f, 0.96f, 0.18f, 1f);

            DribbleStance stance = player.ActiveDribbleStance;
            Color baseCol;
            if (stance == DribbleStance.SkillMove || player.IsPerformingSkillMove)
                baseCol = new Color(1.0f, 0.86f, 0.22f, 1f);
            else if (stance == DribbleStance.Shielding || (stance == DribbleStance.None && player.IsShieldingBall))
                baseCol = new Color(1.0f, 0.62f, 0.16f, 1f);
            else if (stance == DribbleStance.PrecisionFaceUp || (stance == DribbleStance.None && player.IsPrecisionDribbling))
                baseCol = new Color(0.24f, 0.92f, 1.0f, 1f);
            else if (stance == DribbleStance.Technical || (stance == DribbleStance.None && player.IsTechnicalDribbling))
                baseCol = new Color(0.22f, 0.96f, 0.62f, 1f);
            else if (stance == DribbleStance.BallStopFaceGoal || stance == DribbleStance.BallStopInPlace
                || (stance == DribbleStance.None && (player.IsBallStopFaceGoal || player.IsBallStopInPlace)))
                baseCol = new Color(0.76f, 0.88f, 1.0f, 1f);
            else if (stance == DribbleStance.KnockOnBurst)
                baseCol = new Color(0.42f, 0.96f, 1.0f, 1f);
            else if (stance == DribbleStance.Sprint || (stance == DribbleStance.None && player.IsSprintingNow))
                baseCol = new Color(0.95f, 0.92f, 0.18f, 1f);
            else
                baseCol = new Color(0.78f, 0.96f, 0.18f, 1f);

            OpponentPressureSnapshot snap = player.CurrentPressureSnapshot;
            if ((snap.isTightContest || snap.isUnderPressure) && stance != DribbleStance.Shielding && !player.IsShieldingBall)
            {
                float blend = Mathf.Clamp01(snap.pressure01) * 0.30f;
                baseCol = Color.Lerp(baseCol, new Color(1.0f, 0.44f, 0.20f, 1f), blend);
            }

            return baseCol;
        }

        private static bool HasBallOrKnockOnControl(SoccerPlayerController player, SoccerBall ball)
        {
            if (player == null)
                return false;

            if (ball != null && ball.CurrentOwner == player)
                return true;

            return player.ActiveDribbleStance == DribbleStance.KnockOnBurst
                && (ball == null || (ball.CurrentOwner == null && (ball.LastTouchPlayer == player || ball.LastTouchPlayer == null)));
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
                else
                {
                    SetTextIfChanged(_leftSkillText, string.Empty);
                    _leftSkillText.color = new Color(0.55f, 0.60f, 0.68f);
                    if (_leftSkillAccentBar != null) _leftSkillAccentBar.color = new Color(0.28f, 0.32f, 0.40f);
                }
            }

            // 1. 왼쪽 밑: 왼쪽 진영(BLUE / 1P) 커서 선수 (또는 직접 조작 중인 블루 골키퍼!) 이름표 + 스테미나 + 슛 파워 게이지
            if (activeBlueKeeperOverride != null && activeBlueKeeperOverride.Profile != null)
            {
                PlayerProfile gkp = activeBlueKeeperOverride.Profile;
                SetTextIfChanged(_leftCursorPosText, "GK");
                if (_leftCursorPosBg != null) _leftCursorPosBg.color = GetPositionBadgeColor("GK", PositionLine.Goalkeeper);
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
                    _leftStaminaFill.color = new Color(0.92f, 0.95f, 0.99f, 1f);
                }
                if (_leftPowerFill != null)
                    _leftPowerFill.fillAmount = 0f;
            }
            else if (leftCursorPlayer != null && leftCursorPlayer.Profile != null)
            {
                PlayerProfile lp = leftCursorPlayer.Profile;
                string lPos = !string.IsNullOrEmpty(lp.positionCode) ? lp.positionCode : "1P";
                bool lHasBall = HasBallOrKnockOnControl(leftCursorPlayer, ball);

                SetTextIfChanged(_leftCursorPosText, lPos);
                if (_leftCursorPosBg != null) _leftCursorPosBg.color = GetPositionBadgeColor(lPos, lp.positionLine);
                SetTextIfChanged(_leftCursorNameText, ToSingleLineSafe($"#{lp.jerseyNumber} {FormatShortPlayerName(lp.playerName)}"));
                string lMeta = lHasBall ? FormatDribbleStatusLabel(leftCursorPlayer) : $"OVR {lp.overall}";
                Color lOnBallAccent = lHasBall ? GetDribbleStatusAccentColor(leftCursorPlayer) : new Color(0.18f, 0.56f, 1.0f, 1f);
                SetTextIfChanged(_leftCursorMetaText, lMeta);
                if (_leftCursorMetaText != null)
                    _leftCursorMetaText.color = lHasBall ? lOnBallAccent : new Color(0.92f, 0.95f, 1.0f);

                if (_leftCursorBorderBar != null)
                    _leftCursorBorderBar.color = lOnBallAccent;

                if (_leftStaminaFill != null)
                {
                    float sta = Mathf.Clamp01(leftCursorPlayer.CurrentStamina01);
                    _leftStaminaFill.fillAmount = sta;
                    _leftStaminaFill.color = sta > 0.45f
                        ? Color.Lerp(new Color(0.96f, 0.86f, 0.28f, 1f), new Color(0.92f, 0.95f, 0.99f, 1f), (sta - 0.45f) / 0.55f)
                        : Color.Lerp(new Color(0.95f, 0.24f, 0.20f, 1f), new Color(0.96f, 0.86f, 0.28f, 1f), sta / 0.45f);
                }

                if (_leftPowerFill != null)
                {
                    float pwr = Mathf.Clamp01(leftCursorPlayer.DisplayedShotPower01);
                    _leftPowerFill.fillAmount = pwr;
                    if (pwr > 0.001f)
                    {
                        _leftPowerFill.color = leftCursorPlayer.IsDisplayingCurvePower
                            ? new Color(0.18f, 0.88f, 1.0f, 1f)
                            : (leftCursorPlayer.IsDisplayingPassPower
                                ? Color.Lerp(new Color(0.16f, 0.88f, 0.44f, 1f), new Color(0.78f, 0.94f, 0.16f, 1f), pwr)
                                : Color.Lerp(new Color(0.78f, 0.94f, 0.16f, 1f), new Color(1.0f, 0.26f, 0.16f, 1f), pwr));
                    }
                }
            }

            // 2. 오른쪽 밑: 오른쪽 진영(RED / AI) 커서 선수 이름표 + 스테미나 + 슛 파워 게이지
            if (rightCursorPlayer != null && rightCursorPlayer.Profile != null)
            {
                PlayerProfile rp = rightCursorPlayer.Profile;
                string rPos = !string.IsNullOrEmpty(rp.positionCode) ? rp.positionCode : "AI";
                bool rHasBall = HasBallOrKnockOnControl(rightCursorPlayer, ball);

                SetTextIfChanged(_rightCursorPosText, rPos);
                if (_rightCursorPosBg != null) _rightCursorPosBg.color = GetPositionBadgeColor(rPos, rp.positionLine);
                SetTextIfChanged(_rightCursorNameText, ToSingleLineSafe($"{FormatShortPlayerName(rp.playerName)} #{rp.jerseyNumber}"));
                string rMeta = rHasBall ? FormatDribbleStatusLabel(rightCursorPlayer) : $"OVR {rp.overall}";
                Color rOnBallAccent = rHasBall ? GetDribbleStatusAccentColor(rightCursorPlayer) : new Color(0.94f, 0.28f, 0.28f, 1f);
                SetTextIfChanged(_rightCursorMetaText, rMeta);
                if (_rightCursorMetaText != null)
                    _rightCursorMetaText.color = rHasBall ? rOnBallAccent : new Color(1.0f, 0.82f, 0.82f);

                if (_rightCursorBorderBar != null)
                    _rightCursorBorderBar.color = rOnBallAccent;

                if (_rightStaminaFill != null)
                {
                    float sta = Mathf.Clamp01(rightCursorPlayer.CurrentStamina01);
                    _rightStaminaFill.fillAmount = sta;
                    _rightStaminaFill.color = sta > 0.45f
                        ? Color.Lerp(new Color(0.96f, 0.86f, 0.28f, 1f), new Color(0.92f, 0.95f, 0.99f, 1f), (sta - 0.45f) / 0.55f)
                        : Color.Lerp(new Color(0.95f, 0.24f, 0.20f, 1f), new Color(0.96f, 0.86f, 0.28f, 1f), sta / 0.45f);
                }

                if (_rightPowerFill != null)
                {
                    float pwr = Mathf.Clamp01(rightCursorPlayer.DisplayedShotPower01);
                    _rightPowerFill.fillAmount = pwr;
                    if (pwr > 0.001f)
                    {
                        _rightPowerFill.color = rightCursorPlayer.IsDisplayingCurvePower
                            ? new Color(0.18f, 0.88f, 1.0f, 1f)
                            : (rightCursorPlayer.IsDisplayingPassPower
                                ? Color.Lerp(new Color(0.16f, 0.88f, 0.44f, 1f), new Color(0.78f, 0.94f, 0.16f, 1f), pwr)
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

            Color posAccent = p.positionLine == PositionLine.Goalkeeper
                ? new Color(0.86f, 0.64f, 0.14f, 1f)
                : GetPositionBadgeColor(p.positionCode, p.positionLine);
            Color ovrSlate = new Color(0.12f, 0.16f, 0.22f, 1f);

            if (_spotlightPosBadgeBg != null)
                _spotlightPosBadgeBg.color = posAccent;
            if (_spotlightPosNumText != null)
            {
                _spotlightPosNumText.text = $"{p.positionCode}\n#{p.jerseyNumber}";
                _spotlightPosNumText.color = Color.white;
            }
            if (card.ovrBadgeBg != null)
                card.ovrBadgeBg.color = ovrSlate;

            int skillStars = p.EffectiveSkillMoveStars;
            string acceleRateStr = p.EffectiveAcceleRate.ToString();
            card.physicalInfoText.text =
                $"신체: <b>{p.heightCm}cm/{p.weightKg}kg</b>  |  주발/약발: <b>{p.FifaFootSummary}</b>  |  개인기: <b>★{skillStars}</b>  |  가속: <b>{acceleRateStr}</b>  |  {p.celebrationNameKor}";

            card.feelSummaryText.text =
                $"포지션 특화 비교:  공격력 <b>{p.AttackRating}</b>   ·   드리블 <b>{p.EffectiveDribbling}</b>   ·   패스/시야 <b>{p.passing}</b>   ·   수비력 <b>{p.DefenseRating}</b>";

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

                // FC 온라인 능력치 컬러 티어 (90+ 네온그린 / 80+ 스카이블루 / 70+ 실버화이트 / 미만 슬레이트)
                Color statCol;
                if (v >= 90) statCol = new Color(0.10f, 0.85f, 0.38f);
                else if (v >= 80) statCol = new Color(0.18f, 0.68f, 1.0f);
                else if (v >= 70) statCol = new Color(0.76f, 0.82f, 0.90f);
                else statCol = new Color(0.42f, 0.48f, 0.56f);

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
                    ? "FC ONLINE 3D  ·  선발 11인 확인 · [F1/F2] 팀 변경 · [Space/Esc] 경기 재개"
                    : "FC ONLINE 3D  ·  선수 소개 및 선발 라인업 · [F1/F2] 팀 선택 · [Space/Enter] 킥오프";
            }
            if (_closeBtnLabel != null)
            {
                _closeBtnLabel.text = isMidGamePeek
                    ? "경기 계속하기  ▶"
                    : (_playerPlaysLegendsTeam
                        ? "옛날 베스트 11로 경기 시작  ▶"
                        : "현재 베스트 11로 경기 시작  ▶");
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
                _scoreNumbersText.text = $"{playerScore}   {aiScore}";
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

        private void BuildFkInlineKeyHintRow(Transform parent, float anchoredY, string keyText, string descText, float capWidth)
        {
            GameObject row = CreatePanel($"FkInlineHint_{keyText}", parent,
                new Color(0.05f, 0.07f, 0.09f, 0.54f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, anchoredY), new Vector2(0f, 26f), PanelShape.Sharp);

            GameObject capOuter = CreatePanel("CapBorder", row.transform,
                new Color(0.88f, 0.92f, 0.96f, 0.72f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, 0f), new Vector2(capWidth, 20f), PanelShape.Rounded);
            GameObject capInner = CreatePanel("CapInner", capOuter.transform,
                new Color(0.08f, 0.11f, 0.14f, 0.88f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-2f, -2f), PanelShape.Rounded);
            CreateText("CapTxt", capInner.transform, keyText, 10, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f),
                useSportsFont: true, bestFitSingleLine: true);

            CreateText("DescTxt", row.transform, descText, 12, FontStyle.Bold,
                new Color(0.90f, 0.94f, 0.96f, 0.94f), TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(capWidth + 14f, 0f), new Vector2(-10f, 0f),
                bestFitSingleLine: true);
        }

        private void BuildFreeKickKickerSelectPanel(Transform parent)
        {
            Color fcGlassDark = new Color(0.06f, 0.08f, 0.10f, 0.86f);
            Color fcHeaderDark = new Color(0.04f, 0.05f, 0.07f, 0.94f);
            Color fcCompareBg = new Color(0.09f, 0.11f, 0.14f, 0.78f);
            Color fcColHeadBg = new Color(0.22f, 0.25f, 0.29f, 0.76f);
            Color fcNeonGreen = new Color(0.10f, 0.83f, 0.37f, 1.0f);

            // FC 온라인 우측 '키커 변경하기' 패널 (648 x 388, 우측 상단 깔끔 배치)
            _fkKickerSelectPanel = CreatePanel("FcFkKickerSelectPanel", parent, fcGlassDark,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-26f, -104f), new Vector2(648f, 388f), PanelShape.Sharp);
            _fkKickerSelectPanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;

            // 하단 FC 온라인 시그니처 네온 그린 라인 + 미세 테두리
            CreatePanel("FkSwapBottomGreen", _fkKickerSelectPanel.transform, fcNeonGreen,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 2.5f), PanelShape.Sharp);
            CreatePanel("FkSwapTopLine", _fkKickerSelectPanel.transform, new Color(1f, 1f, 1f, 0.14f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), PanelShape.Sharp);

            // 1. 상단 타이틀 바 ('키커 변경하기'  ...  [E] 닫기)
            GameObject headerBar = CreatePanel("FkSwapHeaderBar", _fkKickerSelectPanel.transform, fcHeaderDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 36f), PanelShape.Sharp);
            CreateText("FkSwapHeaderTitle", headerBar.transform, "키커 변경하기", 16, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.60f, 1f), new Vector2(16f, 0f), Vector2.zero);

            GameObject closeArea = CreateUiElement("FkSwapCloseBtn", headerBar.transform);
            RectTransform closeRt = closeArea.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-12f, 0f);
            closeRt.sizeDelta = new Vector2(82f, 26f);
            UnityEngine.UI.Image closeHit = closeArea.AddComponent<UnityEngine.UI.Image>();
            closeHit.color = new Color(0f, 0f, 0f, 0f);
            closeHit.raycastTarget = true;
            UnityEngine.UI.Button closeBtn = closeArea.AddComponent<UnityEngine.UI.Button>();
            closeBtn.transition = UnityEngine.UI.Selectable.Transition.None;
            closeBtn.onClick.AddListener(() => _onFkKickerCloseClicked?.Invoke());

            GameObject closeCap = CreatePanel("CloseCapBorder", closeArea.transform, new Color(0.86f, 0.90f, 0.95f, 0.78f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(28f, 20f), PanelShape.Rounded);
            GameObject closeCapIn = CreatePanel("CloseCapIn", closeCap.transform, new Color(0.08f, 0.10f, 0.14f, 0.95f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2f, -2f), PanelShape.Rounded);
            CreateText("CloseCapTxt", closeCapIn.transform, "E", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);
            CreateText("CloseWordTxt", closeArea.transform, "닫기", 13, FontStyle.Bold, new Color(0.90f, 0.94f, 0.98f), TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(32f, 0f), new Vector2(-2f, 0f));

            // 2. 현재 키커  >>>  변경될 키커 비교 배너 (높이 74px)
            GameObject compareBar = CreatePanel("FkSwapCompareBar", _fkKickerSelectPanel.transform, fcCompareBg,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -36f), new Vector2(0f, 74f), PanelShape.Sharp);

            // 좌측: 현재 키커
            CreateText("CurKickerLbl", compareBar.transform, "현재 키커", 11, FontStyle.Bold,
                new Color(0.68f, 0.73f, 0.80f), TextAnchor.MiddleRight,
                new Vector2(0f, 0.52f), new Vector2(0.36f, 0.90f), new Vector2(12f, 0f), new Vector2(-4f, 0f));
            GameObject curPosPill = CreatePanel("CurPosPill", compareBar.transform, new Color(0.42f, 0.25f, 0.72f, 0.95f),
                new Vector2(0f, 0.26f), new Vector2(0f, 0.26f), new Vector2(0f, 0.5f),
                new Vector2(20f, 0f), new Vector2(38f, 19f), PanelShape.Sharp);
            _fkSwapCurPosText = CreateText("CurPosTxt", curPosPill.transform, "ST", 10, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true, bestFitSingleLine: true);
            _fkSwapCurNameText = CreateText("CurNameTxt", compareBar.transform, "크리스티아누 호날두", 15, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.06f), new Vector2(0.36f, 0.52f), new Vector2(64f, 0f), new Vector2(-2f, 0f), bestFitSingleLine: true);

            GameObject curAvatar = CreatePanel("CurAvatarCircle", compareBar.transform, new Color(0.14f, 0.24f, 0.44f, 0.96f),
                new Vector2(0.41f, 0.5f), new Vector2(0.41f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(48f, 48f));
            _fkSwapCurBadgeBg = curAvatar.GetComponent<UnityEngine.UI.Image>();
            _fkSwapCurBadgeBg.sprite = MaterialHelper.GetCircleSprite();
            GameObject curAvRing = CreatePanel("CurAvRing", curAvatar.transform, new Color(0.86f, 0.90f, 0.96f, 0.75f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            curAvRing.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();
            _fkSwapCurNumText = CreateText("CurAvNum", curAvatar.transform, "#7", 17, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

            // 중앙: 네온 그린 삼중 화살표 (>>>)
            CreateText("FkSwapArrows", compareBar.transform, ">>>", 20, FontStyle.Bold,
                fcNeonGreen, TextAnchor.MiddleCenter,
                new Vector2(0.45f, 0f), new Vector2(0.55f, 1f), Vector2.zero, Vector2.zero, useSportsFont: true);

            // 우측: 변경될 키커
            GameObject nextAvatar = CreatePanel("NextAvatarCircle", compareBar.transform, new Color(0.10f, 0.52f, 0.30f, 0.96f),
                new Vector2(0.59f, 0.5f), new Vector2(0.59f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(48f, 48f));
            _fkSwapNextBadgeBg = nextAvatar.GetComponent<UnityEngine.UI.Image>();
            _fkSwapNextBadgeBg.sprite = MaterialHelper.GetCircleSprite();
            GameObject nextAvRing = CreatePanel("NextAvRing", nextAvatar.transform, fcNeonGreen,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            nextAvRing.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();
            _fkSwapNextNumText = CreateText("NextAvNum", nextAvatar.transform, "#10", 17, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

            CreateText("NextKickerLbl", compareBar.transform, "변경될 키커", 11, FontStyle.Bold,
                fcNeonGreen, TextAnchor.MiddleLeft,
                new Vector2(0.65f, 0.52f), new Vector2(0.98f, 0.90f), new Vector2(4f, 0f), Vector2.zero);
            GameObject nextPosPill = CreatePanel("NextPosPill", compareBar.transform, new Color(0.12f, 0.56f, 0.88f, 0.95f),
                new Vector2(0.65f, 0.26f), new Vector2(0.65f, 0.26f), new Vector2(0f, 0.5f),
                new Vector2(4f, 0f), new Vector2(38f, 19f), PanelShape.Sharp);
            _fkSwapNextPosText = CreateText("NextPosTxt", nextPosPill.transform, "RW", 10, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true, bestFitSingleLine: true);
            _fkSwapNextNameText = CreateText("NextNameTxt", compareBar.transform, "리오넬 메시", 15, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0.65f, 0.06f), new Vector2(0.99f, 0.52f), new Vector2(48f, 0f), new Vector2(-10f, 0f), bestFitSingleLine: true);

            // 3. 능력치 컬럼 헤더 바 (높이 28px)
            GameObject colBar = CreatePanel("FkSwapColHeader", _fkKickerSelectPanel.transform, fcColHeadBg,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -110f), new Vector2(0f, 28f), PanelShape.Sharp);
            Color colHdrTxt = new Color(0.84f, 0.88f, 0.92f);
            CreateText("ColName", colBar.transform, "선수명", 12, FontStyle.Bold, colHdrTxt, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(42f, 0f), new Vector2(236f, 0f));
            CreateText("ColFk", colBar.transform, "프리킥", 12, FontStyle.Bold, colHdrTxt, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(236f, 0f), new Vector2(300f, 0f));
            CreateText("ColPwr", colBar.transform, "슛 파워", 12, FontStyle.Bold, colHdrTxt, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(300f, 0f), new Vector2(364f, 0f));
            CreateText("ColLong", colBar.transform, "중거리 슛", 12, FontStyle.Bold, colHdrTxt, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(364f, 0f), new Vector2(436f, 0f));
            CreateText("ColCrv", colBar.transform, "커브", 12, FontStyle.Bold, colHdrTxt, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(436f, 0f), new Vector2(496f, 0f));
            CreateText("ColFoot", colBar.transform, "왼발/오른발", 11, FontStyle.Bold, colHdrTxt, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(496f, 0f), new Vector2(568f, 0f));
            CreateText("ColAbility", colBar.transform, "수행능력", 12, FontStyle.Bold, colHdrTxt, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(568f, 0f), new Vector2(646f, 0f));

            // 4. 5개 후보 선수 행 (클릭 즉시 선택 / ↑↓ 이동 / S·Enter 확정 — 하이라이트 행은 순백색 바 + 다크 텍스트!)
            for (int r = 0; r < 5; r++)
            {
                int slotIdx = r;
                FkKickerRowUi rowUi = new FkKickerRowUi();
                GameObject rowObj = CreatePanel("FkSwapRow_" + r, _fkKickerSelectPanel.transform,
                    new Color(0.08f, 0.10f, 0.13f, 0.62f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -138f - r * 45f), new Vector2(0f, 44f), PanelShape.Sharp);
                rowUi.root = rowObj;
                rowUi.bgImg = rowObj.GetComponent<UnityEngine.UI.Image>();
                rowUi.bgImg.raycastTarget = true;

                UnityEngine.UI.Button rowBtn = rowObj.AddComponent<UnityEngine.UI.Button>();
                rowBtn.targetGraphic = rowUi.bgImg;
                rowBtn.transition = UnityEngine.UI.Selectable.Transition.None;
                rowBtn.onClick.AddListener(() => _onFkKickerRowClicked?.Invoke(_fkKickerScrollStart + slotIdx));

                CreatePanel("RowSep", rowObj.transform, new Color(1f, 1f, 1f, 0.08f),
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1f));

                // 선택된 행 좌측 검정 원형 [S] 확정 아이콘 (레퍼런스의 검정 원형 A 버튼!)
                GameObject confBadge = CreatePanel("ConfirmCircle", rowObj.transform, new Color(0.08f, 0.10f, 0.14f, 1f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(22f, 0f), new Vector2(24f, 24f));
                confBadge.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleSprite();
                CreateText("ConfirmKey", confBadge.transform, "S", 12, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);
                rowUi.confirmBadgeObj = confBadge;

                // 포지션 태그 필
                GameObject posPill = CreatePanel("RowPosPill", rowObj.transform, new Color(0.42f, 0.25f, 0.72f, 0.96f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(42f, 0f), new Vector2(36f, 20f), PanelShape.Sharp);
                rowUi.posPillBg = posPill.GetComponent<UnityEngine.UI.Image>();
                rowUi.posPillText = CreateText("RowPosTxt", posPill.transform, "ST", 10, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // 선수명 & 4대 프리킥 능력치
                rowUi.nameText = CreateText("RowName", rowObj.transform, "선수명", 15, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(84f, 0f), new Vector2(236f, 0f), bestFitSingleLine: true);
                rowUi.fkText = CreateText("RowFk", rowObj.transform, "92", 16, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(236f, 0f), new Vector2(300f, 0f), useSportsFont: true);
                rowUi.pwrText = CreateText("RowPwr", rowObj.transform, "90", 16, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(300f, 0f), new Vector2(364f, 0f), useSportsFont: true);
                rowUi.longText = CreateText("RowLong", rowObj.transform, "91", 16, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(364f, 0f), new Vector2(436f, 0f), useSportsFont: true);
                rowUi.crvText = CreateText("RowCrv", rowObj.transform, "95", 16, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(436f, 0f), new Vector2(496f, 0f), useSportsFont: true);

                // 왼발 / 오른발 등급 아이콘 2개 (초록색 둥근 발바닥 필)
                GameObject lfBox = CreatePanel("LeftFootPill", rowObj.transform, fcNeonGreen,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(520f, 0f), new Vector2(20f, 24f), PanelShape.Pill);
                rowUi.leftFootBg = lfBox.GetComponent<UnityEngine.UI.Image>();
                rowUi.leftFootText = CreateText("LeftFootVal", lfBox.transform, "5", 12, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

                GameObject rfBox = CreatePanel("RightFootPill", rowObj.transform, fcNeonGreen,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(544f, 0f), new Vector2(20f, 24f), PanelShape.Pill);
                rowUi.rightFootBg = rfBox.GetComponent<UnityEngine.UI.Image>();
                rowUi.rightFootText = CreateText("RightFootVal", rfBox.transform, "5", 12, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

                // 수행능력 5칸 사선 바 (/////)
                for (int b = 0; b < 5; b++)
                {
                    GameObject barObj = CreatePanel("RatingBar_" + b, rowObj.transform, Color.white,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(586f + b * 9.5f, 0f), new Vector2(5.5f, 15f), PanelShape.Sharp);
                    barObj.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -18f);
                    rowUi.ratingBars[b] = barObj.GetComponent<UnityEngine.UI.Image>();
                }

                _fkKickerRows[r] = rowUi;
            }

            // 5. 하단 미니 조작 안내 줄
            CreateText("FkSwapFooterHint", _fkKickerSelectPanel.transform,
                "↑↓ 이동  ·  [S / Enter / 클릭] 키커 변경 확정  ·  [E / Esc] 닫기", 11, FontStyle.Bold,
                new Color(0.76f, 0.82f, 0.88f, 0.90f), TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(12f, 3f), new Vector2(-14f, 23f));

            _fkKickerSelectPanel.SetActive(false);
        }

        public void ShowFreeKickKickerSelectPanel(
            SoccerPlayerController currentKicker,
            IReadOnlyList<SoccerPlayerController> rankedCandidates,
            int highlightedIndex,
            Action<int> onRowClicked,
            Action onCloseClicked)
        {
            if (_fkKickerSelectPanel == null || rankedCandidates == null || rankedCandidates.Count == 0)
                return;

            _onFkKickerRowClicked = onRowClicked;
            _onFkKickerCloseClicked = onCloseClicked;

            int count = rankedCandidates.Count;
            int hlIdx = Mathf.Clamp(highlightedIndex, 0, count - 1);
            if (hlIdx < _fkKickerScrollStart)
                _fkKickerScrollStart = hlIdx;
            else if (hlIdx >= _fkKickerScrollStart + 5)
                _fkKickerScrollStart = hlIdx - 4;
            _fkKickerScrollStart = Mathf.Clamp(_fkKickerScrollStart, 0, Mathf.Max(0, count - 5));

            // 비교 배너: 현재 키커 vs 변경될 키커
            PlayerProfile curProf = currentKicker != null ? currentKicker.Profile : null;
            PlayerProfile candProf = rankedCandidates[hlIdx] != null ? rankedCandidates[hlIdx].Profile : null;

            if (curProf != null)
            {
                SetTextIfChanged(_fkSwapCurPosText, string.IsNullOrEmpty(curProf.positionCode) ? "FW" : curProf.positionCode);
                if (_fkSwapCurPosText != null && _fkSwapCurPosText.transform.parent != null)
                {
                    UnityEngine.UI.Image pillImg = _fkSwapCurPosText.transform.parent.GetComponent<UnityEngine.UI.Image>();
                    if (pillImg != null) pillImg.color = GetPositionBadgeColor(curProf.positionCode, curProf.positionLine);
                }
                SetTextIfChanged(_fkSwapCurNameText, FormatShortPlayerName(curProf.playerName));
                SetTextIfChanged(_fkSwapCurNumText, $"#{curProf.jerseyNumber}");
                if (_fkSwapCurBadgeBg != null) _fkSwapCurBadgeBg.color = curProf.jerseyPrimaryColor;
            }
            if (candProf != null)
            {
                SetTextIfChanged(_fkSwapNextPosText, string.IsNullOrEmpty(candProf.positionCode) ? "FW" : candProf.positionCode);
                if (_fkSwapNextPosText != null && _fkSwapNextPosText.transform.parent != null)
                {
                    UnityEngine.UI.Image pillImg = _fkSwapNextPosText.transform.parent.GetComponent<UnityEngine.UI.Image>();
                    if (pillImg != null) pillImg.color = GetPositionBadgeColor(candProf.positionCode, candProf.positionLine);
                }
                SetTextIfChanged(_fkSwapNextNameText, FormatShortPlayerName(candProf.playerName));
                SetTextIfChanged(_fkSwapNextNumText, $"#{candProf.jerseyNumber}");
                if (_fkSwapNextBadgeBg != null) _fkSwapNextBadgeBg.color = candProf.jerseyPrimaryColor;
            }

            Color whiteRowBg = new Color(0.98f, 0.99f, 1.0f, 0.98f);
            Color darkInk = new Color(0.08f, 0.10f, 0.14f, 1f);
            Color mutedCurrentInk = new Color(0.62f, 0.66f, 0.72f, 0.85f);
            Color normalWhiteInk = new Color(0.95f, 0.97f, 1.0f, 0.96f);
            Color strongFootCol = new Color(0.10f, 0.78f, 0.36f, 1f);
            Color midFootCol = new Color(0.28f, 0.62f, 0.38f, 0.92f);
            Color weakFootCol = new Color(0.36f, 0.42f, 0.48f, 0.88f);

            for (int r = 0; r < 5; r++)
            {
                FkKickerRowUi ui = _fkKickerRows[r];
                if (ui == null || ui.root == null) continue;

                int dataIdx = _fkKickerScrollStart + r;
                if (dataIdx >= count || rankedCandidates[dataIdx] == null || rankedCandidates[dataIdx].Profile == null)
                {
                    ui.root.SetActive(false);
                    continue;
                }

                ui.root.SetActive(true);
                SoccerPlayerController cand = rankedCandidates[dataIdx];
                PlayerProfile p = cand.Profile;
                bool isHighlighted = dataIdx == hlIdx;
                bool isCurrent = cand == currentKicker;

                int fkStat = Mathf.Clamp(Mathf.RoundToInt(p.curve * 0.55f + p.longShots * 0.30f + p.finishing * 0.15f), 40, 99);
                int pwrStat = Mathf.Clamp(p.shotPower, 40, 99);
                int longStat = Mathf.Clamp(p.longShots, 40, 99);
                int crvStat = Mathf.Clamp(p.curve, 40, 99);
                float avgFk = (fkStat + pwrStat + longStat + crvStat) * 0.25f;
                int filledBars = Mathf.Clamp(Mathf.RoundToInt(Mathf.InverseLerp(60f, 94f, avgFk) * 4f) + 1, 1, 5);

                ui.bgImg.color = isHighlighted
                    ? whiteRowBg
                    : ((r % 2 == 0) ? new Color(0.08f, 0.10f, 0.13f, 0.58f) : new Color(0.11f, 0.13f, 0.17f, 0.66f));
                ui.confirmBadgeObj.SetActive(isHighlighted);

                Color rowTxtCol = isHighlighted ? darkInk : (isCurrent ? mutedCurrentInk : normalWhiteInk);
                ui.posPillBg.color = GetPositionBadgeColor(p.positionCode, p.positionLine);
                SetTextIfChanged(ui.posPillText, string.IsNullOrEmpty(p.positionCode) ? "FW" : p.positionCode);

                SetTextIfChanged(ui.nameText, FormatShortPlayerName(p.playerName));
                SetTextIfChanged(ui.fkText, fkStat.ToString());
                SetTextIfChanged(ui.pwrText, pwrStat.ToString());
                SetTextIfChanged(ui.longText, longStat.ToString());
                SetTextIfChanged(ui.crvText, crvStat.ToString());
                ui.nameText.color = rowTxtCol;
                ui.fkText.color = rowTxtCol;
                ui.pwrText.color = rowTxtCol;
                ui.longText.color = rowTxtCol;
                ui.crvText.color = rowTxtCol;

                int lf = p.LeftFootRating;
                int rf = p.RightFootRating;
                SetTextIfChanged(ui.leftFootText, lf.ToString());
                SetTextIfChanged(ui.rightFootText, rf.ToString());
                ui.leftFootBg.color = lf >= 5 ? strongFootCol : (lf >= 4 ? midFootCol : weakFootCol);
                ui.rightFootBg.color = rf >= 5 ? strongFootCol : (rf >= 4 ? midFootCol : weakFootCol);

                Color barOnCol = isHighlighted ? darkInk : (isCurrent ? mutedCurrentInk : Color.white);
                Color barOffCol = isHighlighted ? new Color(0.74f, 0.78f, 0.84f, 0.85f) : new Color(0.32f, 0.36f, 0.42f, 0.55f);
                for (int b = 0; b < 5; b++)
                    ui.ratingBars[b].color = b < filledBars ? barOnCol : barOffCol;
            }

            if (_fkControlsBarRoot != null && _fkControlsBarRoot.activeSelf)
                _fkControlsBarRoot.SetActive(false);
            if (!_fkKickerSelectPanel.activeSelf)
                _fkKickerSelectPanel.SetActive(true);
        }

        public void HideFreeKickKickerSelectPanel()
        {
            if (_fkKickerSelectPanel != null && _fkKickerSelectPanel.activeSelf)
                _fkKickerSelectPanel.SetActive(false);
        }

        public void HideFifaDirectFreeKickWidgets()
        {
            if (_fkDistBadgeRoot != null && _fkDistBadgeRoot.activeSelf) _fkDistBadgeRoot.SetActive(false);
            if (_fkKickerCardRoot != null && _fkKickerCardRoot.activeSelf) _fkKickerCardRoot.SetActive(false);
            if (_fkSpinDialRoot != null && _fkSpinDialRoot.activeSelf) _fkSpinDialRoot.SetActive(false);
            if (_fkPowerBarRoot != null && _fkPowerBarRoot.activeSelf) _fkPowerBarRoot.SetActive(false);
            if (_fkControlsBarRoot != null && _fkControlsBarRoot.activeSelf) _fkControlsBarRoot.SetActive(false);
            if (_fkKickerSelectPanel != null && _fkKickerSelectPanel.activeSelf) _fkKickerSelectPanel.SetActive(false);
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
            string timedFlashMsg = null,
            Vector3? ballWorldPos = null,
            Vector3? goalCenterWorldPos = null)
        {
            if (!active || kickerProfile == null)
            {
                HideFifaDirectFreeKickWidgets();
                return;
            }

            if (_freeKickHudRoot != null && !_freeKickHudRoot.activeSelf)
                _freeKickHudRoot.SetActive(true);
            if (_mainCam == null)
                _mainCam = Camera.main;
            RectTransform canvasRt = _mainCanvas != null ? _mainCanvas.GetComponent<RectTransform>() : null;

            // 1) 골대 크로스바 위 원형 거리 배지 (20.5m / 28.8m — 직접 프리킥 전용!)
            if (_fkDistBadgeRoot != null)
            {
                bool showDist = !isPenaltyKick;
                if (_fkDistBadgeRoot.activeSelf != showDist)
                    _fkDistBadgeRoot.SetActive(showDist);
                if (showDist)
                {
                    SetTextIfChanged(_fkDistBadgeText, $"{distanceMeters:F1}m");
                    if (_fkDistBadgeRect != null && goalCenterWorldPos.HasValue && _mainCam != null && canvasRt != null)
                    {
                        Vector3 goalTopWorld = goalCenterWorldPos.Value + Vector3.up * 3.85f;
                        Vector3 sp = _mainCam.WorldToScreenPoint(goalTopWorld);
                        if (sp.z > 0.1f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out Vector2 lp))
                        {
                            lp.x = Mathf.Clamp(lp.x, -760f, 760f);
                            lp.y = Mathf.Clamp(lp.y, 40f, 445f);
                            _fkDistBadgeRect.anchoredPosition = lp;
                        }
                    }
                }
            }

            // 2) 좌측 상단 컴팩트 1줄 키커 요약 바 (스코어보드 아래 깔끔 정렬)
            if (_fkKickerCardRoot != null)
            {
                if (!_fkKickerCardRoot.activeSelf) _fkKickerCardRoot.SetActive(true);
                string footStr = kickerProfile.preferredFoot == PreferredFoot.Left ? "왼발" : "오른발";
                int fkAcc = Mathf.Clamp(Mathf.RoundToInt(kickerProfile.curve * 0.55f + kickerProfile.longShots * 0.30f + kickerProfile.finishing * 0.15f), 40, 99);
                int crv = Mathf.Clamp(kickerProfile.curve, 40, 99);
                int pwr = Mathf.Clamp(kickerProfile.shotPower, 40, 99);
                SetTextIfChanged(_fkKickerNameText, $"#{kickerProfile.jerseyNumber} {FormatShortPlayerName(kickerProfile.playerName)}");
                SetTextIfChanged(_fkKickerMetaText, $"FK {fkAcc} · 커브 {crv} · 파워 {pwr} · {footStr}");
            }

            // 3) 공 중앙 밀착 스핀 링 + 플로팅 킥 스타일 + 슬림 4칸 파워바 + 하단 2줄 키힌트
            if (_fkSpinDialRoot != null)
            {
                if (!_fkSpinDialRoot.activeSelf) _fkSpinDialRoot.SetActive(true);
                bool showSpin = !isPenaltyKick;
                if (_fkSpinRingCluster != null && _fkSpinRingCluster.activeSelf != showSpin)
                    _fkSpinRingCluster.SetActive(showSpin);
                if (_fkSpinKeyHintsGroup != null && _fkSpinKeyHintsGroup.activeSelf != showSpin)
                    _fkSpinKeyHintsGroup.SetActive(showSpin);

                if (_fkSpinDialRect != null)
                {
                    Vector2 targetAnchor = isPenaltyKick ? new Vector2(0f, -260f) : new Vector2(0f, -210f);
                    if (showSpin && ballWorldPos.HasValue && _mainCam != null && canvasRt != null)
                    {
                        Vector3 sp = _mainCam.WorldToScreenPoint(ballWorldPos.Value + Vector3.up * 0.16f);
                        if (sp.z > 0.1f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out Vector2 lp))
                        {
                            lp.x = Mathf.Clamp(lp.x, -560f, 560f);
                            lp.y = Mathf.Clamp(lp.y, -285f, 40f);
                            targetAnchor = lp;
                        }
                    }
                    _fkSpinDialRect.anchoredPosition = targetAnchor;
                }

                if (showSpin)
                {
                    float dotX = Mathf.Clamp(spinPoint.x, -1f, 1f) * 40f;
                    float dotY = Mathf.Clamp(spinPoint.y, -1f, 1f) * 40f;
                    if (_fkSpinDotRect != null)
                        _fkSpinDotRect.anchoredPosition = new Vector2(dotX, dotY);
                    if (_fkSpinArrowRightRect != null)
                        _fkSpinArrowRightRect.anchoredPosition = new Vector2(16f, dotY);
                    if (_fkSpinArrowBottomRect != null)
                        _fkSpinArrowBottomRect.anchoredPosition = new Vector2(dotX, -12f);
                    if (_fkSpinDotImg != null)
                    {
                        _fkSpinDotImg.color = Mathf.Abs(spinPoint.x) >= 0.22f
                            ? new Color(0.24f, 0.96f, 1.0f, 1f)
                            : (spinPoint.y < -0.25f ? new Color(1.0f, 0.80f, 0.20f, 1f) : Color.white);
                    }
                    SetTextIfChanged(_fkSpinStyleText, string.IsNullOrEmpty(shotStyleKor) ? "인사이드 커브 킥" : shotStyleKor);
                }
                else
                {
                    SetTextIfChanged(_fkSpinStyleText, "페널티킥 (PK)");
                }
            }

            // 4) 슬림 라운드 4칸 파워 게이지 + 타임드 피니싱 플래시
            if (_fkPowerBarRoot != null)
            {
                if (!_fkPowerBarRoot.activeSelf) _fkPowerBarRoot.SetActive(true);
                float c01 = Mathf.Clamp01(charge01);
                if (_fkPowerBarFill != null)
                {
                    _fkPowerBarFill.fillAmount = c01;
                    if (c01 < 0.55f)
                        _fkPowerBarFill.color = Color.Lerp(new Color(0.72f, 0.95f, 0.24f), new Color(0.98f, 0.88f, 0.18f), c01 / 0.55f);
                    else if (c01 < 0.85f)
                        _fkPowerBarFill.color = Color.Lerp(new Color(0.98f, 0.88f, 0.18f), new Color(1.0f, 0.46f, 0.12f), (c01 - 0.55f) / 0.30f);
                    else
                        _fkPowerBarFill.color = new Color(1.0f, 0.20f, 0.18f);
                }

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

            // 5) 우측 상단 미니멀 반투명 조작 키 스택 (키커 변경하기 창이 열려 있을 때는 겹치지 않도록 자동 숨김!)
            if (_fkControlsBarRoot != null)
            {
                bool showRightStack = !IsFreeKickKickerSelectOpen;
                if (_fkControlsBarRoot.activeSelf != showRightStack) _fkControlsBarRoot.SetActive(showRightStack);
                if (showRightStack && _fkRightHintKeys != null && _fkRightHintLabels != null && _fkRightHintKeys.Length >= 5)
                {
                    if (isPenaltyKick)
                    {
                        SetTextIfChanged(_fkRightHintKeys[0], "E"); SetTextIfChanged(_fkRightHintLabels[0], "키커 변경");
                        SetTextIfChanged(_fkRightHintKeys[1], "D"); SetTextIfChanged(_fkRightHintLabels[1], "파워 슛");
                        SetTextIfChanged(_fkRightHintKeys[2], "Z+D"); SetTextIfChanged(_fkRightHintLabels[2], "감아차기");
                        SetTextIfChanged(_fkRightHintKeys[3], "Q+D"); SetTextIfChanged(_fkRightHintLabels[3], "파넨카 칩 슛");
                        SetTextIfChanged(_fkRightHintKeys[4], "C/E+D"); SetTextIfChanged(_fkRightHintLabels[4], "느리게 / 빠르게");
                    }
                    else if (hasSecondKicker)
                    {
                        SetTextIfChanged(_fkRightHintKeys[0], "E"); SetTextIfChanged(_fkRightHintLabels[0], "키커 변경");
                        SetTextIfChanged(_fkRightHintKeys[1], "C+S"); SetTextIfChanged(_fkRightHintLabels[1], "추가 키커 레이오프");
                        SetTextIfChanged(_fkRightHintKeys[2], "C+D"); SetTextIfChanged(_fkRightHintLabels[2], "추가 키커 슛 (→S 페이크)");
                        SetTextIfChanged(_fkRightHintKeys[3], "D"); SetTextIfChanged(_fkRightHintLabels[3], "직접 슛 / 타임드 피니싱");
                        SetTextIfChanged(_fkRightHintKeys[4], "S/A"); SetTextIfChanged(_fkRightHintLabels[4], "패스 / 크로스");
                    }
                    else
                    {
                        SetTextIfChanged(_fkRightHintKeys[0], "E"); SetTextIfChanged(_fkRightHintLabels[0], "키커 변경");
                        SetTextIfChanged(_fkRightHintKeys[1], "C"); SetTextIfChanged(_fkRightHintLabels[1], "두 번째 키커 부르기");
                        SetTextIfChanged(_fkRightHintKeys[2], "Z"); SetTextIfChanged(_fkRightHintLabels[2], "세 번째 키커 부르기");
                        SetTextIfChanged(_fkRightHintKeys[3], "D"); SetTextIfChanged(_fkRightHintLabels[3], "직접 슛 / 타임드 피니싱");
                        SetTextIfChanged(_fkRightHintKeys[4], "S/A"); SetTextIfChanged(_fkRightHintLabels[4], "패스 / 크로스");
                    }
                }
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

                // 직접 프리킥에서는 FC 온라인 Composed Ballistics(공 중앙 스핀 링 + 3D 시안 궤적선 + 골대 상단 거리 배지)만 깔끔하게 표시!
                if (!isPenaltyKick && !isDistantPassKick)
                {
                    if (_freeKickReticleRect != null && _freeKickReticleRect.gameObject.activeSelf)
                        _freeKickReticleRect.gameObject.SetActive(false);
                    if (_freeKickGaugeObj != null && _freeKickGaugeObj.activeSelf)
                        _freeKickGaugeObj.SetActive(false);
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
            // [유저 요구사항] 골 득점 시 화면을 가리는 거추장스러운 골 배너는 표시하지 않음
            HideGoalCelebrationBanner();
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

            // 타이틀 시작 화면 버튼 은은한 브리딩 스케일
            if (_titleScreenPanel != null && _titleScreenPanel.activeSelf && _titleStartBtnRect != null)
            {
                float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * 3.4f) * 0.018f;
                _titleStartBtnRect.localScale = new Vector3(pulse, pulse, 1f);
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
            Color fcGlassDark = new Color(0.05f, 0.07f, 0.11f, 0.92f);
            Color fcHairline = new Color(1f, 1f, 1f, 0.12f);

            _refCardPanel = CreatePanel("RefereeCardBroadcastPopup", canvasRoot, fcGlassDark,
                new Vector2(0.5f, 0.84f), new Vector2(0.5f, 0.84f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(640f, 124f), PanelShape.Sharp);
            CreatePanel("RefBorderL", _refCardPanel.transform, fcHairline, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("RefBorderR", _refCardPanel.transform, fcHairline, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("RefBorderB", _refCardPanel.transform, fcHairline, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1f));

            GameObject bar = CreatePanel("RefCardTopAccent", _refCardPanel.transform,
                new Color(1.0f, 0.86f, 0.10f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3.5f), PanelShape.Sharp);
            _refCardAccentBar = bar.GetComponent<UnityEngine.UI.Image>();

            // 좌측 심판 카드 그래픽 (샤프 FC 온라인 스타일)
            GameObject card2 = CreatePanel("RefCardIconSecondary", _refCardPanel.transform,
                new Color(1.0f, 0.86f, 0.10f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(54f, -3f), new Vector2(44f, 64f), PanelShape.Sharp);
            card2.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, 12f);
            _refCardIconSecondary = card2.GetComponent<UnityEngine.UI.Image>();
            card2.SetActive(false);

            GameObject card1 = CreatePanel("RefCardIconPrimary", _refCardPanel.transform,
                new Color(1.0f, 0.86f, 0.10f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(70f, 0f), new Vector2(48f, 70f), PanelShape.Sharp);
            card1.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -6f);
            _refCardIconPrimary = card1.GetComponent<UnityEngine.UI.Image>();

            _refCardHeaderText = CreateText("RefCardHeader", _refCardPanel.transform,
                "YELLOW CARD  ·  경고", 15, FontStyle.Bold, new Color(1.0f, 0.88f, 0.22f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(126f, -34f), new Vector2(-20f, -10f), useSportsFont: true, bestFitSingleLine: true);

            _refCardPlayerText = CreateText("RefCardPlayer", _refCardPanel.transform,
                "#4 버질 반 다이크", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(126f, -6f), new Vector2(-20f, 28f), bestFitSingleLine: true);

            _refCardDetailText = CreateText("RefCardDetail", _refCardPanel.transform,
                "위험한 백태클 반칙!", 15, FontStyle.Bold, new Color(0.90f, 0.93f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(126f, 28f), new Vector2(-20f, 52f), bestFitSingleLine: true);

            _refCardSetPieceText = CreateText("RefCardSetPiece", _refCardPanel.transform,
                "직접 프리킥 선언!", 13, FontStyle.Normal, new Color(0.68f, 0.86f, 1.0f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(126f, 8f), new Vector2(-20f, 28f), bestFitSingleLine: true);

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
            Color fcBarBlack = new Color(0.03f, 0.04f, 0.07f, 0.92f);
            Color fcHairline = new Color(1f, 1f, 1f, 0.14f);

            _protestCutscenePanel = CreateUiElement("RefereeProtestCutsceneOverlay", canvasRoot);
            StretchFull(_protestCutscenePanel.GetComponent<RectTransform>());
            UnityEngine.UI.Image hitArea = _protestCutscenePanel.AddComponent<UnityEngine.UI.Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            hitArea.raycastTarget = true;
            UnityEngine.UI.Button skipBtn = _protestCutscenePanel.AddComponent<UnityEngine.UI.Button>();
            skipBtn.transition = UnityEngine.UI.Selectable.Transition.None;
            skipBtn.onClick.AddListener(() => _protestSkipRequested = true);

            // 상단 시네마틱 브로드캐스트 바 (56px)
            CreatePanel("ProtestTopBar", _protestCutscenePanel.transform, fcBarBlack,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 56f), PanelShape.Sharp);
            CreatePanel("ProtestTopLine", _protestCutscenePanel.transform, fcHairline,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -56f), new Vector2(0f, 1.5f), PanelShape.Sharp);

            _protestContextTagText = CreateText("ProtestContextTag", _protestCutscenePanel.transform,
                "CONTROVERSIAL CALL  ·  판정 항의", 16, FontStyle.Bold, new Color(0.96f, 0.84f, 0.28f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.65f, 1f), new Vector2(28f, -56f), new Vector2(0f, 0f));

            GameObject livePill = CreatePanel("ProtestLivePill", _protestCutscenePanel.transform,
                new Color(0.86f, 0.16f, 0.18f, 0.96f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-28f, -28f), new Vector2(158f, 26f), PanelShape.Sharp);
            CreateText("ProtestLiveLabel", livePill.transform,
                "LIVE · PROTEST", 12, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f), useSportsFont: true);

            // 하단 시네마틱 대화 자막 바 (114px)
            CreatePanel("ProtestBotBar", _protestCutscenePanel.transform, fcBarBlack,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 114f), PanelShape.Sharp);
            CreatePanel("ProtestBotLine", _protestCutscenePanel.transform, new Color(0.10f, 0.84f, 0.37f, 0.90f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 114f), new Vector2(0f, 2f), PanelShape.Sharp);

            GameObject spBadge = CreatePanel("ProtestSpeakerBadge", _protestCutscenePanel.transform,
                new Color(0.11f, 0.37f, 0.85f, 0.98f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 74f), new Vector2(280f, 30f), PanelShape.Sharp);
            _protestSpeakerBadgeBg = spBadge.GetComponent<UnityEngine.UI.Image>();
            _protestSpeakerNameText = CreateText("ProtestSpeakerName", spBadge.transform,
                "크리스티아누 호날두", 16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f), bestFitSingleLine: true);

            _protestQuoteText = CreateText("ProtestQuote", _protestCutscenePanel.transform,
                "\"공 먼저 건드렸잖아요 심판님!! 이게 왜 파울이에요?!\"", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(60f, 18f), new Vector2(-60f, 70f), bestFitSingleLine: true);

            CreateText("ProtestSkipHint", _protestCutscenePanel.transform,
                "Space / 클릭 스킵", 13, FontStyle.Normal, new Color(0.68f, 0.74f, 0.82f, 0.85f), TextAnchor.MiddleRight,
                new Vector2(0.75f, 0f), new Vector2(1f, 0f), new Vector2(0f, 8f), new Vector2(-28f, 30f));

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
            Color fcGlassDark = new Color(0.05f, 0.07f, 0.11f, 0.90f);
            Color fcNeonGreen = new Color(0.10f, 0.84f, 0.37f, 1.0f);
            Color fcHairline = new Color(1f, 1f, 1f, 0.12f);

            _replayOverlayPanel = CreateUiElement("SlowMoReplayOverlay", canvasRoot);
            StretchFull(_replayOverlayPanel.GetComponent<RectTransform>());

            // 상단 좌측 FC 온라인 샤프 슬로우모션 리플레이 바 (288 x 36)
            GameObject topLeft = CreatePanel("ReplayBadge", _replayOverlayPanel.transform, fcGlassDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -20f), new Vector2(288f, 36f), PanelShape.Sharp);
            CreatePanel("ReplayLeftAccent", topLeft.transform, new Color(0.95f, 0.22f, 0.20f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 0f));
            GameObject recDot = CreatePanel("ReplayRecDot", topLeft.transform, new Color(1.0f, 0.22f, 0.20f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(20f, 0f), new Vector2(10f, 10f));
            recDot.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleSprite();
            CreateText("ReplayBadgeText", topLeft.transform,
                "SLOW-MO REPLAY  ·  0.34x", 14, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(34f, 0f), new Vector2(-12f, 0f), useSportsFont: true, bestFitSingleLine: true);

            // 상단 우측 [S] 스킵 샤프 버튼
            CreateButton("ReplaySkipBtn", _replayOverlayPanel.transform,
                "[S] 리플레이 스킵  ▶", 14,
                fcGlassDark, new Color(0.84f, 0.96f, 0.44f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(184f, 36f),
                () => _replaySkipRequested = true,
                PanelShape.Sharp);

            // 하단 슬림 리플레이 자막 + 네온 그린 진행 게이지 (680 x 62)
            GameObject botBar = CreatePanel("ReplayBottomBar", _replayOverlayPanel.transform, fcGlassDark,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 22f), new Vector2(680f, 62f), PanelShape.Sharp);
            CreatePanel("ReplayBotLine", botBar.transform, fcHairline, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1f));
            _replayTitleText = CreateText("ReplayTitleText", botBar.transform,
                "반칙 순간 슬로우모션 리플레이", 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.34f), new Vector2(1f, 1f), new Vector2(20f, 0f), new Vector2(-20f, -4f), bestFitSingleLine: true);

            GameObject track = CreatePanel("ReplayProgressTrack", botBar.transform,
                new Color(0.14f, 0.18f, 0.24f, 0.90f),
                new Vector2(0.04f, 0.14f), new Vector2(0.96f, 0.24f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);
            GameObject fill = CreatePanel("ReplayProgressFill", track.transform, fcNeonGreen,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);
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
            Color fcGlassDark = new Color(0.05f, 0.07f, 0.11f, 0.92f);
            Color fcRoyalBlue = new Color(0.11f, 0.37f, 0.85f, 1.0f);
            Color fcHairline = new Color(1f, 1f, 1f, 0.12f);

            _varOverlayPanel = CreateUiElement("VarOnFieldReviewOverlay", canvasRoot);
            StretchFull(_varOverlayPanel.GetComponent<RectTransform>());

            // 상단 FC 온라인 샤프 VAR 판독 배너 (720 x 124 — 화면 시야 확보!)
            GameObject card = CreatePanel("VarBannerCard", _varOverlayPanel.transform, fcGlassDark,
                new Vector2(0.5f, 0.86f), new Vector2(0.5f, 0.86f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 124f), PanelShape.Sharp);
            CreatePanel("VarBorderL", card.transform, fcHairline, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("VarBorderR", card.transform, fcHairline, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("VarBorderB", card.transform, fcHairline, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1f));

            GameObject accent = CreatePanel("VarTopAccent", card.transform,
                new Color(0.10f, 0.84f, 0.37f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3.5f), PanelShape.Sharp);
            _varAccentBar = accent.GetComponent<UnityEngine.UI.Image>();

            // 좌측 FC 온라인 로열 블루 VAR 모노그램 박스
            GameObject varLogo = CreatePanel("VarLogoBox", card.transform, fcRoyalBlue,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(106f, 76f), PanelShape.Sharp);
            CreateText("VarLogoLabel", varLogo.transform,
                "VAR", 36, FontStyle.BoldAndItalic, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

            _varHeaderText = CreateText("VarHeaderText", card.transform,
                "VAR  ·  ON-FIELD REVIEW", 14, FontStyle.Bold, new Color(0.78f, 0.95f, 0.16f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(138f, -34f), new Vector2(-20f, -10f), useSportsFont: true, bestFitSingleLine: true);
            _varVerdictText = CreateText("VarVerdictText", card.transform,
                "온필드 모니터 정밀 판독 중...", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(138f, -12f), new Vector2(-20f, 26f), bestFitSingleLine: true);
            _varStatusText = CreateText("VarStatusText", card.transform,
                "주심이 오프사이드 및 접촉 순간을 정밀 판독하고 있습니다.", 14, FontStyle.Normal, new Color(0.80f, 0.86f, 0.94f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(138f, 12f), new Vector2(-20f, 36f), bestFitSingleLine: true);

            // 우측 상단 [S] 스킵 샤프 버튼
            CreateButton("VarSkipBtn", _varOverlayPanel.transform,
                "[S] VAR 스킵  ▶", 14,
                fcGlassDark, new Color(0.84f, 0.96f, 0.44f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(168f, 36f),
                () => _varSkipRequested = true,
                PanelShape.Sharp);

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
            // 기능에 꼭 필요한 요소만 남긴 깔끔한 FC 온라인 플로팅 매치 로비 (장식용 탑바·가짜 탭 완전 제거!)
            Color fcModalBg = new Color(0.06f, 0.08f, 0.12f, 0.88f);
            Color fcCardBg = new Color(0.10f, 0.13f, 0.18f, 0.94f);
            Color fcRoyalBlue = new Color(0.11f, 0.37f, 0.85f, 1.0f);
            Color fcNeonGreen = new Color(0.10f, 0.84f, 0.37f, 1.0f);
            Color fcSkyTag = new Color(0.12f, 0.62f, 0.96f, 1.0f);
            Color fcHairline = new Color(1f, 1f, 1f, 0.12f);
            Color fcInkDark = new Color(0.04f, 0.08f, 0.06f, 1.0f);

            _titleScreenPanel = CreatePanel("TitleScreenOverlay", canvasRoot,
                new Color(0.02f, 0.03f, 0.06f, 0.24f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);

            // 중앙-하단 플로팅 FC 온라인 매치 로비 카드 (1160 x 478 — 상단 3D 경기장 파노라마 개방!)
            GameObject modal = CreatePanel("FcTitleModalWindow", _titleScreenPanel.transform, fcModalBg,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -56f), new Vector2(1160f, 478f), PanelShape.Sharp);
            CreatePanel("ModalBorderBot", modal.transform, fcNeonGreen, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2.5f));
            CreatePanel("ModalBorderLeft", modal.transform, fcHairline, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            CreatePanel("ModalBorderRight", modal.transform, fcHairline, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1f, 0f));

            // 2-A. FC 온라인 시그니처 로열 블루 헤더 바 (52px)
            GameObject blueHeader = CreatePanel("FcRoyalBlueHeader", modal.transform, fcRoyalBlue,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 52f), PanelShape.Sharp);
            CreatePanel("HeaderSheen", blueHeader.transform, new Color(0.50f, 0.80f, 1.0f, 0.18f),
                new Vector2(0f, 0.50f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, PanelShape.Sharp);
            CreateText("TitleMainLogo", blueHeader.transform, "SUPER MATCH  ·  팀 선택", 20, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.45f, 1f), new Vector2(28f, 0f), Vector2.zero);
            _titleMatchupPreviewText = CreateText("TitleMatchupSub", blueHeader.transform,
                "현재 베스트 11 (1P)   VS   옛날 베스트 11 (CPU)", 15, FontStyle.Bold,
                new Color(0.92f, 0.96f, 1.0f), TextAnchor.MiddleRight,
                new Vector2(0.42f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-28f, 0f),
                bestFitSingleLine: true);

            // 2-B. 팀 선택 카드 1: 현재 베스트 11 (좌측)
            GameObject cardCurrBorder = CreatePanel("TitleCardCurrentBorder", modal.transform, fcNeonGreen,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -72f), new Vector2(544f, 244f), PanelShape.Sharp);
            _titleCardCurrentBorder = cardCurrBorder.GetComponent<UnityEngine.UI.Image>();

            GameObject cardCurr = CreatePanel("TitleTeamCardCurrent", cardCurrBorder.transform, fcCardBg,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-4f, -4f), PanelShape.Sharp);
            _titleCardCurrentBg = cardCurr.GetComponent<UnityEngine.UI.Image>();
            _titleCardCurrentBg.raycastTarget = true;
            UnityEngine.UI.Button currBtn = cardCurr.AddComponent<UnityEngine.UI.Button>();
            currBtn.targetGraphic = _titleCardCurrentBg;
            currBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            currBtn.onClick.AddListener(() => _onTitleTeamSelectCallback?.Invoke(false));

            GameObject currThumb = CreatePanel("CurrThumbBox", cardCurr.transform, new Color(0.07f, 0.13f, 0.24f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(112f, 200f), PanelShape.Sharp);
            CreatePanel("CurrThumbAccent", currThumb.transform, fcSkyTag,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f));
            CreateText("CurrThumbCode", currThumb.transform, "2025\nXI", 28, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.26f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero, useSportsFont: true);
            CreateText("CurrThumbOvr", currThumb.transform, "OVR 92", 14, FontStyle.Bold,
                new Color(0.45f, 0.86f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.05f), new Vector2(1f, 0.28f), Vector2.zero, Vector2.zero, useSportsFont: true);

            _titleCardCurrentBadge = CreateText("CurrBadge", cardCurr.transform,
                "● 1P 선택됨  [F1]", 13, FontStyle.Bold, fcNeonGreen, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(148f, -44f), new Vector2(-18f, -18f),
                bestFitSingleLine: true);
            CreateText("CurrTitle", cardCurr.transform,
                "현재 베스트 11", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(148f, -94f), new Vector2(-18f, -50f));
            CreateText("CurrStars", cardCurr.transform,
                "음바페 · 뎀벨레 · 야말 · 콜 파머 · 반 다이크", 14, FontStyle.Normal, new Color(0.76f, 0.83f, 0.92f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(148f, -134f), new Vector2(-18f, -100f),
                bestFitSingleLine: true);
            CreatePanel("CurrBotLine", cardCurr.transform, fcHairline,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(66f, 52f), new Vector2(-164f, 1f));
            CreateText("CurrFooterL", cardCurr.transform, "공격 93   ·   미드 91   ·   수비 91", 13, FontStyle.Bold,
                new Color(0.70f, 0.84f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(148f, 14f), new Vector2(-18f, 44f));

            // 2-C. 팀 선택 카드 2: 옛날 베스트 11 (우측)
            GameObject cardLegBorder = CreatePanel("TitleCardLegendsBorder", modal.transform, fcHairline,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -72f), new Vector2(544f, 244f), PanelShape.Sharp);
            _titleCardLegendsBorder = cardLegBorder.GetComponent<UnityEngine.UI.Image>();

            GameObject cardLeg = CreatePanel("TitleTeamCardLegends", cardLegBorder.transform, fcCardBg,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-4f, -4f), PanelShape.Sharp);
            _titleCardLegendsBg = cardLeg.GetComponent<UnityEngine.UI.Image>();
            _titleCardLegendsBg.raycastTarget = true;
            UnityEngine.UI.Button legBtn = cardLeg.AddComponent<UnityEngine.UI.Button>();
            legBtn.targetGraphic = _titleCardLegendsBg;
            legBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            legBtn.onClick.AddListener(() => _onTitleTeamSelectCallback?.Invoke(true));

            GameObject legThumb = CreatePanel("LegThumbBox", cardLeg.transform, new Color(0.18f, 0.13f, 0.07f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(112f, 200f), PanelShape.Sharp);
            CreatePanel("LegThumbAccent", legThumb.transform, new Color(0.95f, 0.74f, 0.18f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f));
            CreateText("LegThumbCode", legThumb.transform, "ICON\nXI", 28, FontStyle.Bold,
                new Color(1.0f, 0.92f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.26f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero, useSportsFont: true);
            CreateText("LegThumbOvr", legThumb.transform, "OVR 96", 14, FontStyle.Bold,
                new Color(1.0f, 0.84f, 0.36f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.05f), new Vector2(1f, 0.28f), Vector2.zero, Vector2.zero, useSportsFont: true);

            _titleCardLegendsBadge = CreateText("LegBadge", cardLeg.transform,
                "CPU 상대  [F2]", 13, FontStyle.Bold, new Color(0.68f, 0.73f, 0.82f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(148f, -44f), new Vector2(-18f, -18f),
                bestFitSingleLine: true);
            CreateText("LegTitle", cardLeg.transform,
                "옛날 베스트 11", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(148f, -94f), new Vector2(-18f, -50f));
            CreateText("LegStars", cardLeg.transform,
                "호날두 · 메시 · 호나우두 · 마라도나 · 펠레", 14, FontStyle.Normal, new Color(0.92f, 0.86f, 0.76f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(148f, -134f), new Vector2(-18f, -100f),
                bestFitSingleLine: true);
            CreatePanel("LegBotLine", cardLeg.transform, fcHairline,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(66f, 52f), new Vector2(-164f, 1f));
            CreateText("LegFooterL", cardLeg.transform, "공격 97   ·   미드 95   ·   수비 94", 13, FontStyle.Bold,
                new Color(0.96f, 0.84f, 0.52f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(148f, 14f), new Vector2(-18f, 44f));

            // 2-D. 인라인 포메이션 선택 스트립 (1104 x 48px)
            GameObject formStrip = CreatePanel("TitleFormationSelectorBar", modal.transform, new Color(0.09f, 0.12f, 0.17f, 0.96f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -332f), new Vector2(1104f, 48f), PanelShape.Sharp);
            CreatePanel("FormStripLeftAccent", formStrip.transform, fcRoyalBlue,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 0f));

            CreateText("FormStripTitle", formStrip.transform, "포메이션 설정 [G]", 14, FontStyle.Bold,
                new Color(0.84f, 0.89f, 0.96f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(20f, 0f), new Vector2(190f, 0f));

            CreateButton("BtnTitleFormPrev", formStrip.transform, "◀", 14,
                new Color(0.15f, 0.19f, 0.27f, 1f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-176f, 0f), new Vector2(42f, 32f),
                () => _onFormationCycleCallback?.Invoke(-1), PanelShape.Sharp);

            _titleFormationLabel = CreateText("TitleFormationLabel", formStrip.transform,
                "포메이션: 4-3-3 어택  [G]", 15, FontStyle.Bold,
                new Color(0.58f, 0.88f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(-148f, 0f), new Vector2(148f, 0f),
                bestFitSingleLine: true);

            CreateButton("BtnTitleFormNext", formStrip.transform, "▶", 14,
                new Color(0.15f, 0.19f, 0.27f, 1f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(176f, 0f), new Vector2(42f, 32f),
                () => _onFormationCycleCallback?.Invoke(1), PanelShape.Sharp);

            CreateText("FormStripKeys", formStrip.transform, "F1/F2 팀 전환  ·  H 조작 가이드", 12, FontStyle.Normal,
                new Color(0.58f, 0.65f, 0.74f), TextAnchor.MiddleRight,
                new Vector2(0.68f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-18f, 0f));

            // 2-E. 하단 푸터 액션 바 + 깔끔한 네온 그린 [경기 시작] CTA (Mask/투명 사각형 버그 원천 제거!)
            CreatePanel("ModalFooterSep", modal.transform, fcHairline,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 78f), new Vector2(-56f, 1f), PanelShape.Sharp);

            CreateText("TitleBottomHint", modal.transform,
                "Space / Enter 또는 [경기 시작] 버튼을 누르면 매치업 인트로로 입장합니다.",
                13, FontStyle.Normal, new Color(0.66f, 0.72f, 0.80f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(28f, 14f), new Vector2(-310f, 66f));

            GameObject startBtn = CreatePanel("TitleStartButton", modal.transform, fcNeonGreen,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(-158f, 40f), new Vector2(260f, 48f), PanelShape.Sharp);
            _titleStartBtnRect = startBtn.GetComponent<RectTransform>();
            UnityEngine.UI.Image sImg = startBtn.GetComponent<UnityEngine.UI.Image>();
            sImg.raycastTarget = true;

            UnityEngine.UI.Button sb = startBtn.AddComponent<UnityEngine.UI.Button>();
            sb.targetGraphic = sImg;
            sb.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            UnityEngine.UI.ColorBlock scb = sb.colors;
            scb.normalColor = Color.white;
            scb.highlightedColor = new Color(1.10f, 1.12f, 1.08f, 1f);
            scb.pressedColor = new Color(0.80f, 0.86f, 0.82f, 1f);
            sb.colors = scb;
            sb.onClick.AddListener(TriggerTitleStartPressed);

            CreateText("StartBtnLabel", startBtn.transform,
                "경기 시작  ▶", 20, FontStyle.Bold, fcInkDark, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f));

            _titleScreenPanel.SetActive(false);
        }

        private void BuildVsIntroOverlay(Transform canvasRoot)
        {
            Color fcBarBlack = new Color(0.05f, 0.06f, 0.09f, 0.96f);
            Color fcRoyalBlue = new Color(0.12f, 0.41f, 0.87f, 1.0f);
            Color fcNeonGreen = new Color(0.10f, 0.83f, 0.37f, 1.0f);
            Color fcLimeYellow = new Color(0.78f, 0.94f, 0.16f, 1.0f);
            Color fcCardDark = new Color(0.08f, 0.10f, 0.14f, 0.96f);
            Color fcHairline = new Color(0.22f, 0.26f, 0.34f, 0.72f);

            _vsIntroPanel = CreatePanel("VsClashIntroOverlay", canvasRoot,
                new Color(0.03f, 0.04f, 0.07f, 0.84f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _vsIntroCanvasGroup = _vsIntroPanel.AddComponent<CanvasGroup>();
            UnityEngine.UI.Image bgHit = _vsIntroPanel.GetComponent<UnityEngine.UI.Image>();
            bgHit.raycastTarget = true;
            UnityEngine.UI.Button skipBtn = _vsIntroPanel.AddComponent<UnityEngine.UI.Button>();
            skipBtn.transition = UnityEngine.UI.Selectable.Transition.None;
            skipBtn.onClick.AddListener(SkipVsIntroIfReady);

            // 대각선 양진영 FC 온라인 로열 블루 & 다크 슬레이트 배경
            CreatePanel("VsBgLeft", _vsIntroPanel.transform,
                new Color(0.08f, 0.26f, 0.60f, 0.36f),
                new Vector2(0f, 0f), new Vector2(0.52f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero);
            CreatePanel("VsBgRight", _vsIntroPanel.transform,
                new Color(0.14f, 0.17f, 0.24f, 0.42f),
                new Vector2(0.48f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                Vector2.zero, Vector2.zero);

            // 중앙 대각선 라임-그린 광선 분할선
            GameObject slash = CreatePanel("VsCenterSlash", _vsIntroPanel.transform,
                new Color(0.78f, 0.94f, 0.16f, 0.82f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 1500f));
            slash.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -14f);

            // 상단·하단 FC 온라인 로열 블루 / 다크 브로드캐스트 바
            GameObject vsTopBar = CreatePanel("VsTopBar", _vsIntroPanel.transform, fcRoyalBlue,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 64f), PanelShape.Sharp);
            CreatePanel("VsTopSheen", vsTopBar.transform, new Color(0.50f, 0.80f, 1.0f, 0.22f),
                new Vector2(0f, 0.52f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            CreateText("VsTopTitle", vsTopBar.transform,
                "FC ONLINE 3D  ·  OFFICIAL SUPER MATCH",
                21, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-20f, 0f),
                useSportsFont: true);

            GameObject vsBotBar = CreatePanel("VsBotBar", _vsIntroPanel.transform, fcBarBlack,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 58f), PanelShape.Sharp);
            CreatePanel("VsBotLine", vsBotBar.transform, fcHairline,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1.5f));
            CreateText("VsBotSub", vsBotBar.transform,
                "OLD TRAFFORD  ·  11 vs 11 SUPER MATCH  ·  선발 라인업 공개 중...  (클릭 / Space 스킵)",
                17, FontStyle.Bold, new Color(0.84f, 0.90f, 0.96f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-20f, 0f));

            // ── 좌측 팀 배너 (1P MY TEAM — 다크 슬레이트 + 로열 블루 & 네온 그린 상단 라인) ──
            GameObject leftBanner = CreatePanel("VsLeftBanner", _vsIntroPanel.transform, fcCardDark,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-460f, 0f), new Vector2(740f, 290f), PanelShape.Sharp);
            _vsLeftBannerRect = leftBanner.GetComponent<RectTransform>();
            leftBanner.AddComponent<UnityEngine.UI.RectMask2D>();
            CreatePanel("VsLeftTopLine", leftBanner.transform, fcRoyalBlue,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f));
            CreatePanel("VsLeftBotLine", leftBanner.transform, fcNeonGreen,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 4f));
            GameObject lShim = CreatePanel("VsLeftShimmer", leftBanner.transform, new Color(0.55f, 0.88f, 1.0f, 0.24f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-500f, 0f), new Vector2(120f, 440f));
            _vsLeftShimmerRect = lShim.GetComponent<RectTransform>();
            _vsLeftShimmerRect.localRotation = Quaternion.Euler(0f, 0f, -20f);

            _vsLeftTagText = CreateText("VsLeftTag", leftBanner.transform,
                "1P MY TEAM  ·  HOME", 18, FontStyle.Bold, fcNeonGreen, TextAnchor.MiddleRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -64f), new Vector2(-48f, -24f), useSportsFont: true);
            _vsLeftTeamNameText = CreateText("VsLeftTeamName", leftBanner.transform,
                "현재 베스트 11", 52, FontStyle.Bold, Color.white, TextAnchor.MiddleRight,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(28f, -14f), new Vector2(-48f, 60f));
            _vsLeftSubText = CreateText("VsLeftSub", leftBanner.transform,
                "2025 WORLD XI  ·  4-3-3 ATTACK", 19, FontStyle.Bold, new Color(0.55f, 0.84f, 1.0f), TextAnchor.MiddleRight,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(28f, -58f), new Vector2(-48f, -22f), useSportsFont: true);
            _vsLeftStarsText = CreateText("VsLeftStars", leftBanner.transform,
                "음바페 · 뎀벨레 · 야말 · 콜 파머 · 반 다이크", 18, FontStyle.Normal, new Color(0.82f, 0.88f, 0.96f), TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(28f, 22f), new Vector2(-48f, 58f));

            // ── 우측 팀 배너 (CPU RIVAL — 다크 슬레이트 + 라임-옐로우 & 골드 상단 라인) ──
            GameObject rightBanner = CreatePanel("VsRightBanner", _vsIntroPanel.transform, fcCardDark,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(460f, 0f), new Vector2(740f, 290f), PanelShape.Sharp);
            _vsRightBannerRect = rightBanner.GetComponent<RectTransform>();
            rightBanner.AddComponent<UnityEngine.UI.RectMask2D>();
            CreatePanel("VsRightTopLine", rightBanner.transform, fcLimeYellow,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f));
            CreatePanel("VsRightBotLine", rightBanner.transform, new Color(0.95f, 0.72f, 0.18f, 0.90f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 4f));
            GameObject rShim = CreatePanel("VsRightShimmer", rightBanner.transform, new Color(0.84f, 0.98f, 0.36f, 0.24f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(500f, 0f), new Vector2(120f, 440f));
            _vsRightShimmerRect = rShim.GetComponent<RectTransform>();
            _vsRightShimmerRect.localRotation = Quaternion.Euler(0f, 0f, -20f);

            _vsRightTagText = CreateText("VsRightTag", rightBanner.transform,
                "CPU RIVAL  ·  AWAY", 18, FontStyle.Bold, fcLimeYellow, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(48f, -64f), new Vector2(-28f, -24f), useSportsFont: true);
            _vsRightTeamNameText = CreateText("VsRightTeamName", rightBanner.transform,
                "옛날 베스트 11", 52, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(48f, -14f), new Vector2(-28f, 60f));
            _vsRightSubText = CreateText("VsRightSub", rightBanner.transform,
                "BALLON D'OR LEGENDS  ·  4-3-3", 19, FontStyle.Bold, new Color(0.95f, 0.86f, 0.56f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(48f, -58f), new Vector2(-28f, -22f), useSportsFont: true);
            _vsRightStarsText = CreateText("VsRightStars", rightBanner.transform,
                "호날두 · 메시 · 호나우두 · 마라도나 · 펠레", 18, FontStyle.Normal, new Color(0.86f, 0.88f, 0.94f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(48f, 22f), new Vector2(-28f, 58f));

            // ── 중앙 충격파 링 2겹 ──
            GameObject ring1 = CreatePanel("VsShockRing1", _vsIntroPanel.transform,
                new Color(0.78f, 0.94f, 0.16f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(280f, 280f), PanelShape.Pill);
            _vsShockRing1Rect = ring1.GetComponent<RectTransform>();
            _vsShockRing1Img = ring1.GetComponent<UnityEngine.UI.Image>();

            GameObject ring2 = CreatePanel("VsShockRing2", _vsIntroPanel.transform,
                new Color(0.12f, 0.56f, 1.0f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(240f, 240f), PanelShape.Pill);
            _vsShockRing2Rect = ring2.GetComponent<RectTransform>();
            _vsShockRing2Img = ring2.GetComponent<UnityEngine.UI.Image>();

            // ── 중앙 FC 온라인 VS 엠블럼 ──
            GameObject vsCenter = CreateUiElement("VsCenterEmblem", _vsIntroPanel.transform);
            _vsCenterEmblemRect = vsCenter.GetComponent<RectTransform>();
            _vsCenterEmblemRect.anchorMin = new Vector2(0.5f, 0.5f);
            _vsCenterEmblemRect.anchorMax = new Vector2(0.5f, 0.5f);
            _vsCenterEmblemRect.sizeDelta = new Vector2(250f, 250f);

            GameObject outerDiamond = CreatePanel("VsOuterDiamond", vsCenter.transform,
                fcLimeYellow,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(204f, 204f), PanelShape.Sharp);
            _vsOuterDiamondRect = outerDiamond.GetComponent<RectTransform>();
            _vsOuterDiamondRect.localRotation = Quaternion.Euler(0f, 0f, 45f);

            CreatePanel("VsInnerCircleRim", vsCenter.transform,
                fcRoyalBlue,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(210f, 210f), PanelShape.Pill);
            CreatePanel("VsInnerCore", vsCenter.transform,
                new Color(0.06f, 0.08f, 0.12f, 0.98f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(190f, 190f), PanelShape.Pill);

            CreateText("VsBigLabel", vsCenter.transform,
                "VS", 92, FontStyle.BoldAndItalic, fcLimeYellow, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(-10f, -8f), new Vector2(10f, 8f),
                useSportsFont: true);

            GameObject flashObj = CreatePanel("VsImpactFlash", _vsIntroPanel.transform,
                new Color(0.88f, 0.98f, 0.72f, 0f),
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
            Color fcCardActiveBlue = new Color(0.11f, 0.17f, 0.25f, 0.98f);
            Color fcCardActiveGold = new Color(0.18f, 0.15f, 0.11f, 0.98f);
            Color fcCardInactive = new Color(0.08f, 0.10f, 0.14f, 0.92f);
            Color fcNeonGreen = new Color(0.10f, 0.84f, 0.37f, 1f);
            Color fcMutedBorder = new Color(1f, 1f, 1f, 0.12f);
            Color fcMutedTag = new Color(0.60f, 0.66f, 0.75f, 1f);

            if (_titleCardCurrentBg != null)
                _titleCardCurrentBg.color = !playerPlaysLegends ? fcCardActiveBlue : fcCardInactive;
            if (_titleCardLegendsBg != null)
                _titleCardLegendsBg.color = playerPlaysLegends ? fcCardActiveGold : fcCardInactive;
            if (_titleCardCurrentBorder != null)
                _titleCardCurrentBorder.color = !playerPlaysLegends ? fcNeonGreen : fcMutedBorder;
            if (_titleCardLegendsBorder != null)
                _titleCardLegendsBorder.color = playerPlaysLegends ? fcNeonGreen : fcMutedBorder;

            if (_titleCardCurrentBadge != null)
            {
                _titleCardCurrentBadge.text = !playerPlaysLegends ? "● 1P 선택됨  [F1]" : "CPU 상대  [F1]";
                _titleCardCurrentBadge.color = !playerPlaysLegends ? fcNeonGreen : fcMutedTag;
            }
            if (_titleCardLegendsBadge != null)
            {
                _titleCardLegendsBadge.text = playerPlaysLegends ? "● 1P 선택됨  [F2]" : "CPU 상대  [F2]";
                _titleCardLegendsBadge.color = playerPlaysLegends ? fcNeonGreen : fcMutedTag;
            }

            if (_titleMatchupPreviewText != null)
            {
                _titleMatchupPreviewText.text = playerPlaysLegends
                    ? "<color=#C8F228>옛날 베스트 11 (1P)</color>   VS   현재 베스트 11 (CPU)"
                    : "<color=#C8F228>현재 베스트 11 (1P)</color>   VS   옛날 베스트 11 (CPU)";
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
