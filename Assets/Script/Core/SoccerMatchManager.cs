using System.Collections;
using System.Collections.Generic;
using Soccer3D.CameraSystem;
using Soccer3D.Data;
using Soccer3D.Effects;
using Soccer3D.Gameplay;
using Soccer3D.UI;
using Soccer3D.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Soccer3D.Core
{
    public class SoccerMatchManager : MonoBehaviour
    {
        private enum MatchState
        {
            TitleScreen,
            VsIntro,
            PreMatchStats,
            KickoffReady,
            Playing,
            PausedPeekStats,
            FoulSequence,
            FreeKick,
            GoalCelebration,
            MatchEnded
        }

        [Header("경기 설정")]
        public float matchDurationSeconds = 180f;

        private MatchState _state = MatchState.TitleScreen;
        private MatchState _stateBeforePeek = MatchState.Playing;
        private int _playerScore;
        private int _aiScore;
        private float _remainingTime;

        // 방금 골을 먹힌(실점한) 팀에게 킥오프 공 소유권을 지급하기 위한 상태 추적
        private bool _lastConcededIsPlayer = true;

        // 1P 플레이 팀 선택: false = 현재 베스트 11 (2025 FIFPRO XI), true = 옛날 베스트 11 (발롱도르 드림팀)
        private bool _playerPlaysLegendsTeam;

        // FIFA식 킥오프 대기 상태 (가운데 서 있다가 동료에게 패스하면 경기 시작!)
        private bool _kickoffIsPlayerTeam = true;
        private SoccerPlayerController _kickoffTaker;
        private SoccerPlayerController _kickoffDefaultReceiver;
        private float _kickoffAiWaitTimer;

        private enum SetPieceType
        {
            DirectFreeKick,
            PenaltyKick,
            DistantPassKick,
            ThrowIn,
            CornerKick,
            GoalKick
        }

        // 반칙 & 세트피스 상태 (직접 프리킥 / 페널티킥 / 장거리 프리킥 / 스로인 / 코너킥 / 골킥 지원!)
        private Coroutine _foulSetupCoroutine;
        private SetPieceType _fkSetPieceType = SetPieceType.DirectFreeKick;
        private float _outOfPlayGraceTimer;
        private SoccerPlayerController _fkKicker;
        private readonly List<SoccerPlayerController> _fkWallDefenders = new List<SoccerPlayerController>();
        private Vector3 _fkBallPos;
        private Vector3 _fkThrowInAnchorPos;
        private SoccerPlayerController _fkCalledShortMate;
        private Vector3 _fkCalledShortSpot;
        private float _blueOffsideTrapTimer;
        private float _blueTeamPressTimer;
        private Vector3 _fkGoalCenter;
        private Vector3 _fkAimPoint;
        private bool _fkIsCharging;
        private float _fkCharge01;
        private bool _fkCurveMode;
        private float _fkAiWaitTimer;
        private bool _fkExecutingStrike;

        private GameObject _stadiumRoot;
        private GoalTrigger _leftGoal;   // -1 (블루/플레이어 팀 수비 골대)
        private GoalTrigger _rightGoal;  // +1 (레드/AI 팀 수비 골대)

        private SoccerBall _ball;
        private RefereeController _referee;
        private float _lastProtestCutsceneTime = -99f;

        // 반칙·핸들 순간 슬로우모션 리플레이용 30Hz 풀-스켈레탈 포즈 + 카메라 + 스킬 VFX 타임라인 링 버퍼 (최근 약 3.6초 기록)
        private sealed class ReplaySnapshot
        {
            public float recordTime;
            public Vector3 ballPos;
            public Quaternion ballRot;
            public Vector3[] outfieldPos;
            public Quaternion[] outfieldRot;
            public PlayerVisualRig.RigPoseSnapshot[] outfieldPoses;
            public Vector3 blueGkPos;
            public Quaternion blueGkRot;
            public Vector3 redGkPos;
            public Quaternion redGkRot;
            public Vector3 refPos;
            public Quaternion refRot;
            public bool hasCamPose;
            public Vector3 camPos;
            public Quaternion camRot;
            public float camFov;
        }

        private const int ReplayBufferCapacity = 112;
        private readonly ReplaySnapshot[] _replayRing = new ReplaySnapshot[ReplayBufferCapacity];
        private int _replayWriteIdx;
        private int _replayCount;
        private float _replaySampleAccum;
        private bool _isPlayingFoulReplay;
        private bool _recordPostFoulImpactFrames;

        // 11 vs 11 정규 풀 매치 로스터: 각 팀 필드플레이어 10명 + 골키퍼 1명 = 총 11명씩 (합산 22명)!
        public const int OutfieldCountPerTeam = 10;

        private FormationPreset _blueFormation;
        private FormationPreset _redFormation;
        private int _selectedBlueFormationIndex = -1;

        private SoccerPlayerController _humanPlayer;
        private SoccerPlayerController _nextSwitchCandidate;
        private SoccerPlayerController _recentSwitchedFromPlayer;
        private SoccerPlayerController _secondManPressTeammate;
        private float _recentSwitchTimer;
        private float _autoSwitchCooldown;
        private float _defenseQHoldTimer;
        private bool _defenseQTriggeredPress;
        private float _defenseCHoldTimer;
        private bool _defenseCHeldAsJockey;
        private readonly List<SoccerPlayerController> _blueDefenders = new List<SoccerPlayerController>(9);
        private GoalkeeperAI _playerKeeper;

        private SoccerPlayerController _aiPlayer;
        private SoccerPlayerController _activeRedCursorPlayer;
        private readonly List<SoccerPlayerController> _redDefenders = new List<SoccerPlayerController>(9);
        private GoalkeeperAI _aiKeeper;

        private readonly List<SoccerPlayerController> _blueOutfield = new List<SoccerPlayerController>(10);
        private readonly List<SoccerPlayerController> _redOutfield = new List<SoccerPlayerController>(10);
        private readonly List<SoccerPlayerController> _allOutfield = new List<SoccerPlayerController>(20);

        private DynamicSoccerCamera _dynamicCam;
        private SoccerUIManager _ui;

        // 썬더일레븐 골키퍼 필살기 '갓 핸드' 커맨드 (Space×3 -> Z×2 -> ↓) 상태
        private int _godHandComboStage;
        private float _godHandComboTimer;
        private bool _godHandSlowMoActive;
        private float _godHandSlowMoTimer;

        private static TacticalRole MapSlotToTacticalRole(FormationSlot slot)
        {
            if (slot.line == PositionLine.Forward)
                return TacticalRole.Striker;
            if (slot.normLaneZ > 0.22f)
                return TacticalRole.LeftDefender;
            if (slot.normLaneZ < -0.22f)
                return TacticalRole.RightDefender;
            return TacticalRole.CenterDefender;
        }

        private void Start()
        {
            InitializeWorldIfNeeded();
            BeginNewMatchWithRandomPlayers();
        }

        public void InitializeWorldIfNeeded()
        {
            if (_stadiumRoot != null) return;

            // VSync 버퍼 지연(입력 렉) 제거 + 120FPS 상한으로 즉각적이고 부드러운 반응성 확보!
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;

            // 1. 이펙트 매니저 준비
            if (ImpactVfxManager.Instance == null)
                new GameObject("ImpactVfxManager").AddComponent<ImpactVfxManager>();
            if (GoalCelebrationManager.Instance == null)
                new GameObject("GoalCelebrationManager").AddComponent<GoalCelebrationManager>();

            // 2. FIFA 정규 규격(105m x 68m) 3D 경기장 & 양쪽 골대 생성
            _stadiumRoot = PitchBuilder.BuildStadium(out _leftGoal, out _rightGoal);
            _leftGoal.OnGoalScored += HandleGoalTriggered;
            _rightGoal.OnGoalScored += HandleGoalTriggered;

            // 3. 축구공 생성
            GameObject ballObj = new GameObject("SoccerBall");
            ballObj.AddComponent<SphereCollider>();
            ballObj.AddComponent<Rigidbody>();
            _ball = ballObj.AddComponent<SoccerBall>();
            _ball.BuildVisuals();
            _ball.OnOwnerChanged += HandleBallOwnerChanged;

            // 4. 양쪽 강화형 AI 골키퍼 생성 (팀당 1명씩)
            GameObject myGkObj = new GameObject("Blue_Goalkeeper_AI");
            _playerKeeper = myGkObj.AddComponent<GoalkeeperAI>();
            _playerKeeper.Initialize(-1, _ball, new Color(0.2f, 0.7f, 1f));

            GameObject aiGkObj = new GameObject("Red_Goalkeeper_AI");
            _aiKeeper = aiGkObj.AddComponent<GoalkeeperAI>();
            _aiKeeper.Initialize(+1, _ball, new Color(1f, 0.3f, 0.3f));

            // 5. 블루 팀 필드 선수 10명 생성 (+ 골키퍼 1명 = 총 11명!)
            _blueOutfield.Clear();
            _blueDefenders.Clear();

            GameObject humanObj = new GameObject("Blue_Player_1");
            _humanPlayer = humanObj.AddComponent<SoccerPlayerController>();
            _humanPlayer.targetGoalkeeper = _aiKeeper;
            _blueOutfield.Add(_humanPlayer);

            for (int i = 0; i < OutfieldCountPerTeam - 1; i++)
            {
                GameObject mateObj = new GameObject($"Blue_Player_{i + 2}");
                SoccerPlayerController mate = mateObj.AddComponent<SoccerPlayerController>();
                mate.targetGoalkeeper = _aiKeeper;
                _blueDefenders.Add(mate);
                _blueOutfield.Add(mate);
            }

            // 6. 레드 팀 필드 선수 10명 생성 (+ 골키퍼 1명 = 총 11명!)
            _redOutfield.Clear();
            _redDefenders.Clear();

            GameObject aiObj = new GameObject("Red_Player_1");
            _aiPlayer = aiObj.AddComponent<SoccerPlayerController>();
            _aiPlayer.targetGoalkeeper = _playerKeeper;
            _redOutfield.Add(_aiPlayer);

            for (int i = 0; i < OutfieldCountPerTeam - 1; i++)
            {
                GameObject defObj = new GameObject($"Red_Player_{i + 2}");
                SoccerPlayerController def = defObj.AddComponent<SoccerPlayerController>();
                def.targetGoalkeeper = _playerKeeper;
                _redDefenders.Add(def);
                _redOutfield.Add(def);
            }

            // 7. 전체 20명 필드 플레이어 팀/상대 참조 리스트 상호 연결 (+ 골키퍼 2명 = 11 vs 11 총 22명!)
            _allOutfield.Clear();
            _allOutfield.AddRange(_blueOutfield);
            _allOutfield.AddRange(_redOutfield);

            WireTeamRelationships(_blueOutfield, _redOutfield);
            WireTeamRelationships(_redOutfield, _blueOutfield);

            // 8. 1인칭 메인 카메라 연결
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
            }
            _dynamicCam = mainCam.GetComponent<DynamicSoccerCamera>();
            if (_dynamicCam == null)
                _dynamicCam = mainCam.gameObject.AddComponent<DynamicSoccerCamera>();

            _dynamicCam.playerTarget = _humanPlayer.transform;
            _dynamicCam.aiTarget = _aiPlayer.transform;
            _dynamicCam.ballTarget = _ball.transform;
            _dynamicCam.humanController = _humanPlayer;

            // 9. UI 매니저 생성 및 이벤트 콜백 연결
            GameObject uiObj = new GameObject("SoccerUIManager");
            _ui = uiObj.AddComponent<SoccerUIManager>();
            _ui.Initialize(
                onCloseStatsAndStart: OnStatWindowExited,
                onRerollPlayers: RerollRandomPlayersPreview,
                onNextMatch: BeginNewMatchWithRandomPlayers
            );

            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                SoccerPlayerController bp = _blueOutfield[i];
                bp.OnShotFeedback += (msg, weak) => _ui.ShowShotToast(msg, weak);
                bp.OnHumanPassExecuted += receiver =>
                {
                    if (receiver != null && _blueOutfield.Contains(receiver))
                        SwitchControlledBluePlayer(receiver, showToast: false);
                };
            }

            for (int i = 0; i < _allOutfield.Count; i++)
            {
                _allOutfield[i].OnFoulCommitted += HandleFoulCommitted;
            }

            _playerKeeper.TeamOutfield = _blueOutfield;
            _playerKeeper.OpponentOutfield = _redOutfield;
            _aiKeeper.TeamOutfield = _redOutfield;
            _aiKeeper.OpponentOutfield = _blueOutfield;

            // 3D 축구 주심(Referee) 생성: 공·선수 회피 + 거친 태클 시 옐로/레드카드 제시 (콜라이더 0개, 경기 간섭 0%)
            GameObject refObj = new GameObject("MatchReferee_3D");
            _referee = refObj.AddComponent<RefereeController>();
            _referee.Initialize(_ball, _allOutfield, _playerKeeper, _aiKeeper);

            _playerKeeper.OnSpecialSaveFeedback += msg => _ui.ShowShotToast(msg, false);
            _aiKeeper.OnSpecialSaveFeedback += msg => _ui.ShowShotToast(msg, false);
            _playerKeeper.OnPlayerKeeperControlChanged += HandlePlayerKeeperControlChanged;
            _playerKeeper.OnBallDistributedToTeammate += receiver =>
            {
                if (_state == MatchState.Playing && receiver != null && _blueOutfield.Contains(receiver))
                {
                    string rName = receiver.Profile != null ? receiver.Profile.playerName : "동료 선수";
                    _ui.ShowShotToast($"🧤 골키퍼 패스 배급! {rName} 선수에게 연결!", false);
                }
            };

            _aiKeeper.OnSaveMade += (_, diving) =>
            {
                if (_state == MatchState.Playing)
                    _ui.ShowShotToast(diving ? "🧤 슈퍼 다이빙 세이브!! 골키퍼가 구석 코스를 끝까지 막아냈습니다!" : "🧤 상대 골키퍼 정면 선방! 구석을 노리거나 감아차기/오버헤드킥을 시도해보세요!", false);
            };
            _playerKeeper.OnSaveMade += (_, diving) =>
            {
                if (_state == MatchState.Playing && diving)
                    _ui.ShowShotToast("🧤 우리 팀 골키퍼 환상적인 슈퍼 세이브!!", false);
            };
        }

        private static void WireTeamRelationships(List<SoccerPlayerController> sameTeam, List<SoccerPlayerController> enemyTeam)
        {
            for (int i = 0; i < sameTeam.Count; i++)
            {
                SoccerPlayerController p = sameTeam[i];
                p.teammates.Clear();
                for (int j = 0; j < sameTeam.Count; j++)
                {
                    if (sameTeam[j] != p)
                        p.teammates.Add(sameTeam[j]);
                }

                p.opponents.Clear();
                p.opponents.AddRange(enemyTeam);
                if (enemyTeam.Count > 0)
                    p.opponent = enemyTeam[0];
            }
        }

        private void SetAllOutfieldControls(bool enabled)
        {
            for (int i = 0; i < _allOutfield.Count; i++)
            {
                if (_allOutfield[i] != null)
                    _allOutfield[i].SetControlsEnabled(enabled);
            }
        }

        private void ResetAllOutfieldForKickoff()
        {
            for (int i = 0; i < _allOutfield.Count; i++)
            {
                if (_allOutfield[i] != null)
                    _allOutfield[i].ResetStateForKickoff();
            }
        }

        /// <summary>
        /// 매 판 시작할 때마다 11 vs 11 양 팀 포메이션·선발 라인업·포지션 특화 스탯 완전 랜덤 생성!
        /// </summary>
        public void BeginNewMatchWithRandomPlayers()
        {
            StopAllCoroutines();
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.StopBallAura();
            if (_dynamicCam != null)
            {
                _dynamicCam.SetFreeKickCamera(false);
                _dynamicCam.EndRefereeProtestCutscene();
                _dynamicCam.EndFoulReplayCamera();
                _dynamicCam.EndVarMonitorCamera();
            }

            _playerScore = 0;
            _aiScore = 0;
            _remainingTime = matchDurationSeconds;
            _lastConcededIsPlayer = true;
            _lastProtestCutsceneTime = -99f;
            ClearReplayBuffer();
            _fkExecutingStrike = false;
            _fkIsCharging = false;
            ResetGodHandCombo();
            if (_playerKeeper != null) _playerKeeper.ResetMatchGodHandUses();
            if (_aiKeeper != null) _aiKeeper.ResetMatchGodHandUses();
            for (int i = 0; i < _allOutfield.Count; i++)
            {
                if (_allOutfield[i] != null)
                    _allOutfield[i].ResetMatchCards();
            }
            if (_referee != null)
            {
                _referee.ResetForKickoff();
                _referee.SetMatchPlaying(false);
            }
            _state = MatchState.TitleScreen;
            SetCursorLocked(false);

            RollAndApplyRandomProfiles();

            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);
            _ui.HideGoalCelebrationBanner();
            _ui.HideRefereeCardPopup();
            _ui.HideProtestCutsceneOverlay(restoreHud: false);
            _ui.HideSlowMoReplayOverlay(restoreHud: false);
            _ui.HideVarReviewOverlay(restoreHud: false);
            _ui.UpdateScoreAndTimer(_playerScore, _aiScore, _remainingTime);
            // 시작하자마자 선수 명단을 띄우지 않고 화려한 타이틀 시작 화면 -> [게임 시작] -> [어디 vs 어디] 연출 -> 선수 명단 순으로 진행!
            _ui.ShowTitleScreen(_playerPlaysLegendsTeam, OnTitleStartClicked, OnTitleTeamSelected);
        }

        private void OnTitleTeamSelected(bool playLegends)
        {
            if (_state != MatchState.TitleScreen)
                return;
            if (_playerPlaysLegendsTeam != playLegends)
            {
                _playerPlaysLegendsTeam = playLegends;
                RollAndApplyRandomProfiles();
            }
            _ui.ShowTitleScreen(_playerPlaysLegendsTeam, OnTitleStartClicked, OnTitleTeamSelected);
        }

        private void OnTitleStartClicked()
        {
            if (_state != MatchState.TitleScreen)
                return;

            _state = MatchState.VsIntro;
            SetCursorLocked(false);
            if (_dynamicCam != null)
            {
                _dynamicCam.SetPreMatchPreview(true);
                _dynamicCam.SetPreMatchSpotlightTarget(null);
            }
            _ui.PlayVsIntroSequence(_playerPlaysLegendsTeam, OnVsIntroFinished);
        }

        private void OnVsIntroFinished()
        {
            if (_state != MatchState.VsIntro)
                return;

            _state = MatchState.PreMatchStats;
            SetCursorLocked(false);
            _ui.ShowPreMatchStats(isMidGamePeek: false);
        }

        private void RerollRandomPlayersPreview()
        {
            _playerPlaysLegendsTeam = !_playerPlaysLegendsTeam;
            if (_state != MatchState.PreMatchStats)
            {
                BeginNewMatchWithRandomPlayers();
                return;
            }
            RollAndApplyRandomProfiles();
        }

        private void SelectPlayableTeam(bool playLegends)
        {
            if (_playerPlaysLegendsTeam == playLegends && _state == MatchState.PreMatchStats)
                return;

            _playerPlaysLegendsTeam = playLegends;
            if (_state != MatchState.PreMatchStats)
            {
                BeginNewMatchWithRandomPlayers();
                return;
            }
            RollAndApplyRandomProfiles();
        }

        private void RollAndApplyRandomProfiles()
        {
            // 새 매치 시작 시 기본 1P 조작 선수를 1번 최전방 공격수로 초기화
            _humanPlayer = _blueOutfield[0];
            _aiPlayer = _redOutfield[0];
            if (_dynamicCam != null)
            {
                _dynamicCam.playerTarget = _humanPlayer.transform;
                _dynamicCam.humanController = _humanPlayer;
            }

            // 매 경기 다양한 포메이션 사용 (7종: 4-3-3, 4-4-2, 4-2-3-1, 3-5-2, 3-4-3, 4-1-2-1-2, 5-3-2)
            // 유저가 타이틀/라인업/경기 중 [G] 키나 버튼으로 언제든 원하는 포메이션으로 변경 가능!
            if (_selectedBlueFormationIndex < 0)
                _selectedBlueFormationIndex = Random.Range(0, PlayerProfileGenerator.FormationCount);
            _blueFormation = PlayerProfileGenerator.GetFormationByIndex(_selectedBlueFormationIndex);
            _redFormation = PlayerProfileGenerator.PickRandomFormation(excludeName: _blueFormation.formationName);

            // 양 팀 골키퍼 (선택 팀에 따라 돈나룸마 #99 ↔ 레프 야신 #1 배정!)
            if (_playerKeeper != null)
            {
                _playerKeeper.ApplyProfile(_playerPlaysLegendsTeam
                    ? PlayerProfileGenerator.GetLegendsBestXIGoalkeeper()
                    : PlayerProfileGenerator.GetCurrentBestXIGoalkeeper());
            }
            if (_aiKeeper != null)
            {
                _aiKeeper.ApplyProfile(_playerPlaysLegendsTeam
                    ? PlayerProfileGenerator.GetCurrentBestXIGoalkeeper()
                    : PlayerProfileGenerator.GetLegendsBestXIGoalkeeper());
            }

            PlayerProfile[] blueRoster = _playerPlaysLegendsTeam
                ? PlayerProfileGenerator.GetLegendsBestXIOutfield()
                : PlayerProfileGenerator.GetCurrentBestXIOutfield();
            PlayerProfile[] redRoster = _playerPlaysLegendsTeam
                ? PlayerProfileGenerator.GetCurrentBestXIOutfield()
                : PlayerProfileGenerator.GetLegendsBestXIOutfield();

            // 포지션·수비력·공격력 기반 최적 슬롯 매칭: 공격수(펠레·파머·메시·호날두·야말 등)가 절대로 수비수(LB/CB/RB)에 배정되지 않도록 보장!
            PlayerProfile[] matchedBlue = AssignRosterToFormationSlots(blueRoster, _blueFormation);
            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                FormationSlot slot = _blueFormation.outfieldSlots[i % _blueFormation.outfieldSlots.Length];
                PlayerProfile prof = matchedBlue[i % matchedBlue.Length];
                prof.positionCode = slot.positionCode;
                prof.positionLine = slot.line;
                TacticalRole role = MapSlotToTacticalRole(slot);
                _blueOutfield[i].SetupPlayer(prof, aiControlled: i != 0, attackSign: +1, matchBall: _ball, role: role, formationSlot: slot, squadIndex: i);
                if (_blueOutfield[i].visualRig != null)
                    _blueOutfield[i].visualRig.SetControlledPlayerHighlight(i == 0);
            }

            PlayerProfile[] matchedRed = AssignRosterToFormationSlots(redRoster, _redFormation);
            for (int i = 0; i < _redOutfield.Count; i++)
            {
                FormationSlot slot = _redFormation.outfieldSlots[i % _redFormation.outfieldSlots.Length];
                PlayerProfile prof = matchedRed[i % matchedRed.Length];
                prof.positionCode = slot.positionCode;
                prof.positionLine = slot.line;
                TacticalRole role = MapSlotToTacticalRole(slot);
                _redOutfield[i].SetupPlayer(prof, aiControlled: true, attackSign: -1, matchBall: _ball, role: role, formationSlot: slot, squadIndex: i);
                if (_redOutfield[i].visualRig != null)
                    _redOutfield[i].visualRig.SetControlledPlayerHighlight(false);
            }

            // 프리매치 11 vs 11 선발 라인업 소개: 실제 포메이션 위치에 22명 전원을 배치하여 GK부터 1명씩 3D 클로즈업 소개!
            SetupKickoffPositions(playerGetsBallFirst: DetermineKickoffPlayerGetsBall());
            SetAllOutfieldControls(false);
            _ball.ResetAtPosition(new Vector3(0f, SoccerBall.BallRadius, 0f));

            if (_dynamicCam != null)
                _dynamicCam.SetPreMatchPreview(true);

            if (_ui != null)
            {
                _ui.SetFormationCycleCallback(CycleBlueFormation);
                _ui.UpdateFormationDisplay(_blueFormation);
                _ui.PopulateMatchLineupsAndProfiles(_blueFormation, _redFormation, _playerKeeper, _blueOutfield, _aiKeeper, _redOutfield, _playerPlaysLegendsTeam);
                _ui.PopulatePlayerProfiles(_humanPlayer.Profile, _aiPlayer.Profile, _playerPlaysLegendsTeam);
            }
        }

        /// <summary>
        /// 선수의 실제 공격력·패스·수비력·주발을 기준으로 포메이션 슬롯 적합도를 계산한다.
        /// 공격수 및 공격형 플레이메이커(수비력 낮음)는 절대 수비수(LB/CB/RB/LWB/RWB) 슬롯에 배정되지 않도록 강하게 차단!
        /// </summary>
        private static float ScorePlayerForFormationSlot(PlayerProfile p, FormationSlot slot)
        {
            if (p == null) return -1000f;

            bool isPureAttacker = p.defense < 66 && p.finishing >= 84;
            bool isTrueDefender = p.defense >= 86 && p.finishing < 78;
            bool isDefensiveMid = p.defense >= 76 && !isTrueDefender;

            float score = 0f;
            if (slot.line == PositionLine.Defender)
            {
                if (isTrueDefender) score += 260f;
                else if (isDefensiveMid) score += 95f;
                else if (isPureAttacker) score -= 500f; // 공격수(메시·호날두·음바페·야말·펠레·마라도나·파머 등)는 수비 배치 완전 금지!
                score += p.defense * 2.2f + p.physical * 0.65f - p.finishing * 0.45f;

                // 좌/우 풀백·윙백은 주발과 측면 방향 일치 보너스
                if (slot.normLaneZ < -0.45f && p.preferredFoot == PreferredFoot.Left) score += 24f;
                if (slot.normLaneZ > 0.45f && p.preferredFoot == PreferredFoot.Right) score += 24f;
                if (Mathf.Abs(slot.normLaneZ) <= 0.35f) score += p.heightCm * 0.25f + p.physical * 0.35f; // 중앙 CB는 키·피지컬 우선
            }
            else if (slot.line == PositionLine.Forward)
            {
                if (isPureAttacker) score += 190f;
                else if (isTrueDefender) score -= 350f;
                score += p.finishing * 1.85f + p.pace * 0.75f + p.agility * 0.55f - p.defense * 0.75f;

                if (slot.positionCode == "ST" || slot.positionCode == "LS" || slot.positionCode == "RS")
                    score += p.finishing * 0.65f + p.shotPower * 0.40f;
                else if (slot.positionCode == "LW" || slot.positionCode == "RW" || slot.positionCode == "LAM" || slot.positionCode == "RAM")
                    score += p.pace * 0.50f + p.agility * 0.45f;
            }
            else // PositionLine.Midfielder
            {
                if (isTrueDefender) score -= 140f;
                string code = slot.positionCode ?? "";
                bool isDefensiveMidSlot = code == "CDM" || code == "LDM" || code == "RDM";
                bool isAttackingMidSlot = code == "CAM" || code == "LM" || code == "RM";

                if (isDefensiveMidSlot)
                {
                    if (isPureAttacker) score -= 240f;
                    score += p.defense * 1.65f + p.passing * 1.25f + p.physical * 0.55f;
                }
                else if (isAttackingMidSlot)
                {
                    score += p.passing * 1.20f + p.finishing * 0.90f + p.agility * 0.75f + p.curve * 0.45f;
                }
                else
                {
                    score += p.passing * 1.45f + p.defense * 0.75f + p.agility * 0.45f;
                }
            }

            return score;
        }

        private static PlayerProfile[] AssignRosterToFormationSlots(PlayerProfile[] roster, FormationPreset formation)
        {
            int n = formation.outfieldSlots.Length;
            PlayerProfile[] assigned = new PlayerProfile[n];
            bool[] usedPlayer = new bool[roster.Length];
            bool[] filledSlot = new bool[n];

            // 1단계: 수비수(Defender) 슬롯을 수비력 최상 선수들부터 최우선 배정 (공격수가 수비로 밀려나는 현상 원천 차단!)
            // 2단계: 공격수(Forward) 슬롯을 최상위 공격수들로 배정
            // 3단계: 미드필더(Midfielder) 슬롯에 나머지 선수들을 최적 적합도 순으로 배정
            PositionLine[] passOrder = { PositionLine.Defender, PositionLine.Forward, PositionLine.Midfielder };
            for (int phase = 0; phase < passOrder.Length; phase++)
            {
                PositionLine targetLine = passOrder[phase];
                for (int s = 0; s < n; s++)
                {
                    if (filledSlot[s] || formation.outfieldSlots[s].line != targetLine) continue;
                    int bestP = -1;
                    float bestScore = float.NegativeInfinity;
                    for (int p = 0; p < roster.Length; p++)
                    {
                        if (usedPlayer[p]) continue;
                        float sc = ScorePlayerForFormationSlot(roster[p], formation.outfieldSlots[s]);
                        if (sc > bestScore)
                        {
                            bestScore = sc;
                            bestP = p;
                        }
                    }
                    if (bestP >= 0)
                    {
                        usedPlayer[bestP] = true;
                        filledSlot[s] = true;
                        assigned[s] = roster[bestP];
                    }
                }
            }

            // 안전 폴백
            for (int s = 0; s < n; s++)
            {
                if (assigned[s] != null) continue;
                for (int p = 0; p < roster.Length; p++)
                {
                    if (!usedPlayer[p])
                    {
                        usedPlayer[p] = true;
                        assigned[s] = roster[p];
                        break;
                    }
                }
            }
            return assigned;
        }

        private void CycleBlueFormation(int delta)
        {
            int count = PlayerProfileGenerator.FormationCount;
            if (count <= 0) return;
            if (_selectedBlueFormationIndex < 0) _selectedBlueFormationIndex = 0;
            _selectedBlueFormationIndex = ((_selectedBlueFormationIndex + delta) % count + count) % count;
            _blueFormation = PlayerProfileGenerator.GetFormationByIndex(_selectedBlueFormationIndex);

            // 포메이션 변경 시에도 각 선수의 실제 포지션·수비력·공격력에 맞춰 최적 슬롯으로 재배치!
            int slotCount = _blueFormation.outfieldSlots.Length;
            int playerCount = _blueOutfield.Count;
            bool[] usedPlayer = new bool[playerCount];
            bool[] filledSlot = new bool[slotCount];
            int[] playerToSlot = new int[playerCount];
            for (int i = 0; i < playerCount; i++) playerToSlot[i] = i % slotCount;

            PositionLine[] passOrder = { PositionLine.Defender, PositionLine.Forward, PositionLine.Midfielder };
            for (int phase = 0; phase < passOrder.Length; phase++)
            {
                PositionLine targetLine = passOrder[phase];
                for (int s = 0; s < slotCount; s++)
                {
                    if (filledSlot[s] || _blueFormation.outfieldSlots[s].line != targetLine) continue;
                    int bestP = -1;
                    float bestScore = float.NegativeInfinity;
                    for (int p = 0; p < playerCount; p++)
                    {
                        if (usedPlayer[p] || _blueOutfield[p] == null) continue;
                        float sc = ScorePlayerForFormationSlot(_blueOutfield[p].Profile, _blueFormation.outfieldSlots[s]);
                        if (sc > bestScore)
                        {
                            bestScore = sc;
                            bestP = p;
                        }
                    }
                    if (bestP >= 0)
                    {
                        usedPlayer[bestP] = true;
                        filledSlot[s] = true;
                        playerToSlot[bestP] = s;
                    }
                }
            }

            for (int i = 0; i < playerCount; i++)
            {
                if (_blueOutfield[i] == null) continue;
                FormationSlot slot = _blueFormation.outfieldSlots[playerToSlot[i]];
                TacticalRole role = MapSlotToTacticalRole(slot);
                _blueOutfield[i].ApplyFormationSlot(slot, role);
            }

            if (_state == MatchState.TitleScreen || _state == MatchState.PreMatchStats || _state == MatchState.KickoffReady)
            {
                SetupKickoffPositions(playerGetsBallFirst: DetermineKickoffPlayerGetsBall());
            }

            if (_ui != null)
            {
                _ui.UpdateFormationDisplay(_blueFormation);
                _ui.PopulateMatchLineupsAndProfiles(_blueFormation, _redFormation, _playerKeeper, _blueOutfield, _aiKeeper, _redOutfield, _playerPlaysLegendsTeam);
                if (_state == MatchState.Playing || _state == MatchState.KickoffReady || _state == MatchState.FreeKick)
                {
                    SoccerPlayerController.RaiseFifaQuickCallout($"[G] 포메이션 변경 ▶ {_blueFormation.formationTitleKor}", new Color(0.24f, 0.92f, 0.64f));
                }
            }
        }

        /// <summary>
        /// 킥오프 볼 소유권 판정:
        /// 전체 점수(진 사람) 기준이 아니라, 실제 축구 룰처럼 **방금 골을 먹힌 팀(_lastConcededIsPlayer)**에게 100% 공을 지급!
        /// </summary>
        private bool DetermineKickoffPlayerGetsBall()
        {
            return _lastConcededIsPlayer;
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnStatWindowExited()
        {
            if (_dynamicCam != null)
                _dynamicCam.SetPreMatchPreview(false);

            if (_state == MatchState.PreMatchStats)
            {
                bool playerGetsBall = DetermineKickoffPlayerGetsBall();
                SetCursorLocked(_dynamicCam == null || !_dynamicCam.UseThirdPersonBroadcast);
                string myTeamLabel = _playerPlaysLegendsTeam ? "옛날 베스트 11" : "현재 베스트 11";
                string oppTeamLabel = _playerPlaysLegendsTeam ? "현재 베스트 11" : "옛날 베스트 11";
                string kickoffMsg = playerGetsBall
                    ? $"⚽ [킥오프 대기 — {myTeamLabel} vs {oppTeamLabel}] [S] 패스 키로 동료에게 패스하면 경기가 시작됩니다!"
                    : $"⚽ [상대 킥오프 — {myTeamLabel} vs {oppTeamLabel}] 상대가 패스하면 경기가 시작됩니다!";
                EnterKickoffReadyState(playerGetsBall, kickoffMsg);
            }
            else if (_state == MatchState.PausedPeekStats)
            {
                _state = _stateBeforePeek;
                Time.timeScale = 1f;
                SetCursorLocked(_dynamicCam == null || !_dynamicCam.UseThirdPersonBroadcast);
                SetAllOutfieldControls(_state == MatchState.Playing);
            }
        }

        /// <summary>
        /// 블루팀 필드 플레이어 10명(1~0번 키 및 C 스마트 전환) 간의 자유로운 실시간 1인칭 선수 전환!
        /// </summary>
        private void HandlePlayerKeeperControlChanged(GoalkeeperAI keeper, bool controlling)
        {
            if (keeper != _playerKeeper) return;

            if (controlling)
            {
                // 우리 팀 골키퍼가 공을 잡아 직접 조작 진입: 기존 필드 1P는 AI 동료로 전환해 패스 받으러 전개!
                if (_humanPlayer != null)
                {
                    _humanPlayer.OnSwitchedToAI();
                    if (_humanPlayer.visualRig != null)
                        _humanPlayer.visualRig.SetControlledPlayerHighlight(false);
                }

                if (_dynamicCam != null)
                {
                    _dynamicCam.NotifyPlayerSwitched(0.22f);
                    _dynamicCam.playerTarget = _playerKeeper.transform;
                    _dynamicCam.humanController = null;
                }
            }
            else
            {
                // 골키퍼 조작 종료 -> 기존 1P 필드 선수 조작 복귀 (공이 동료에게 가면 자동 전환됨!)
                if (_humanPlayer != null)
                {
                    _humanPlayer.OnSwitchedToHuman(smartAlignView: false);
                    if (_humanPlayer.visualRig != null)
                        _humanPlayer.visualRig.SetControlledPlayerHighlight(true);

                    if (_dynamicCam != null)
                    {
                        _dynamicCam.NotifyPlayerSwitched(0.20f);
                        _dynamicCam.playerTarget = _humanPlayer.transform;
                        _dynamicCam.humanController = _humanPlayer;
                    }
                }
            }

            if (_ui != null)
                _ui.UpdateFifaCursorNameplates(_humanPlayer, _activeRedCursorPlayer, _ball, controlling ? _playerKeeper : null);
        }

        private void HandleBallOwnerChanged(SoccerPlayerController newOwner)
        {
            if (_state != MatchState.Playing)
                return;
            if (newOwner != null && _blueOutfield.Contains(newOwner))
            {
                SwitchControlledBluePlayer(newOwner, showToast: false, force: true);
            }
        }

        /// <summary>
        /// 우리 팀 선수(필드 또는 골키퍼) 중 공을 잡은 선수가 있으면 무조건 그 선수로 조작을 고정/전환한다.
        /// </summary>
        private bool EnforceAutoSwitchToBlueBallOwner()
        {
            if (_ball == null)
                return false;

            SoccerPlayerController owner = _ball.CurrentOwner;
            if (owner != null && _blueOutfield.Contains(owner))
            {
                bool keeperWasActive = _playerKeeper != null && _playerKeeper.IsPlayerControllingKeeper;
                if (owner != _humanPlayer || keeperWasActive)
                {
                    SwitchControlledBluePlayer(owner, showToast: false, force: true);
                }
                return true;
            }

            if (_playerKeeper != null && _playerKeeper.IsPlayerControllingKeeper)
                return true;

            return false;
        }

        public void SwitchControlledBluePlayer(SoccerPlayerController nextPlayer, bool showToast = false, bool force = false)
        {
            if (nextPlayer == null || nextPlayer.IsSentOff || !nextPlayer.gameObject.activeInHierarchy || !_blueOutfield.Contains(nextPlayer))
                return;
            if (_playerKeeper != null && _playerKeeper.IsPlayerControllingKeeper)
            {
                _playerKeeper.ForceReleasePlayerControl();
            }
            if (nextPlayer == _humanPlayer)
                return;
            if (!force && _humanPlayer != null && _humanPlayer.IsPerformingAcrobatic)
                return;

            SoccerPlayerController prevPlayer = _humanPlayer;
            if (prevPlayer != null)
            {
                _recentSwitchedFromPlayer = prevPlayer;
                _recentSwitchTimer = 0.55f;
                prevPlayer.OnSwitchedToAI();
                if (prevPlayer.visualRig != null)
                    prevPlayer.visualRig.SetControlledPlayerHighlight(false);
            }

            _humanPlayer = nextPlayer;
            _humanPlayer.OnSwitchedToHuman(smartAlignView: true);
            if (_humanPlayer.visualRig != null)
            {
                _humanPlayer.visualRig.SetNextSwitchIndicator(false);
                _humanPlayer.visualRig.SetControlledPlayerHighlight(true);
            }

            if (_dynamicCam != null)
            {
                _dynamicCam.NotifyPlayerSwitched(0.16f);
                _dynamicCam.playerTarget = _humanPlayer.transform;
                _dynamicCam.humanController = _humanPlayer;
            }

            if (_ui != null)
            {
                _ui.UpdateFifaCursorNameplates(_humanPlayer, _activeRedCursorPlayer, _ball);
                _ui.UpdateControlledPlayerHudInfo(_humanPlayer);
            }

            UpdateFifaNextSwitchIndicator();
        }

        private Vector2 GetPredictedBallXZ(float lookAheadSec)
        {
            if (_ball == null) return Vector2.zero;
            Vector3 bp = _ball.transform.position;
            Vector3 bv = (_ball.CurrentOwner == null && _ball.Rb != null) ? _ball.Rb.linearVelocity : Vector3.zero;
            float px = Mathf.Clamp(bp.x + bv.x * lookAheadSec, -ShotCalculator.PitchHalfLength + 1f, ShotCalculator.PitchHalfLength - 1f);
            float pz = Mathf.Clamp(bp.z + bv.z * lookAheadSec, -ShotCalculator.PitchHalfWidth + 1f, ShotCalculator.PitchHalfWidth - 1f);
            return new Vector2(px, pz);
        }

        /// <summary>
        /// 피파 / FC 온라인 정석 L1/S '다음 전환 대상' 계산:
        /// 볼 궤적 예측(0.35초) + 우리 골문(-X) 쪽 골사이드 수비수 우선 + 볼 진행 경로 보너스 + 핑퐁 방지!
        /// </summary>
        private SoccerPlayerController ComputeFifaNextSwitchCandidate(bool allowRecentPingPong = false)
        {
            if (_ball == null || _humanPlayer == null || _blueOutfield.Count <= 1)
                return null;

            Vector2 ballNowXZ = new Vector2(_ball.transform.position.x, _ball.transform.position.z);
            Vector2 predBallXZ = GetPredictedBallXZ(0.35f);
            Vector2 ballVelXZ = (_ball.CurrentOwner == null && _ball.Rb != null)
                ? new Vector2(_ball.Rb.linearVelocity.x, _ball.Rb.linearVelocity.z)
                : Vector2.zero;
            float ballSpeed = ballVelXZ.magnitude;
            Vector2 ballDir = ballSpeed > 2.2f ? (ballVelXZ / ballSpeed) : Vector2.zero;

            SoccerPlayerController best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                SoccerPlayerController bp = _blueOutfield[i];
                if (bp == null || bp == _humanPlayer) continue;

                Vector2 bpXZ = new Vector2(bp.transform.position.x, bp.transform.position.z);
                float distPred = Vector2.Distance(bpXZ, predBallXZ);
                float distNow = Vector2.Distance(bpXZ, ballNowXZ);
                float score = distPred * 0.72f + distNow * 0.28f;

                // 1) FIFA 핵심: 우리 골문(-X)과 공 사이(골사이드)에 선 수비수에게 강력한 우선권!
                float relX = bpXZ.x - predBallXZ.x;
                if (relX <= 1.4f)
                    score -= 3.6f; // 공보다 골문 쪽에 있음 -> 즉시 압박·차단 가능!
                else if (relX > 2.8f)
                    score += 3.2f; // 공보다 앞(뒤쫓아가는 위치) -> 페널티

                // 2) 공이 굴러가거나 날아가는 방향 선상에 있는 동료 보너스
                if (ballSpeed > 2.2f)
                {
                    Vector2 fromBall = bpXZ - ballNowXZ;
                    float d = fromBall.magnitude;
                    if (d > 0.25f)
                    {
                        float dot = Vector2.Dot(fromBall / d, ballDir);
                        if (dot > 0.35f)
                            score -= dot * 2.8f;
                    }
                }

                // 3) 핑퐁 방지: 방금 전환하기 직전 선수를 연속 S/Q 입력 시 바로 다시 뽑지 않음
                if (!allowRecentPingPong && _recentSwitchTimer > 0f && bp == _recentSwitchedFromPlayer)
                    score += 9.5f;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = bp;
                }
            }

            return best;
        }

        private void ClearFifaNextSwitchIndicator()
        {
            if (_nextSwitchCandidate != null && _nextSwitchCandidate.visualRig != null)
                _nextSwitchCandidate.visualRig.SetNextSwitchIndicator(false);
            _nextSwitchCandidate = null;
        }

        private void UpdateFifaNextSwitchIndicator()
        {
            bool myTeamHasBall = (_ball != null && _ball.CurrentOwner != null && _blueOutfield.Contains(_ball.CurrentOwner))
                || (_playerKeeper != null && _playerKeeper.IsPlayerControllingKeeper);

            if (myTeamHasBall || _state != MatchState.Playing)
            {
                ClearFifaNextSwitchIndicator();
                return;
            }

            SoccerPlayerController next = ComputeFifaNextSwitchCandidate(allowRecentPingPong: false);
            if (next != _nextSwitchCandidate)
            {
                if (_nextSwitchCandidate != null && _nextSwitchCandidate.visualRig != null)
                    _nextSwitchCandidate.visualRig.SetNextSwitchIndicator(false);
                _nextSwitchCandidate = next;
                if (_nextSwitchCandidate != null && _nextSwitchCandidate.visualRig != null)
                    _nextSwitchCandidate.visualRig.SetNextSwitchIndicator(true);
            }
        }

        /// <summary>
        /// 피파 기본 설정 '공중볼 및 루즈볼 자동 전환 (Air Balls & Loose Balls Auto-Switch)':
        /// 공중볼 낙하지점이나 굴러가는 루즈볼에 다른 동료가 압도적으로 가까울 때 자동으로 전환해 즉각 경합/트래핑 가능!
        /// </summary>
        private void UpdateFifaAutoSwitchOnLooseOrAirBall()
        {
            if (_ball == null || _humanPlayer == null || _autoSwitchCooldown > 0f)
                return;
            if (_ball.CurrentOwner != null || _ball.IsHeldByGoalkeeper)
                return;
            if (_playerKeeper != null && _playerKeeper.IsPlayerControllingKeeper)
                return;
            if (_humanPlayer.IsPerformingAcrobatic)
                return;

            bool isAir = _ball.IsAirborne;
            float lookAhead = isAir ? Mathf.Clamp(_ball.HeightAboveGround * 0.38f + 0.25f, 0.25f, 0.85f) : 0.38f;
            Vector2 targetBallXZ = GetPredictedBallXZ(lookAhead);
            Vector2 humanXZ = new Vector2(_humanPlayer.transform.position.x, _humanPlayer.transform.position.z);
            float humanDist = Vector2.Distance(humanXZ, targetBallXZ);

            // 현재 조작 선수가 이미 공 바로 옆(3.4m 이내)에서 경합 중이면 방해하지 않음
            if (humanDist <= 3.4f)
                return;

            SoccerPlayerController bestMate = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                SoccerPlayerController bp = _blueOutfield[i];
                if (bp == null || bp == _humanPlayer) continue;
                float d = Vector2.Distance(new Vector2(bp.transform.position.x, bp.transform.position.z), targetBallXZ);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestMate = bp;
                }
            }

            if (bestMate == null) return;

            float requiredAdvantage = isAir ? 2.6f : 3.4f;
            float maxTriggerDist = isAir ? 10.5f : 7.5f;
            if (bestDist <= maxTriggerDist && (humanDist - bestDist) >= requiredAdvantage)
            {
                _autoSwitchCooldown = 0.42f;
                SwitchControlledBluePlayer(bestMate, showToast: false, force: false);
            }
        }

        private SoccerPlayerController FindDirectionalSwitchTarget(Vector2 switchDir)
        {
            if (_humanPlayer == null || _ball == null) return null;

            Vector2 curXZ = new Vector2(_humanPlayer.transform.position.x, _humanPlayer.transform.position.z);
            Vector2 ballXZ = GetPredictedBallXZ(0.25f);
            SoccerPlayerController best = null;
            float bestScore = float.MaxValue;

            // 피파 우측 스틱(RS) 방향 전환: 현재 조작 선수 기준으로 입력한 방향(±68°)에 가장 잘 맞고 가까운 동료 선택!
            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                SoccerPlayerController bp = _blueOutfield[i];
                if (bp == null || bp == _humanPlayer) continue;

                Vector2 bpXZ = new Vector2(bp.transform.position.x, bp.transform.position.z);
                Vector2 fromCur = bpXZ - curXZ;
                float distCur = fromCur.magnitude;
                if (distCur < 0.25f) continue;

                float alignDot = Vector2.Dot(fromCur / distCur, switchDir);
                if (alignDot <= 0.36f) continue;

                float distBall = Vector2.Distance(bpXZ, ballXZ);
                float anglePenalty = (1f - alignDot) * 24f;
                float score = distCur * 0.55f + distBall * 0.45f + anglePenalty;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = bp;
                }
            }

            return best;
        }

        private void ClearSecondManPressAndKeeperRush()
        {
            if (_secondManPressTeammate != null)
            {
                _secondManPressTeammate.SetSecondManPressActive(false, null);
                _secondManPressTeammate = null;
            }
            if (_playerKeeper != null && _playerKeeper.IsManualRushOutActive)
                _playerKeeper.SetManualRushOut(false);
        }

        private SoccerPlayerController FindBestSecondManPressTeammate(SoccerPlayerController oppCarrier)
        {
            if (oppCarrier == null) return null;
            SoccerPlayerController best = null;
            float bestDist = float.MaxValue;
            Vector2 targetXZ = new Vector2(oppCarrier.transform.position.x, oppCarrier.transform.position.z);

            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                SoccerPlayerController bp = _blueOutfield[i];
                if (bp == null || bp == _humanPlayer || !bp.isAI) continue;
                float d = Vector2.Distance(new Vector2(bp.transform.position.x, bp.transform.position.z), targetXZ);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = bp;
                }
            }
            return best;
        }

        private void HandlePlayerSwitchingInput(Keyboard kb)
        {
            if (_recentSwitchTimer > 0f)
                _recentSwitchTimer = Mathf.Max(0f, _recentSwitchTimer - Time.deltaTime);
            if (_autoSwitchCooldown > 0f)
                _autoSwitchCooldown = Mathf.Max(0f, _autoSwitchCooldown - Time.deltaTime);

            // 1) 우리 팀 선수(필드 또는 골키퍼) 중 공을 소유한 사람이 있으면 무조건 그 선수로 조작 유지!
            if (EnforceAutoSwitchToBlueBallOwner())
            {
                ClearFifaNextSwitchIndicator();
                ClearSecondManPressAndKeeperRush();
                _defenseQHoldTimer = 0f;
                _defenseQTriggeredPress = false;
                _defenseCHoldTimer = 0f;
                _defenseCHeldAsJockey = false;
                return;
            }

            // 2) 공을 잡기 전에는 자동 전환하지 않음(실제 소유 획득 시에만 자동 전환)! 머리 위 '다음 전환 대상(▽)' 커서만 갱신
            UpdateFifaNextSwitchIndicator();

            if (_humanPlayer == null || _humanPlayer.IsPerformingAcrobatic)
            {
                ClearSecondManPressAndKeeperRush();
                return;
            }

            // 3) 숫자키 2~0 직접 전환 (1번 키는 썬더일레븐 고유 필살기 발동 전용!)
            if (kb != null)
            {
                if (kb.digit2Key.wasPressedThisFrame && _blueOutfield.Count > 1) { SwitchControlledBluePlayer(_blueOutfield[1]); return; }
                if (kb.digit3Key.wasPressedThisFrame && _blueOutfield.Count > 2) { SwitchControlledBluePlayer(_blueOutfield[2]); return; }
                if (kb.digit4Key.wasPressedThisFrame && _blueOutfield.Count > 3) { SwitchControlledBluePlayer(_blueOutfield[3]); return; }
                if (kb.digit5Key.wasPressedThisFrame && _blueOutfield.Count > 4) { SwitchControlledBluePlayer(_blueOutfield[4]); return; }
                if (kb.digit6Key.wasPressedThisFrame && _blueOutfield.Count > 5) { SwitchControlledBluePlayer(_blueOutfield[5]); return; }
                if (kb.digit7Key.wasPressedThisFrame && _blueOutfield.Count > 6) { SwitchControlledBluePlayer(_blueOutfield[6]); return; }
                if (kb.digit8Key.wasPressedThisFrame && _blueOutfield.Count > 7) { SwitchControlledBluePlayer(_blueOutfield[7]); return; }
                if (kb.digit9Key.wasPressedThisFrame && _blueOutfield.Count > 8) { SwitchControlledBluePlayer(_blueOutfield[8]); return; }
                if (kb.digit0Key.wasPressedThisFrame && _blueOutfield.Count > 9) { SwitchControlledBluePlayer(_blueOutfield[9]); return; }
            }

            if (_ball == null)
            {
                ClearSecondManPressAndKeeperRush();
                return;
            }

            // 루즈볼 바로 발앞(1.85m 이내)에서 패스/원터치하려는 S/Q/W 입력만 제외하고 FIFA 수비 조작 수행!
            float planarDistBall = Vector2.Distance(
                new Vector2(_humanPlayer.transform.position.x, _humanPlayer.transform.position.z),
                new Vector2(_ball.transform.position.x, _ball.transform.position.z));
            bool nearPlayableLooseBall = _ball.CurrentOwner == null && !_ball.IsAirborne && planarDistBall <= 1.85f;
            SoccerPlayerController oppCarrier = (_ball.CurrentOwner != null && _ball.CurrentOwner.attackingGoalSign < 0)
                ? _ball.CurrentOwner
                : null;

            // 3-A) FIFA 수비 [W] 홀드: 골키퍼 전진 (GK Rush Out) — 상대가 공을 잡았거나 수비 루즈볼 시 W를 누르고 있으면 키퍼가 전력 돌진!
            bool wHeldDefense = kb != null && kb.wKey.isPressed && !nearPlayableLooseBall && !_ball.IsHeldByGoalkeeper;
            if (_playerKeeper != null)
                _playerKeeper.SetManualRushOut(wHeldDefense);

            // 3-B) FIFA 수비 [Q] 홀드 (>= 0.16초): 협력 수비 / 2차 압박 (Second-Man Press) | [Q] 단타 (< 0.16초): 커서 전환!
            bool qHeld = kb != null && kb.qKey.isPressed && !nearPlayableLooseBall;
            bool qReleased = kb != null && kb.qKey.wasReleasedThisFrame;
            if (qHeld)
            {
                _defenseQHoldTimer += Time.deltaTime;
                if (_defenseQHoldTimer >= 0.16f && oppCarrier != null)
                {
                    _defenseQTriggeredPress = true;
                    SoccerPlayerController presser = FindBestSecondManPressTeammate(oppCarrier);
                    if (_secondManPressTeammate != null && _secondManPressTeammate != presser)
                        _secondManPressTeammate.SetSecondManPressActive(false, null);
                    _secondManPressTeammate = presser;
                    if (_secondManPressTeammate != null)
                        _secondManPressTeammate.SetSecondManPressActive(true, oppCarrier);
                }
            }
            else
            {
                if (_secondManPressTeammate != null)
                {
                    _secondManPressTeammate.SetSecondManPressActive(false, null);
                    _secondManPressTeammate = null;
                }
                if (qReleased && !_defenseQTriggeredPress && !nearPlayableLooseBall)
                {
                    SoccerPlayerController target = _nextSwitchCandidate != null
                        ? _nextSwitchCandidate
                        : ComputeFifaNextSwitchCandidate(allowRecentPingPong: true);
                    if (target != null)
                    {
                        _autoSwitchCooldown = 0.45f;
                        SwitchControlledBluePlayer(target, showToast: false, force: false);
                    }
                    _defenseQHoldTimer = 0f;
                    _defenseQTriggeredPress = false;
                    return;
                }
                _defenseQHoldTimer = 0f;
                _defenseQTriggeredPress = false;
            }

            // 4) FIFA [S] 즉시 스마트 전환 (0ms 지연!) -> 머리 위 흰색 '다음 전환 커서(▽)' 선수로 전환!
            bool sPressed = kb != null && kb.sKey.wasPressedThisFrame;
            if (sPressed && !nearPlayableLooseBall)
            {
                SoccerPlayerController target = _nextSwitchCandidate != null
                    ? _nextSwitchCandidate
                    : ComputeFifaNextSwitchCandidate(allowRecentPingPong: true);
                if (target != null)
                {
                    _autoSwitchCooldown = 0.45f;
                    SwitchControlledBluePlayer(target, showToast: false, force: false);
                }
                return;
            }

            // 5) FIFA [C] 홀드 (>= 0.16초): 자키 수비(Jockey) 유지 | [C] 단타 (< 0.16초): 우측 스틱식 방향 전환 / 다음 커서(▽) 전환!
            bool cHeld = kb != null && kb.cKey.isPressed;
            bool cReleased = kb != null && kb.cKey.wasReleasedThisFrame;
            if (cHeld)
            {
                _defenseCHoldTimer += Time.deltaTime;
                if (_defenseCHoldTimer >= 0.16f)
                    _defenseCHeldAsJockey = true;
            }
            else if (cReleased)
            {
                bool wasQuickTap = !_defenseCHeldAsJockey;
                _defenseCHoldTimer = 0f;
                _defenseCHeldAsJockey = false;

                if (wasQuickTap)
                {
                    Vector2 moveIn = SoccerPlayerController.ReadMoveInput();
                    SoccerPlayerController target = null;
                    if (moveIn.sqrMagnitude > 0.04f)
                    {
                        Vector2 switchDir;
                        bool isBroadcast = _dynamicCam == null || _dynamicCam.UseThirdPersonBroadcast;
                        if (isBroadcast)
                        {
                            switchDir = moveIn.normalized;
                        }
                        else
                        {
                            Vector3 worldDir = _humanPlayer.transform.forward * moveIn.y + _humanPlayer.transform.right * moveIn.x;
                            switchDir = new Vector2(worldDir.x, worldDir.z).normalized;
                        }
                        target = FindDirectionalSwitchTarget(switchDir);
                    }

                    if (target == null)
                        target = _nextSwitchCandidate != null ? _nextSwitchCandidate : ComputeFifaNextSwitchCandidate(allowRecentPingPong: true);

                    if (target != null)
                    {
                        _autoSwitchCooldown = 0.45f;
                        SwitchControlledBluePlayer(target, showToast: false, force: false);
                    }
                }
            }
            else
            {
                _defenseCHoldTimer = 0f;
                _defenseCHeldAsJockey = false;
            }
        }

        private void SetupKickoffPositions(bool playerGetsBallFirst)
        {
            ClearFifaNextSwitchIndicator();
            ClearSecondManPressAndKeeperRush();
            _defenseQHoldTimer = 0f;
            _defenseQTriggeredPress = false;
            _defenseCHoldTimer = 0f;
            _defenseCHeldAsJockey = false;
            _recentSwitchedFromPlayer = null;
            _recentSwitchTimer = 0f;
            _autoSwitchCooldown = 0f;
            _outOfPlayGraceTimer = 0.55f;
            if (_ball != null)
                _ball.ClearOutOfPlayLatch();
            ResetGodHandCombo();
            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.StopBallAura();
            if (_dynamicCam != null)
                _dynamicCam.SetFreeKickCamera(false);
            if (_ui != null)
                _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            ResetAllOutfieldForKickoff();
            _playerKeeper.ResetPosition();
            _aiKeeper.ResetPosition();
            if (_referee != null)
                _referee.ResetForKickoff();
            ClearReplayBuffer();

            // 105m x 68m 정규 구장 11 vs 11 랜덤 포메이션 킥오프 진형 배치! (kickoffDepthX, kickoffLaneZ는 미터 단위 좌표)
            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                SoccerPlayerController bp = _blueOutfield[i];
                if (bp == null || bp == _humanPlayer) continue;
                FormationSlot slot = bp.AssignedSlot;
                float x = Mathf.Clamp(slot.kickoffDepthX, -ShotCalculator.PitchHalfLength + 6f, -3.5f);
                float z = Mathf.Clamp(slot.kickoffLaneZ, -ShotCalculator.PitchHalfWidth + 4f, ShotCalculator.PitchHalfWidth - 4f);
                bp.transform.position = new Vector3(x, 0f, z);
                bp.transform.rotation = Quaternion.LookRotation(Vector3.right);
            }

            for (int i = 0; i < _redOutfield.Count; i++)
            {
                SoccerPlayerController rp = _redOutfield[i];
                if (rp == null || rp == _aiPlayer) continue;
                FormationSlot slot = rp.AssignedSlot;
                float x = Mathf.Clamp(-slot.kickoffDepthX, 3.5f, ShotCalculator.PitchHalfLength - 6f);
                float z = Mathf.Clamp(-slot.kickoffLaneZ, -ShotCalculator.PitchHalfWidth + 4f, ShotCalculator.PitchHalfWidth - 4f);
                rp.transform.position = new Vector3(x, 0f, z);
                rp.transform.rotation = Quaternion.LookRotation(Vector3.left);
            }

            if (playerGetsBallFirst)
            {
                // 블루팀 최전방 공격수(0번)에게 킥오프 조작권 정렬 후 중앙 스팟 뒤 배치!
                if (_blueOutfield.Count > 0 && _humanPlayer != _blueOutfield[0])
                    SwitchControlledBluePlayer(_blueOutfield[0], showToast: false);

                _humanPlayer.transform.position = new Vector3(-0.92f, 0f, 0f);
                _humanPlayer.AlignFirstPersonToDirection(Vector3.right, 12.0f);

                // 킥오프 패스를 받을 아군 동료 1명을 중앙 근처 후방에 바로 대기 배치!
                _kickoffDefaultReceiver = _blueOutfield.Count > 1 ? _blueOutfield[1] : null;
                if (_kickoffDefaultReceiver != null)
                {
                    _kickoffDefaultReceiver.transform.position = new Vector3(-5.2f, 0f, 3.2f);
                    Vector3 toBall = (Vector3.zero - _kickoffDefaultReceiver.transform.position).normalized;
                    _kickoffDefaultReceiver.transform.rotation = Quaternion.LookRotation(toBall, Vector3.up);
                }

                // 상대 팀 전원 센터서클(9.15m) 바깥 대기!
                _aiPlayer.transform.position = new Vector3(10.6f, 0f, 0f);
                _aiPlayer.transform.rotation = Quaternion.LookRotation(Vector3.left);
                for (int i = 0; i < _redOutfield.Count; i++)
                {
                    SoccerPlayerController rp = _redOutfield[i];
                    if (rp == null) continue;
                    Vector3 p = rp.transform.position;
                    if (new Vector2(p.x, p.z).magnitude < 10.2f)
                    {
                        p.x = Mathf.Max(p.x, 10.2f);
                        rp.transform.position = p;
                    }
                }
            }
            else
            {
                _humanPlayer.transform.position = new Vector3(-10.6f, 0f, 0f);
                _humanPlayer.AlignFirstPersonToDirection(Vector3.right, 12.0f);

                for (int i = 0; i < _blueOutfield.Count; i++)
                {
                    SoccerPlayerController bp = _blueOutfield[i];
                    if (bp == null) continue;
                    Vector3 p = bp.transform.position;
                    if (new Vector2(p.x, p.z).magnitude < 10.2f)
                    {
                        p.x = Mathf.Min(p.x, -10.2f);
                        bp.transform.position = p;
                    }
                }

                _aiPlayer.transform.position = new Vector3(0.92f, 0f, 0f);
                _aiPlayer.transform.rotation = Quaternion.LookRotation(Vector3.left);

                _kickoffDefaultReceiver = _redOutfield.Count > 1 ? _redOutfield[1] : null;
                if (_kickoffDefaultReceiver != null)
                {
                    _kickoffDefaultReceiver.transform.position = new Vector3(5.2f, 0f, -3.2f);
                    Vector3 toBall = (Vector3.zero - _kickoffDefaultReceiver.transform.position).normalized;
                    _kickoffDefaultReceiver.transform.rotation = Quaternion.LookRotation(toBall, Vector3.up);
                }
            }

            _kickoffIsPlayerTeam = playerGetsBallFirst;
            _kickoffTaker = playerGetsBallFirst ? _humanPlayer : _aiPlayer;
            _kickoffAiWaitTimer = 1.05f;

            // 공은 정확히 센터 스팟 (0, BallRadius, 0)에 정지! 패스를 차기 전까지는 굴러가지 않음!
            _ball.ResetAtPosition(new Vector3(0f, SoccerBall.BallRadius, 0f));
        }

        private void EnterKickoffReadyState(bool playerGetsBallFirst, string customToast = null)
        {
            SetupKickoffPositions(playerGetsBallFirst);
            _state = MatchState.KickoffReady;
            SetAllOutfieldControls(false);
            UpdateActiveRedCursorPlayer();
            if (_ui != null)
            {
                _ui.UpdateScoreAndTimer(_playerScore, _aiScore, _remainingTime);
                _ui.UpdatePlayerWorldHud(_humanPlayer);
                _ui.UpdateFifaCursorNameplates(_humanPlayer, _activeRedCursorPlayer, _ball);
                _ui.UpdateTacticalMinimap(_humanPlayer, _blueOutfield, _aiPlayer, _redDefenders, _playerKeeper, _aiKeeper, _ball, _activeRedCursorPlayer);
                string msg = !string.IsNullOrEmpty(customToast)
                    ? customToast
                    : (playerGetsBallFirst
                        ? "⚽ [킥오프 대기] [S] 패스 키를 눌러 우리 팀 동료에게 패스하면 경기가 시작됩니다!"
                        : "⚽ [상대 킥오프] 상대 팀이 중앙에서 패스로 경기를 재개합니다...");
                _ui.ShowShotToast(msg, false);
            }
        }

        private void UpdateKickoffReadyMode(float dt, Keyboard kb)
        {
            // 패스를 누르기 전까지 공은 센터 스팟 중앙에 완전히 고정!
            Vector3 centerSpot = new Vector3(0f, SoccerBall.BallRadius, 0f);
            if (_ball != null)
            {
                _ball.transform.position = centerSpot;
                if (_ball.Rb != null && !_ball.Rb.isKinematic)
                {
                    _ball.Rb.position = centerSpot;
                    _ball.Rb.linearVelocity = Vector3.zero;
                    _ball.Rb.angularVelocity = Vector3.zero;
                }
            }

            UpdateActiveRedCursorPlayer();
            if (_ui != null)
            {
                _ui.UpdateScoreAndTimer(_playerScore, _aiScore, _remainingTime);
                _ui.UpdatePlayerWorldHud(_humanPlayer);
                _ui.UpdateFifaCursorNameplates(_humanPlayer, _activeRedCursorPlayer, _ball);
                _ui.UpdateTacticalMinimap(_humanPlayer, _blueOutfield, _aiPlayer, _redDefenders, _playerKeeper, _aiKeeper, _ball, _activeRedCursorPlayer);
            }

            if (kb != null)
            {
                if (kb.tKey.wasPressedThisFrame)
                {
                    BeginNewMatchWithRandomPlayers();
                    return;
                }
                if (kb.tabKey.wasPressedThisFrame)
                {
                    _stateBeforePeek = MatchState.KickoffReady;
                    _state = MatchState.PausedPeekStats;
                    SetCursorLocked(false);
                    SetAllOutfieldControls(false);
                    Time.timeScale = 0f;
                    if (_dynamicCam != null)
                        _dynamicCam.SetPreMatchPreview(true);
                    _ui.UpdateControlledPlayerHudInfo(_humanPlayer);
                    _ui.ShowPreMatchStats(isMidGamePeek: true);
                    return;
                }
            }

            if (_kickoffIsPlayerTeam)
            {
                if (_humanPlayer == null) return;

                // 플레이어는 제자리에 서서 방향키/마우스로 패스할 동료 방향만 조준 가능 (패스 안 누르면 시작 안 됨!)
                Vector2 moveIn = SoccerPlayerController.ReadMoveInput();
                bool isBroadcast = _dynamicCam != null && _dynamicCam.UseThirdPersonBroadcast;
                if (isBroadcast)
                {
                    if (moveIn.sqrMagnitude > 0.04f)
                    {
                        Vector3 lookDir = new Vector3(moveIn.x, 0f, moveIn.y).normalized;
                        _humanPlayer.transform.rotation = Quaternion.Slerp(_humanPlayer.transform.rotation, Quaternion.LookRotation(lookDir, Vector3.up), 1f - Mathf.Exp(-14f * dt));
                    }
                }
                else
                {
                    _humanPlayer.UpdateFreeKickHumanLookAndAim(dt, lockLookForCurveDrag: false);
                }

                // 패스 키(S / W / A / 우클릭)를 눌렀을 때만 우리 팀 동료에게 패스하며 경기 시작!!
                bool passS = SoccerPlayerController.ReadPassPressedThisFrame();
                bool passW = SoccerPlayerController.ReadThroughPassWPressedThisFrame();
                bool passA = SoccerPlayerController.ReadLobAPressedThisFrame();

                if (passS || passW || passA)
                {
                    Vector3 aimDir = Vector3.zero;
                    if (isBroadcast && moveIn.sqrMagnitude > 0.04f)
                        aimDir = new Vector3(moveIn.x, 0f, moveIn.y).normalized;
                    else if (!isBroadcast)
                        aimDir = _humanPlayer.GetFirstPersonAimDirection();

                    SoccerPlayerController targetMate = null;
                    if (aimDir.sqrMagnitude > 0.04f)
                        targetMate = _humanPlayer.FindBestPassTarget(aimDir, preferForward: false);
                    if (targetMate == null || targetMate == _humanPlayer)
                        targetMate = _kickoffDefaultReceiver;

                    _state = MatchState.Playing;
                    SetAllOutfieldControls(true);
                    _humanPlayer.ExecuteGroundPass(targetMate, isThroughPass: passW);

                    if (_ui != null)
                        _ui.ShowShotToast("⚽ 킥오프 패스! 경기가 시작되었습니다!", false);
                }
            }
            else
            {
                // AI 킥오프: 잠시 대기 후 중앙에서 자기 팀 동료에게 패스하며 경기 재개!
                _kickoffAiWaitTimer -= dt;
                if (_kickoffAiWaitTimer <= 0f)
                {
                    _state = MatchState.Playing;
                    SetAllOutfieldControls(true);
                    if (_aiPlayer != null)
                        _aiPlayer.ExecuteGroundPass(_kickoffDefaultReceiver, isThroughPass: false);

                    if (_ui != null)
                        _ui.ShowShotToast("⚽ 상대 팀이 킥오프 패스로 경기를 재개했습니다!", false);
                }
            }
        }

        /// <summary>
        /// 공이 이미 골라인을 통과했거나 유효슈팅 궤적으로 골문을 향해 날아가고 있는지 판정 (어드밴티지 / 동시 골 인정용)
        /// </summary>
        private bool IsBallScoringOrEnteringGoal( out int scoringGoalSign )
        {
            scoringGoalSign = 0;
            if (_ball == null) return false;

            Vector3 p = _ball.transform.position;
            Vector3 v = _ball.Rb != null ? _ball.Rb.linearVelocity : Vector3.zero;

            bool withinGoalMouthYZ = Mathf.Abs(p.z) <= (ShotCalculator.GoalHalfWidth + 0.15f)
                                  && p.y <= (ShotCalculator.GoalHeight + 0.20f);

            // 1) 이미 골라인 근처 또는 골문 안쪽으로 진입한 경우
            if (withinGoalMouthYZ && Mathf.Abs(p.x) >= (ShotCalculator.PitchHalfLength - SoccerBall.BallRadius * 1.2f))
            {
                scoringGoalSign = p.x >= 0f ? 1 : -1;
                return true;
            }

            // 2) 슈팅된 공이 골문 안쪽을 향해 빠르게 날아가고 있어 곧 골라인을 통과하는 경우 (어드밴티지 룰)
            if (_ball.CurrentOwner == null && Mathf.Abs(v.x) > 4.5f)
            {
                int dirSign = v.x > 0f ? 1 : -1;
                float goalX = dirSign * ShotCalculator.PitchHalfLength;
                float distX = (goalX - p.x) * dirSign;
                if (distX >= -2.5f && distX <= 18.0f)
                {
                    float tToGoal = Mathf.Max(0f, distX / Mathf.Abs(v.x));
                    if (tToGoal <= 0.75f)
                    {
                        float predZ = p.z + v.z * tToGoal + 0.5f * _ball.ActiveCurveAcceleration.z * tToGoal * tToGoal;
                        float predY = p.y + v.y * tToGoal - 0.5f * 9.81f * tToGoal * tToGoal;
                        if (Mathf.Abs(predZ) <= (ShotCalculator.GoalHalfWidth + 0.25f) &&
                            predY >= -0.2f && predY <= (ShotCalculator.GoalHeight + 0.25f))
                        {
                            // 공격 팀이 찬 공이 상대 골문으로 들어가거나 자책골 궤적인 경우 반칙으로 끊지 않음
                            scoringGoalSign = dirSign;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private enum ProtestOutcome
        {
            Upheld = 0,
            DirectOverturn = 1,
            GoToVarReview = 2
        }

        private void ClearReplayBuffer()
        {
            _replayWriteIdx = 0;
            _replayCount = 0;
            _replaySampleAccum = 0f;
            _isPlayingFoulReplay = false;
            _recordPostFoulImpactFrames = false;
            SetAllReplayPoseOverride(false);
        }

        private void SetAllReplayPoseOverride(bool active)
        {
            for (int i = 0; i < _allOutfield.Count; i++)
            {
                if (_allOutfield[i] != null && _allOutfield[i].visualRig != null)
                {
                    _allOutfield[i].visualRig.IsReplayPoseOverride = active;
                    _allOutfield[i].visualRig.SetIndicatorsSuppressed(active);
                }
            }
            if (_playerKeeper != null && _playerKeeper.visualRig != null)
            {
                _playerKeeper.visualRig.IsReplayPoseOverride = active;
                _playerKeeper.visualRig.SetIndicatorsSuppressed(active);
            }
            if (_aiKeeper != null && _aiKeeper.visualRig != null)
            {
                _aiKeeper.visualRig.IsReplayPoseOverride = active;
                _aiKeeper.visualRig.SetIndicatorsSuppressed(active);
            }
        }

        private void CaptureReplaySnapshot(ReplaySnapshot dst)
        {
            dst.recordTime = Time.time;
            if (_ball != null)
            {
                dst.ballPos = _ball.transform.position;
                dst.ballRot = _ball.transform.rotation;
            }
            int n = _allOutfield.Count;
            if (dst.outfieldPos == null || dst.outfieldPos.Length != n)
            {
                dst.outfieldPos = new Vector3[n];
                dst.outfieldRot = new Quaternion[n];
                dst.outfieldPoses = new PlayerVisualRig.RigPoseSnapshot[n];
            }
            for (int i = 0; i < n; i++)
            {
                if (_allOutfield[i] != null)
                {
                    dst.outfieldPos[i] = _allOutfield[i].transform.position;
                    dst.outfieldRot[i] = _allOutfield[i].transform.rotation;
                    dst.outfieldPoses[i] = _allOutfield[i].visualRig != null
                        ? _allOutfield[i].visualRig.CaptureRigPose()
                        : default;
                }
            }
            if (_playerKeeper != null) { dst.blueGkPos = _playerKeeper.transform.position; dst.blueGkRot = _playerKeeper.transform.rotation; }
            if (_aiKeeper != null) { dst.redGkPos = _aiKeeper.transform.position; dst.redGkRot = _aiKeeper.transform.rotation; }
            if (_referee != null) { dst.refPos = _referee.transform.position; dst.refRot = _referee.transform.rotation; }

            if (_dynamicCam != null)
            {
                Camera cam = _dynamicCam.GetComponent<Camera>();
                dst.hasCamPose = true;
                dst.camPos = _dynamicCam.transform.position;
                dst.camRot = _dynamicCam.transform.rotation;
                dst.camFov = cam != null ? cam.fieldOfView : 32.5f;
            }
        }

        private void ApplyReplaySnapshotInterpolated(ReplaySnapshot a, ReplaySnapshot b, float t, bool applyCamera = true)
        {
            if (a == null) return;
            if (b == null) b = a;
            if (_ball != null)
            {
                _ball.transform.position = Vector3.Lerp(a.ballPos, b.ballPos, t);
                _ball.transform.rotation = Quaternion.Slerp(a.ballRot, b.ballRot, t);
            }
            int n = _allOutfield.Count;
            for (int i = 0; i < n; i++)
            {
                if (_allOutfield[i] == null || a.outfieldPos == null || i >= a.outfieldPos.Length) continue;
                _allOutfield[i].transform.position = Vector3.Lerp(a.outfieldPos[i], b.outfieldPos[i], t);
                _allOutfield[i].transform.rotation = Quaternion.Slerp(a.outfieldRot[i], b.outfieldRot[i], t);
                if (_allOutfield[i].visualRig != null && a.outfieldPoses != null && i < a.outfieldPoses.Length)
                {
                    PlayerVisualRig.RigPoseSnapshot poseB = (b.outfieldPoses != null && i < b.outfieldPoses.Length)
                        ? b.outfieldPoses[i]
                        : a.outfieldPoses[i];
                    _allOutfield[i].visualRig.ApplyRigPoseInterpolated(a.outfieldPoses[i], poseB, t);
                }
            }
            if (_playerKeeper != null)
            {
                _playerKeeper.transform.position = Vector3.Lerp(a.blueGkPos, b.blueGkPos, t);
                _playerKeeper.transform.rotation = Quaternion.Slerp(a.blueGkRot, b.blueGkRot, t);
            }
            if (_aiKeeper != null)
            {
                _aiKeeper.transform.position = Vector3.Lerp(a.redGkPos, b.redGkPos, t);
                _aiKeeper.transform.rotation = Quaternion.Slerp(a.redGkRot, b.redGkRot, t);
            }
            if (_referee != null)
            {
                _referee.transform.position = Vector3.Lerp(a.refPos, b.refPos, t);
                _referee.transform.rotation = Quaternion.Slerp(a.refRot, b.refRot, t);
            }
            if (applyCamera && a.hasCamPose && _dynamicCam != null)
            {
                Vector3 cPos = b.hasCamPose ? Vector3.Lerp(a.camPos, b.camPos, t) : a.camPos;
                Quaternion cRot = b.hasCamPose ? Quaternion.Slerp(a.camRot, b.camRot, t) : a.camRot;
                float cFov = b.hasCamPose ? Mathf.Lerp(a.camFov, b.camFov, t) : a.camFov;
                _dynamicCam.SetFoulReplayExactCameraPose(cPos, cRot, cFov);
            }
        }

        private void RecordReplayFrameIfPlaying(float dt)
        {
            if (_isPlayingFoulReplay || _ball == null) return;
            if (_state != MatchState.Playing && !_recordPostFoulImpactFrames) return;
            _replaySampleAccum += dt;
            if (_replaySampleAccum < 0.033f) return;
            _replaySampleAccum = 0f;

            ReplaySnapshot slot = _replayRing[_replayWriteIdx];
            if (slot == null)
            {
                slot = new ReplaySnapshot();
                _replayRing[_replayWriteIdx] = slot;
            }
            CaptureReplaySnapshot(slot);
            _replayWriteIdx = (_replayWriteIdx + 1) % ReplayBufferCapacity;
            if (_replayCount < ReplayBufferCapacity) _replayCount++;
        }

        private IEnumerator PlayFoulSlowMotionReplayRoutine(FoulEventArgs foul, string replayTitle)
        {
            if (_replayCount < 6) yield break;

            _isPlayingFoulReplay = true;
            _recordPostFoulImpactFrames = false;

            // 리플레이 직전 실제 경기 좌표 + 풀 포즈 백업 & 공 물리 일시 정지
            ReplaySnapshot liveBackup = new ReplaySnapshot();
            CaptureReplaySnapshot(liveBackup);
            bool prevBallKinematic = _ball != null && _ball.Rb != null && _ball.Rb.isKinematic;
            Vector3 prevBallVel = (_ball != null && _ball.Rb != null && !prevBallKinematic) ? _ball.Rb.linearVelocity : Vector3.zero;
            if (_ball != null && _ball.Rb != null)
            {
                _ball.Rb.isKinematic = true;
                _ball.IsLockedForCinematic = true;
            }

            // 최근 ~72프레임(약 2.4초: 접근 -> 태클/핸들 임팩트 -> 넘어짐!)을 실제 포즈·실제 화면 그대로 0.36x 슬로우모션 재생!
            int playCount = Mathf.Min(_replayCount, 72);
            int oldestIdx = (_replayWriteIdx - playCount + ReplayBufferCapacity) % ReplayBufferCapacity;
            ReplaySnapshot[] clip = new ReplaySnapshot[playCount];
            for (int i = 0; i < playCount; i++)
                clip[i] = _replayRing[(oldestIdx + i) % ReplayBufferCapacity];

            SetCursorLocked(false);
            SetAllReplayPoseOverride(true);
            Transform victimTr = foul.victim != null ? foul.victim.transform : null;
            Transform offenderTr = foul.offender != null ? foul.offender.transform : null;
            // 핸들링 반칙은 반칙을 한 선수(offender) 정중앙 기준, 일반 태클 반칙은 반칙 당한 선수(victim) 정중앙 기준!
            Transform primaryFocusTr = foul.isHandball ? offenderTr : victimTr;
            Transform secondaryFocusTr = foul.isHandball
                ? (_ball != null ? _ball.transform : null)
                : offenderTr;
            if (_dynamicCam != null)
                _dynamicCam.BeginFoulReplayCamera(foul.foulSpot, primaryFocusTr, secondaryFocusTr);

            // 리플레이 구간(및 직전 발동 중이던 지속형 스킬 포함)에 발생한 모든 필살기/스킬/피격 VFX 타임라인 추출!
            float clipStartTime = clip[0].recordTime;
            float clipEndTime = clip[playCount - 1].recordTime;
            List<ImpactVfxManager.RecordedVfxEvent> vfxTimeline = ImpactVfxManager.Instance != null
                ? ImpactVfxManager.Instance.GetRecordedEventsInWindow(clipStartTime - 1.35f, clipEndTime + 0.06f)
                : null;
            int nextVfxIdx = 0;
            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.BeginReplayVfxPlayback();

            float replayDur = Mathf.Clamp(playCount * 0.033f / 0.36f, 2.4f, 4.8f);
            float elapsed = 0f;
            while (elapsed < replayDur)
            {
                if (_state != MatchState.FoulSequence) break;
                elapsed += Time.unscaledDeltaTime;
                float prog = Mathf.Clamp01(elapsed / replayDur);

                float fIdx = prog * (playCount - 1);
                int idxA = Mathf.Clamp(Mathf.FloorToInt(fIdx), 0, playCount - 1);
                int idxB = Mathf.Clamp(idxA + 1, 0, playCount - 1);
                float subT = fIdx - idxA;
                ApplyReplaySnapshotInterpolated(clip[idxA], clip[idxB], subT, applyCamera: true);

                // 현재 리플레이 시점까지 도달한 스킬·필살기·충격파·피격 리액션 VFX를 정확한 타이밍에 재생!
                if (vfxTimeline != null && ImpactVfxManager.Instance != null)
                {
                    float curReplayTime = Mathf.Lerp(clip[idxA].recordTime, clip[idxB].recordTime, subT);
                    float remainingReplaySec = Mathf.Max(0.25f, replayDur - elapsed);
                    while (nextVfxIdx < vfxTimeline.Count && vfxTimeline[nextVfxIdx].time <= curReplayTime + 0.02f)
                    {
                        ImpactVfxManager.RecordedVfxEvent ev = vfxTimeline[nextVfxIdx];
                        // 리플레이 시작 전 이미 발동돼 있던 이벤트는 지속형 스킬 VFX만 첫 프레임에 이어서 표시
                        bool isPreClipEvent = ev.time < clipStartTime - 0.02f;
                        bool isSustainedKind = ev.kind == ImpactVfxManager.ReplayVfxKind.HissatsuSkill
                                            || ev.kind == ImpactVfxManager.ReplayVfxKind.OpponentHitReaction
                                            || ev.kind == ImpactVfxManager.ReplayVfxKind.FireTornadoVortex
                                            || ev.kind == ImpactVfxManager.ReplayVfxKind.BallFlightAura
                                            || ev.kind == ImpactVfxManager.ReplayVfxKind.GodHand
                                            || ev.kind == ImpactVfxManager.ReplayVfxKind.MajinTheHand;
                        if (!isPreClipEvent || isSustainedKind)
                            ImpactVfxManager.Instance.ReplayRecordedVfxEvent(ev, remainingReplaySec);
                        nextVfxIdx++;
                    }
                }

                _ui.ShowSlowMoReplayOverlay(replayTitle, prog);

                // [S] 키 또는 스킵 버튼 클릭 시 즉시 리플레이 스킵!
                Keyboard kb = Keyboard.current;
                if ((kb != null && kb.sKey.wasPressedThisFrame) || _ui.ConsumeReplaySkipRequested())
                    break;

                yield return null;
            }

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.EndReplayVfxPlayback();

            // 실제 경기 좌표·포즈 및 공 물리 상태 완벽 복구!
            ApplyReplaySnapshotInterpolated(liveBackup, liveBackup, 0f, applyCamera: false);
            SetAllReplayPoseOverride(false);
            _isPlayingFoulReplay = false;
            if (_ball != null && _ball.Rb != null)
            {
                _ball.IsLockedForCinematic = false;
                _ball.Rb.isKinematic = prevBallKinematic;
                if (!prevBallKinematic)
                    _ball.Rb.linearVelocity = prevBallVel * 0.15f;
            }
            if (_dynamicCam != null)
                _dynamicCam.EndFoulReplayCamera();
            _ui.HideSlowMoReplayOverlay(restoreHud: true);
        }

        private IEnumerator PlayVarOnFieldReviewRoutine(
            FoulEventArgs foul,
            RefereeCardType issuedCard,
            string offenderName,
            System.Action<bool> onVerdictResolved)
        {
            if (_referee == null)
            {
                onVerdictResolved?.Invoke(false);
                yield break;
            }

            // VAR 번복 확률: 소매 경계 핸들/애매한 판정은 64% 번복, 일반 논란 판정은 40% 번복!
            bool overturn = UnityEngine.Random.value < (foul.isBorderlineCall ? 0.64f : 0.40f);
            Vector3 monitorPos = _referee.VarMonitorWorldPos;
            _referee.BeginVarReviewSequence(4.4f);

            if (_dynamicCam != null)
            {
                _dynamicCam.EndRefereeProtestCutscene();
                _dynamicCam.BeginVarMonitorCamera(_referee.transform, monitorPos);
            }

            string checkSubject = foul.isHandball
                ? "FIFA 제12조 핸들링 소매 경계선·팔 위치 정밀 판독 중..."
                : (_fkSetPieceType == SetPieceType.PenaltyKick
                    ? "페널티 박스 내 접촉 및 공 선터치 여부 정밀 판독 중..."
                    : "태클 위험도 및 공 접촉 순서 정밀 판독 중...");

            _ui.ShowVarReviewOverlay(
                "VAR  ·  ON-FIELD REVIEW IN PROGRESS",
                "주심 온필드 모니터 확인 중...",
                checkSubject,
                new Color(0.24f, 0.88f, 1.0f));

            float reviewTime = 2.45f;
            float elapsed = 0f;
            bool skipped = false;
            while (elapsed < reviewTime)
            {
                if (_state != MatchState.FoulSequence)
                {
                    if (_dynamicCam != null) _dynamicCam.EndVarMonitorCamera();
                    _ui.HideVarReviewOverlay(restoreHud: true);
                    yield break;
                }
                elapsed += Time.unscaledDeltaTime;
                Keyboard kb = Keyboard.current;
                if (elapsed >= 0.45f && ((kb != null && kb.sKey.wasPressedThisFrame) || _ui.ConsumeVarSkipRequested()))
                {
                    skipped = true;
                    break;
                }
                yield return null;
            }

            // VAR 최종 판정 발표! (반칙·세트피스는 확정 유지, 옐로/레드카드만 번복 취소·감경!)
            if (overturn)
            {
                if (_referee != null)
                    _referee.BeginOverturnGesture(foul.offender != null ? foul.offender.transform : null, 1.6f);
                bool wasRed = issuedCard == RefereeCardType.DirectRed || issuedCard == RefereeCardType.SecondYellowRed;
                string verdictTitle = wasRed
                    ? "판정 번복!!  (레드카드 취소 · 퇴장 면제!)"
                    : "판정 번복!!  (옐로카드 취소 · 구두 주의!)";
                string reason = wasRed
                    ? $"{offenderName} 고의성 부족 확인! 반칙·세트피스는 유지하되 레드카드 퇴장을 옐로카드로 감경합니다!"
                    : $"{offenderName} 반칙은 인정되나 카드감 아님 확인! 옐로카드를 취소하고 세트피스를 진행합니다!";
                _ui.ShowVarReviewOverlay(
                    "VAR FINAL VERDICT  ·  CARD OVERTURNED!!",
                    verdictTitle,
                    reason,
                    new Color(0.18f, 0.96f, 0.56f));
            }
            else
            {
                string confirmReason = foul.isHandball
                    ? $"{offenderName}의 명백한 핸들링 반칙 확인! 기존 카드 및 세트피스 원심 유지!"
                    : $"{offenderName}의 명백한 과격 반칙 확인! 기존 카드 및 세트피스 원심 유지!";
                _ui.ShowVarReviewOverlay(
                    "VAR FINAL VERDICT  ·  CARD CONFIRMED",
                    "원심 유지!  (카드 · 반칙 판정 확정)",
                    confirmReason,
                    new Color(1.0f, 0.34f, 0.24f));
            }

            float verdictWait = skipped ? 0.85f : 1.75f;
            float vElapsed = 0f;
            while (vElapsed < verdictWait)
            {
                if (_state != MatchState.FoulSequence) break;
                vElapsed += Time.unscaledDeltaTime;
                Keyboard kb = Keyboard.current;
                if (vElapsed >= 0.30f && ((kb != null && kb.sKey.wasPressedThisFrame) || _ui.ConsumeVarSkipRequested()))
                    break;
                yield return null;
            }

            if (_dynamicCam != null)
                _dynamicCam.EndVarMonitorCamera();
            _ui.HideVarReviewOverlay(restoreHud: true);
            onVerdictResolved?.Invoke(overturn);
        }

        private IEnumerator PlayRefereeProtestCutsceneRoutine(
            FoulEventArgs foul,
            RefereeCardType issuedCard,
            string offenderName,
            bool isControversialBorderline,
            System.Action<ProtestOutcome> onOutcomeDecided)
        {
            if (foul.offender == null || _referee == null)
            {
                onOutcomeDecided?.Invoke(ProtestOutcome.Upheld);
                yield break;
            }

            // 심판이 항의를 듣고 내리는 3가지 결말 결정:
            // 1) 항의가 정말 맞다고 판단 -> 즉각 판정 번복(DirectOverturn)
            // 2) 애매하다 판단 -> VAR 온필드 모니터 확인(GoToVarReview)
            // 3) 단호하게 원심 유지(Upheld)
            ProtestOutcome outcome = ProtestOutcome.Upheld;
            if (issuedCard != RefereeCardType.None)
            {
                float roll = UnityEngine.Random.value;
                bool canGoVar = foul.isBorderlineCall || foul.isHandball || isControversialBorderline
                             || _fkSetPieceType == SetPieceType.PenaltyKick
                             || issuedCard == RefereeCardType.DirectRed
                             || issuedCard == RefereeCardType.SecondYellowRed;

                if (foul.isBorderlineCall && roll < 0.28f)
                    outcome = ProtestOutcome.DirectOverturn;
                else if (canGoVar && roll < 0.72f)
                    outcome = ProtestOutcome.GoToVarReview;
                else if (isControversialBorderline && roll < 0.84f)
                    outcome = ProtestOutcome.DirectOverturn;
            }

            const float protestDur = 3.25f;
            SoccerPlayerController protester = foul.offender;

            Vector3 toRef = _referee.transform.position - protester.transform.position;
            toRef.y = 0f;
            if (toRef.sqrMagnitude < 0.04f) toRef = Vector3.right;
            protester.transform.rotation = Quaternion.LookRotation(toRef.normalized, Vector3.up);

            _referee.BeginProtestArgumentPhase(protester.transform, issuedCard, protestDur);
            if (protester.visualRig != null)
                protester.visualRig.TriggerRefereeProtest(protestDur);

            if (_dynamicCam != null)
                _dynamicCam.BeginRefereeProtestCutscene(protester.transform, _referee.transform, protestDur);

            string contextTag;
            string playerLine;
            string refLine;

            if (foul.isHandball)
            {
                contextTag = "HANDBALL PROTEST  ·  핸들링 반칙 강력 항의";
                string[] hbLines =
                {
                    "\"어깨(소매 위쪽)에 맞았어요 심판님!! 팔 붙이고 있었는데 이게 무슨 핸들이에요?!\"",
                    "\"자연스러운 자세였잖아요 심판님!! 피할 수 없는 거리였어요, VAR 봐주세요!!\""
                };
                playerLine = hbLines[UnityEngine.Random.Range(0, hbLines.Length)];
            }
            else if (issuedCard == RefereeCardType.DirectRed || issuedCard == RefereeCardType.SecondYellowRed)
            {
                contextTag = "CONTROVERSIAL RED CARD  ·  퇴장 판정 격렬 항의";
                string[] redLines =
                {
                    "\"이게 레드카드라고요?! 공을 노린 거였어요, 너무 가혹합니다 심판님!!\"",
                    "\"퇴장이라니 말도 안 돼요!! 슬라이딩 각도 다시 봐주세요, VAR 확인해주세요!!\""
                };
                playerLine = redLines[UnityEngine.Random.Range(0, redLines.Length)];
            }
            else if (_fkSetPieceType == SetPieceType.PenaltyKick)
            {
                contextTag = "PENALTY PROTEST  ·  페널티킥 판정 강력 항의";
                string[] pkLines =
                {
                    "\"페널티킥이라니요?! 살짝 스친 것뿐인데 다이빙이에요 심판님!!\"",
                    "\"박스 안에서 공을 먼저 건드렸다고요!! 제발 VAR 한 번만 봐주세요!!\""
                };
                playerLine = pkLines[UnityEngine.Random.Range(0, pkLines.Length)];
            }
            else if (isControversialBorderline || foul.isBorderlineCall)
            {
                contextTag = "UNFAIR CALL?!  ·  억울한 판정 항의";
                string[] borderLines =
                {
                    "\"공 먼저 건드렸잖아요 심판님!! 이게 왜 파울이에요, 진짜 억울합니다!!\"",
                    "\"정당한 어깨 싸움이었는데 반칙이라니요?! 판정이 너무 불합리하잖아요!!\""
                };
                playerLine = borderLines[UnityEngine.Random.Range(0, borderLines.Length)];
            }
            else
            {
                contextTag = "HEATED PROTEST  ·  심판 판정 어필 현장";
                string[] generalLines =
                {
                    "\"심판님 지금 판정이 너무 편파적인 거 아닙니까?! 상대가 먼저 밀었어요!!\"",
                    "\"아니 이걸 카드까지 주시면 어떡해요!! 진짜 억울해 죽겠네!!\""
                };
                playerLine = generalLines[UnityEngine.Random.Range(0, generalLines.Length)];
            }

            if (outcome == ProtestOutcome.DirectOverturn)
            {
                bool wasRed = issuedCard == RefereeCardType.DirectRed || issuedCard == RefereeCardType.SecondYellowRed;
                refLine = wasRed
                    ? "\"잠시만요... 고의성은 없었군요! 반칙은 그대로지만 레드카드 퇴장은 취소하고 옐로카드로 감경합니다!\""
                    : "\"잠시만요... 카드까지는 과했군요! 반칙은 유지하되 옐로카드는 취소하겠습니다!\"";
            }
            else if (outcome == ProtestOutcome.GoToVarReview)
            {
                refLine = "\"잠깐... 카드 수위가 애매합니다. 직접 VAR 모니터로 다시 확인하겠습니다!\"";
            }
            else
            {
                refLine = (issuedCard == RefereeCardType.DirectRed || issuedCard == RefereeCardType.SecondYellowRed)
                    ? "\"명백한 위험 반칙입니다! 판정 번복 없습니다, 즉시 그라운드를 나가세요!\""
                    : "\"내 눈으로 똑똑히 봤습니다! 판정 번복 없습니다, 뒤로 물러서세요!\"";
            }

            SetCursorLocked(false);
            _ui.ShowProtestCutsceneDialogue(contextTag, offenderName, playerLine, isRefereeSpeaking: false);

            float elapsed = 0f;
            bool switchedToRef = false;
            while (elapsed < protestDur)
            {
                if (_state != MatchState.FoulSequence)
                    break;

                float dt = Time.deltaTime;
                elapsed += dt;
                if (protester.visualRig != null)
                    protester.visualRig.UpdateProceduralAnimation(Vector3.zero, false, dt);

                if (!switchedToRef && elapsed >= protestDur * 0.50f)
                {
                    switchedToRef = true;
                    if (outcome == ProtestOutcome.DirectOverturn)
                        _referee.BeginOverturnGesture(protester.transform, protestDur * 0.50f);
                    _ui.ShowProtestCutsceneDialogue(contextTag, "주심 (REFEREE)", refLine, isRefereeSpeaking: true);
                }

                if (elapsed >= 0.45f)
                {
                    Keyboard kb = Keyboard.current;
                    bool keySkip = kb != null && (kb.sKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame);
                    if (keySkip || _ui.ConsumeProtestSkipRequested())
                        break;
                }
                yield return null;
            }

            if (_dynamicCam != null)
                _dynamicCam.EndRefereeProtestCutscene();
            _ui.HideProtestCutsceneOverlay(restoreHud: true);
            onOutcomeDecided?.Invoke(outcome);
        }

        /// <summary>
        /// FIFA 경기 규칙 제12조 명백한 득점 기회 저지(DOGSO) 4대 요건 판별:
        /// 1) 골문까지 거리(<=32m) 2) 플레이의 일반적 방향(골문 향함) 3) 볼 통제 가능성 4) 골문 앞 남은 수비수 수(0명 = 1대1 찬스)
        /// </summary>
        private bool EvaluateFifaDogso(FoulEventArgs foul, int atkSign, float distToAttackingGoal, bool isPenaltyBoxFoul)
        {
            if (foul.offender == null) return false;
            if (foul.isHandball)
                return foul.isShotOnGoalBlocked;

            if (foul.victim == null) return false;
            if (!isPenaltyBoxFoul && (distToAttackingGoal > 32.0f || Mathf.Abs(foul.foulSpot.z) > 19.0f))
                return false;

            // 공격수가 골문 방향을 향해 전진 중인지 확인
            Vector3 victimFwd = foul.victim.transform.forward;
            if (victimFwd.x * atkSign < 0.15f)
                return false;

            // 가해자를 제외하고 피해자와 상대 골문 사이에 남아 있는 수비수 수 계산
            List<SoccerPlayerController> defendingSquad = atkSign > 0 ? _redOutfield : _blueOutfield;
            float victimAttackX = foul.victim.transform.position.x * atkSign;
            int defendersAhead = 0;
            for (int i = 0; i < defendingSquad.Count; i++)
            {
                SoccerPlayerController def = defendingSquad[i];
                if (def == null || def == foul.offender || def.IsSentOff || !def.gameObject.activeInHierarchy)
                    continue;
                float defX = def.transform.position.x * atkSign;
                float latDiff = Mathf.Abs(def.transform.position.z - foul.victim.transform.position.z);
                if (defX > victimAttackX - 1.2f && latDiff <= 12.5f)
                    defendersAhead++;
            }

            return defendersAhead == 0;
        }

        /// <summary>
        /// FIFA 경기 규칙 제12조 유망한 공격 저지(SPA) 판별:
        /// 공격 진영에서 골문 방향으로 돌파 중이며 전방 커버 수비수가 2명 이하인 찬스를 반칙으로 끊은 경우
        /// </summary>
        private bool EvaluateFifaSpa(FoulEventArgs foul, int atkSign, float distToAttackingGoal)
        {
            if (foul.offender == null) return false;
            float foulAttackX = foul.foulSpot.x * atkSign;
            if (foulAttackX < -4.0f || distToAttackingGoal > 56.0f)
                return false;

            List<SoccerPlayerController> defendingSquad = atkSign > 0 ? _redOutfield : _blueOutfield;
            int defendersBetween = 0;
            for (int i = 0; i < defendingSquad.Count; i++)
            {
                SoccerPlayerController def = defendingSquad[i];
                if (def == null || def == foul.offender || def.IsSentOff || !def.gameObject.activeInHierarchy)
                    continue;
                if (def.transform.position.x * atkSign > foulAttackX + 1.0f)
                    defendersBetween++;
            }

            return defendersBetween <= 2;
        }

        private void HandleFoulCommitted(FoulEventArgs foul)
        {
            if (_state != MatchState.Playing)
                return;

            // 골이 들어가는 동시에 반칙이 발생했거나 슈팅이 골문으로 빨려 들어가는 중이면 반칙으로 골을 취소하지 않고 득점(어드밴티지) 우선!
            if (IsBallScoringOrEnteringGoal(out int immediateGoalSign))
            {
                if (Mathf.Abs(_ball.transform.position.x) >= (ShotCalculator.PitchHalfLength - SoccerBall.BallRadius * 1.2f))
                {
                    HandleGoalTriggered(immediateGoalSign);
                }
                return;
            }

            _foulSetupCoroutine = StartCoroutine(FoulAndFreeKickSetupRoutine(foul));
        }

        private IEnumerator FoulAndFreeKickSetupRoutine(FoulEventArgs foul)
        {
            _state = MatchState.FoulSequence;
            SetAllOutfieldControls(false);
            _ui.UpdatePlayerWorldHud(_humanPlayer);

            string foulDesc = foul.isHandball
                ? (foul.isBorderlineCall ? "FIFA 핸들링 의심 반칙!! (소매 경계 접촉)" : "명백한 FIFA 핸들링 반칙!! (팔·손 접촉)")
                : (foul.isFromBehind
                    ? "위험한 백태클 반칙!!"
                    : (foul.isSlideTackle ? "거친 슬라이딩 태클 반칙!!" : "깊숙한 다리 걸기 반칙!!"));
            string offenderName = foul.offender != null && foul.offender.Profile != null
                ? foul.offender.Profile.playerName
                : "수비수";

            bool awardedToBlue = foul.victim != null
                ? foul.victim.attackingGoalSign > 0
                : (foul.offender != null && foul.offender.attackingGoalSign < 0);
            int atkSign = awardedToBlue ? 1 : -1;
            _fkGoalCenter = new Vector3(atkSign * ShotCalculator.PitchHalfLength, 0f, 0f);

            // 1. 페널티 박스 내부 반칙 판정 (FIFA 규격 105m x 68m 구장 기준: 골라인 앞 16.5m 이내 & 좌우 폭 20.16m 이내)
            bool isPenaltyBoxFoul = (foul.foulSpot.x * atkSign) >= (ShotCalculator.PitchHalfLength - 16.5f)
                && Mathf.Abs(foul.foulSpot.z) <= 20.16f;

            // 2. 반칙 발생 실제 좌표 산출 (터치라인/골라인 안쪽으로만 최소 여백 보정)
            float actualFkX = Mathf.Clamp(foul.foulSpot.x, -ShotCalculator.PitchHalfLength + 2.2f, ShotCalculator.PitchHalfLength - 2.2f);
            float actualFkZ = Mathf.Clamp(foul.foulSpot.z, -ShotCalculator.PitchHalfWidth + 2.2f, ShotCalculator.PitchHalfWidth - 2.2f);
            float distToAttackingGoal = Vector2.Distance(new Vector2(actualFkX, actualFkZ), new Vector2(_fkGoalCenter.x, _fkGoalCenter.z));

            if (isPenaltyBoxFoul)
            {
                _fkSetPieceType = SetPieceType.PenaltyKick;
            }
            else if (distToAttackingGoal > 32.5f)
            {
                // 골문까지 거리가 먼 지점(하프라인, 자기 진영, 중원 등 32.5m 초과)은 실제 축구 룰처럼 수비벽 없이 키커 1명이 공을 잡아놓고 동료에게 패스로 전개!
                _fkSetPieceType = SetPieceType.DistantPassKick;
            }
            else
            {
                _fkSetPieceType = SetPieceType.DirectFreeKick;
            }

            string awardSide;
            if (_fkSetPieceType == SetPieceType.PenaltyKick)
            {
                awardSide = awardedToBlue
                    ? "🚨 페널티 박스 내 반칙! 우리 팀 페널티킥(PK) 선언!!"
                    : "🚨 페널티 박스 내 반칙! 상대 팀 페널티킥(PK) 선언!!";
            }
            else if (_fkSetPieceType == SetPieceType.DistantPassKick)
            {
                awardSide = awardedToBlue
                    ? "우리 팀 프리킥 선언! (수비벽 없음 — 패스 빌드업 전개)"
                    : "상대 팀 프리킥 선언! (장거리 빌드업)";
            }
            else
            {
                awardSide = awardedToBlue ? "우리 팀 직접 프리킥 찬스!" : "상대 팀 직접 프리킥 선언!";
            }

            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            // === FIFA 경기 규칙 제12조(Laws of the Game, Law 12) 공식 징계 판정 엔진 ===
            // 1) DOGSO(명백한 득점 기회 저지) · SPA(유망한 공격 저지) 실시간 전술 상황 판별
            bool isDogso = EvaluateFifaDogso(foul, atkSign, distToAttackingGoal, isPenaltyBoxFoul);
            bool isSpa = !isDogso && EvaluateFifaSpa(foul, atkSign, distToAttackingGoal);

            RefereeCardType suggestedCard = RefereeCardType.None;
            string fifaRuleReason;

            if (foul.isHandball)
            {
                // FIFA Law 12.3 핸들링 규정:
                // - 골문 안으로 향하는 슛 차단 또는 명백한 득점 기회(DOGSO) 핸들링 -> 위치 무관(박스 안 포함) 다이렉트 레드카드!
                // - 유망한 공격(SPA) 차단 또는 고의적·비자연적 큰 팔 확장 핸들링 -> 옐로카드!
                // - 단순 비자연적 팔 위치 핸들링 -> 직접 프리킥/PK만 선언 (카드 없음!)
                if (foul.isShotOnGoalBlocked || isDogso)
                {
                    suggestedCard = RefereeCardType.DirectRed;
                    fifaRuleReason = "FIFA 제12조 득점 기회 핸들링 저지(DOGSO)";
                }
                else if (isSpa || (foul.isDeliberateHandball && foul.tackleSeverity >= 0.56f))
                {
                    suggestedCard = RefereeCardType.Yellow;
                    fifaRuleReason = "FIFA 제12조 유망한 공격 핸들링 차단(SPA)";
                }
                else
                {
                    suggestedCard = RefereeCardType.None;
                    fifaRuleReason = "FIFA 제12조 핸들링 반칙 (직접 프리킥/PK)";
                }
            }
            else if (foul.isExcessiveForce || (foul.isSlideTackle && foul.isFromBehind && foul.tackleSeverity >= 0.80f))
            {
                // FIFA Law 12.3 심각한 반칙 플레이 (Serious Foul Play / 과도한 힘) -> 위치 무관 다이렉트 레드카드!
                suggestedCard = RefereeCardType.DirectRed;
                fifaRuleReason = "FIFA 제12조 심각한 반칙 플레이(과도한 힘)";
            }
            else if (isDogso)
            {
                // FIFA Law 12.3 DOGSO + 이중 처벌 완화 규정(Double Jeopardy Rule):
                // - 페널티 박스 바깥 DOGSO -> 다이렉트 레드카드!
                // - 페널티 박스 안 DOGSO:
                //   * 공을 플레이하려는 정당한 시도가 있었음 -> 페널티킥 + 옐로카드(레드 감경!)
                //   * 공과 무관한 뒤태클/끌어당김 -> 페널티킥 + 다이렉트 레드카드!
                if (isPenaltyBoxFoul && foul.playedBallAttempt && !foul.isFromBehind)
                {
                    suggestedCard = RefereeCardType.Yellow;
                    fifaRuleReason = "FIFA 이중 처벌 완화(박스 내 볼 경합 DOGSO -> 경고 감경)";
                }
                else
                {
                    suggestedCard = RefereeCardType.DirectRed;
                    fifaRuleReason = "FIFA 제12조 명백한 득점 기회 저지(DOGSO)";
                }
            }
            else if ((foul.isSlideTackle && foul.tackleSeverity >= 0.48f)
                  || (foul.isFromBehind && foul.tackleSeverity >= 0.46f)
                  || foul.tackleSeverity >= 0.64f)
            {
                // FIFA Law 12.1 무모한 반칙 (Reckless) -> 옐로카드!
                suggestedCard = RefereeCardType.Yellow;
                fifaRuleReason = "FIFA 제12조 무모한 태클(Reckless)";
            }
            else if (isSpa)
            {
                // FIFA Law 12.3 유망한 공격 저지(SPA):
                // - 페널티 박스 안 + 공 플레이 시도가 있었다면 FIFA 규정상 카드 없음(PK만 선언)!
                // - 그 외(박스 바깥 또는 공과 무관한 반칙) -> 옐로카드!
                if (isPenaltyBoxFoul && foul.playedBallAttempt && !foul.isFromBehind)
                {
                    suggestedCard = RefereeCardType.None;
                    fifaRuleReason = "FIFA 박스 내 볼 경합 SPA (페널티킥 선언 · 카드 없음)";
                }
                else
                {
                    suggestedCard = RefereeCardType.Yellow;
                    fifaRuleReason = "FIFA 제12조 유망한 공격 저지(SPA)";
                }
            }
            else
            {
                // FIFA Law 12.1 부주의한 반칙 (Careless) -> 직접 프리킥/PK만 선언, 카드 없음!
                suggestedCard = RefereeCardType.None;
                fifaRuleReason = "FIFA 제12조 부주의한 반칙(Careless · 구두 주의)";
            }

            RefereeCardType issuedCard = RefereeCardType.None;
            int offenderJersey = (foul.offender != null && foul.offender.Profile != null) ? foul.offender.Profile.jerseyNumber : 0;
            if (foul.offender != null && suggestedCard != RefereeCardType.None)
            {
                List<SoccerPlayerController> offenderSquad = foul.offender.attackingGoalSign > 0 ? _blueOutfield : _redOutfield;
                int activeOutfieldCount = 0;
                for (int i = 0; i < offenderSquad.Count; i++)
                {
                    if (offenderSquad[i] != null && !offenderSquad[i].IsSentOff && offenderSquad[i].gameObject.activeInHierarchy)
                        activeOutfieldCount++;
                }
                // FIFA 제3조 1항: 팀당 최소 경기 인원 7명(필드 6명 + 골키퍼 1명) 미만으로 내려가지 않도록 보호
                bool allowSendOff = activeOutfieldCount > 6;
                issuedCard = foul.offender.ApplyRefereeCard(suggestedCard, allowSendOff);
            }

            string cardDetailNote = issuedCard switch
            {
                RefereeCardType.DirectRed => $"{fifaRuleReason}  ▶  다이렉트 레드카드 즉시 퇴장!!",
                RefereeCardType.SecondYellowRed => $"{fifaRuleReason}  ▶  경고 누적(2번째 옐로) 퇴장!!",
                RefereeCardType.Yellow => $"{fifaRuleReason}  ▶  옐로카드 경고! (다음 경고 시 퇴장)",
                _ => $"{fifaRuleReason}  ▶  주심 휘슬 판정"
            };

            float cardDisplayDur = issuedCard != RefereeCardType.None ? 1.65f : 1.15f;
            if (_referee != null)
                _referee.BeginCardSequence(foul.foulSpot, foul.offender, issuedCard, cardDisplayDur);

            _ui.ShowRefereeCardPopup(issuedCard, offenderName, offenderJersey, cardDetailNote, awardSide);

            // 반칙 직후 0.60초 동안은 태클 팔로우스루·넘어지는 실제 모션까지 리플레이 버퍼에 마저 기록!
            _recordPostFoulImpactFrames = true;
            float foulWaitElapsed = 0f;
            while (foulWaitElapsed < cardDisplayDur)
            {
                if (_state != MatchState.FoulSequence)
                {
                    _recordPostFoulImpactFrames = false;
                    _ui.HideRefereeCardPopup();
                    if (_referee != null) _referee.EndCardSequence();
                    yield break;
                }
                foulWaitElapsed += Time.deltaTime;
                if (foulWaitElapsed >= 0.60f)
                    _recordPostFoulImpactFrames = false;
                yield return null;
            }
            _recordPostFoulImpactFrames = false;

            if (_state != MatchState.FoulSequence)
            {
                _ui.HideRefereeCardPopup();
                if (_referee != null) _referee.EndCardSequence();
                yield break;
            }

            _ui.HideRefereeCardPopup();

            // ── 1) 반칙·핸들 직후 실제 포즈·실제 화면 그대로 슬로우모션 리플레이 재생 ([S] 키 누르면 즉시 스킵!) ──
            string replayLabel = foul.isHandball
                ? $"FIFA 핸들링 리플레이  ·  {offenderName} 팔·손 접촉 순간"
                : $"반칙 슬로우모션 리플레이  ·  {offenderName} ({foulDesc})";
            yield return StartCoroutine(PlayFoulSlowMotionReplayRoutine(foul, replayLabel));
            if (_state != MatchState.FoulSequence)
            {
                if (_referee != null) _referee.EndCardSequence();
                yield break;
            }

            // ── 2) 불합리/억울한 카드 판정(옐로/레드카드 · 핸들링 · 페널티킥) 시 항의 컷씬 + 카드 번복 / VAR 온필드 리뷰! ──
            bool cardOverturned = false;
            bool isControversialBorderline = foul.isBorderlineCall
                                          || foul.isHandball
                                          || (issuedCard == RefereeCardType.Yellow && !foul.isFromBehind && foul.tackleSeverity < 0.64f)
                                          || (issuedCard == RefereeCardType.None && _fkSetPieceType == SetPieceType.PenaltyKick);
            bool isMajorCall = issuedCard == RefereeCardType.DirectRed
                            || issuedCard == RefereeCardType.SecondYellowRed
                            || _fkSetPieceType == SetPieceType.PenaltyKick;
            float protestChance = (isControversialBorderline || isMajorCall)
                ? 0.68f
                : (issuedCard == RefereeCardType.Yellow ? 0.34f : 0.22f);
            bool cooldownReady = (Time.time - _lastProtestCutsceneTime) >= 15f;

            if (foul.offender != null && _referee != null && cooldownReady && UnityEngine.Random.value < protestChance)
            {
                _lastProtestCutsceneTime = Time.time;
                ProtestOutcome outcome = ProtestOutcome.Upheld;
                yield return StartCoroutine(PlayRefereeProtestCutsceneRoutine(
                    foul, issuedCard, offenderName, isControversialBorderline, o => outcome = o));

                if (_state != MatchState.FoulSequence)
                {
                    if (_dynamicCam != null) _dynamicCam.EndRefereeProtestCutscene();
                    _ui.HideProtestCutsceneOverlay(restoreHud: true);
                    _referee.EndCardSequence();
                    yield break;
                }

                // 카드가 발부된 경우에만 카드 번복 또는 VAR 리뷰로 카드 취소/감경 진행! (반칙 자체는 항상 확정!)
                if (issuedCard != RefereeCardType.None)
                {
                    if (outcome == ProtestOutcome.DirectOverturn)
                    {
                        cardOverturned = true;
                    }
                    else if (outcome == ProtestOutcome.GoToVarReview)
                    {
                        bool varOverturn = false;
                        yield return StartCoroutine(PlayVarOnFieldReviewRoutine(
                            foul, issuedCard, offenderName, ov => varOverturn = ov));
                        if (_state != MatchState.FoulSequence)
                        {
                            if (_referee != null) _referee.EndCardSequence();
                            yield break;
                        }
                        cardOverturned = varOverturn;
                    }
                }
            }

            if (_referee != null) _referee.EndCardSequence();

            // ── 3) 심판 항의 수용 / VAR 리뷰로 카드가 번복된 경우: 반칙(프리킥/PK)은 그대로 확정, 레드/옐로카드만 번복(취소/감경)! ──
            if (cardOverturned && foul.offender != null && issuedCard != RefereeCardType.None)
            {
                if (issuedCard == RefereeCardType.DirectRed)
                {
                    foul.offender.RevokeLastCard(RefereeCardType.DirectRed);
                    foul.offender.ApplyRefereeCard(RefereeCardType.Yellow, allowSendOff: false);
                    issuedCard = RefereeCardType.Yellow; // 퇴장 면제! 옐로카드로 감경!
                    _ui.ShowShotToast($"📺 [카드 판정 번복!!] {offenderName} 레드카드 취소 → 옐로카드 감경! (반칙·세트피스는 그대로 진행)", false);
                }
                else if (issuedCard == RefereeCardType.SecondYellowRed)
                {
                    foul.offender.RevokeLastCard(RefereeCardType.SecondYellowRed);
                    issuedCard = RefereeCardType.None; // 2번째 경고 취소 -> 퇴장 면제!
                    _ui.ShowShotToast($"📺 [카드 판정 번복!!] {offenderName} 경고 누적 퇴장 취소! (반칙·세트피스는 그대로 진행)", false);
                }
                else if (issuedCard == RefereeCardType.Yellow)
                {
                    foul.offender.RevokeLastCard(RefereeCardType.Yellow);
                    issuedCard = RefereeCardType.None; // 옐로카드 취소 -> 구두 주의!
                    _ui.ShowShotToast($"📺 [카드 판정 번복!!] {offenderName} 옐로카드 취소! (반칙·세트피스는 그대로 진행)", false);
                }
            }

            // 레드카드(즉시 퇴장 / 경고 누적 퇴장) 선수 실제 그라운드 퇴장 처리 + 조작 선수 자동 전환!
            if ((issuedCard == RefereeCardType.DirectRed || issuedCard == RefereeCardType.SecondYellowRed) && foul.offender != null)
            {
                SoccerPlayerController sentOff = foul.offender;
                sentOff.ExecuteSendOffRemoval();
                if (sentOff == _humanPlayer)
                {
                    SoccerPlayerController replacement = null;
                    for (int i = 0; i < _blueOutfield.Count; i++)
                    {
                        if (_blueOutfield[i] != null && !_blueOutfield[i].IsSentOff && _blueOutfield[i].gameObject.activeInHierarchy)
                        {
                            replacement = _blueOutfield[i];
                            break;
                        }
                    }
                    if (replacement != null)
                        SwitchControlledBluePlayer(replacement, showToast: false, force: true);
                }
                else if (sentOff == _aiPlayer)
                {
                    for (int i = 0; i < _redOutfield.Count; i++)
                    {
                        if (_redOutfield[i] != null && !_redOutfield[i].IsSentOff && _redOutfield[i].gameObject.activeInHierarchy)
                        {
                            _aiPlayer = _redOutfield[i];
                            break;
                        }
                    }
                }
                _ui.ShowShotToast($"🟥 {offenderName} 퇴장! 남은 시간 수적 열세(10 vs 11)로 진행됩니다!", true);
            }

            // 우리 팀이 얻은 세트피스는 현재 조작 중인 플레이어(1P)가 전담 키커로 직접 수행!
            _fkKicker = awardedToBlue ? _humanPlayer : _aiPlayer;
            _fkWallDefenders.Clear();

            // 수비벽(3-Man Wall)은 오직 골문 근처 직접 프리킥(DirectFreeKick)일 때만 세움! (페널티킥 & 장거리 프리킥은 수비벽 없음!)
            if (_fkSetPieceType == SetPieceType.DirectFreeKick)
            {
                if (awardedToBlue)
                {
                    for (int i = 0; i < _redDefenders.Count && _fkWallDefenders.Count < 3; i++)
                    {
                        if (_redDefenders[i] != null && !_redDefenders[i].IsSentOff && _redDefenders[i].gameObject.activeInHierarchy)
                            _fkWallDefenders.Add(_redDefenders[i]);
                    }
                }
                else
                {
                    // 상대 직접 프리킥 시 플레이어(1P)가 3인 수비벽 중앙에 서서 Space 점프 블로킹을 주도!
                    List<SoccerPlayerController> otherBlues = new List<SoccerPlayerController>(3);
                    for (int i = 0; i < _blueOutfield.Count; i++)
                    {
                        if (_blueOutfield[i] != null && _blueOutfield[i] != _humanPlayer)
                            otherBlues.Add(_blueOutfield[i]);
                    }

                    if (otherBlues.Count > 0) _fkWallDefenders.Add(otherBlues[0]);
                    _fkWallDefenders.Add(_humanPlayer);
                    if (otherBlues.Count > 1) _fkWallDefenders.Add(otherBlues[1]);
                }
            }

            _fkExecutingStrike = false;
            _fkIsCharging = false;
            _fkCharge01 = 0f;
            _fkCurveMode = false;
            _fkAiWaitTimer = _fkSetPieceType == SetPieceType.DistantPassKick ? 1.05f : 1.45f;

            // 세트피스 볼 위치 확정:
            // - 페널티킥(PK): FIFA 정규 11.0m 페널티 스팟 정중앙!
            // - 일반/장거리 프리킥: 반칙을 실제로 당한 바로 그 위치(actualFkX, actualFkZ)!
            float fkX;
            float fkZ;
            if (_fkSetPieceType == SetPieceType.PenaltyKick)
            {
                fkX = atkSign * (ShotCalculator.PitchHalfLength - 11.0f);
                fkZ = 0f;
            }
            else
            {
                fkX = actualFkX;
                fkZ = actualFkZ;
            }
            _fkBallPos = new Vector3(fkX, SoccerBall.BallRadius, fkZ);

            ResetAllOutfieldForKickoff();
            SetAllOutfieldControls(false);
            _playerKeeper.ResetPosition();
            _aiKeeper.ResetPosition();
            _ball.ResetAtPosition(_fkBallPos);

            Vector3 toGoal = (_fkGoalCenter - _fkBallPos);
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f) toGoal = Vector3.right * atkSign;
            toGoal.Normalize();
            Vector3 kickRight = Vector3.Cross(Vector3.up, toGoal).normalized;

            // 키커 스탠스 배치 (인간 키커는 공이 항상 정면 발 앞에 위치하도록 정후방 1.25m 정렬!)
            if (!_fkKicker.isAI)
            {
                _fkKicker.transform.position = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) - toGoal * 1.25f;
                _fkKicker.transform.rotation = Quaternion.LookRotation(toGoal);
            }
            else
            {
                float runupSide = (_fkKicker.Profile != null && _fkKicker.Profile.preferredFoot == PreferredFoot.Left) ? 0.45f : -0.45f;
                _fkKicker.transform.position = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) - toGoal * 1.85f + kickRight * runupSide;
                _fkKicker.transform.rotation = Quaternion.LookRotation(toGoal);
            }

            if (_fkSetPieceType == SetPieceType.PenaltyKick)
            {
                // [페널티킥(PK) 전술 배치]: 수비벽 없이 키커 vs 골키퍼 완벽 1대1 대결!
                // 나머지 모든 필드플레이어는 FIFA 규정에 따라 페널티 박스(16.5m) 및 페널티 아크(9.15m) 바깥 라인에 정렬!
                float outsideArcX = atkSign * (ShotCalculator.PitchHalfLength - 20.6f);
                float[] pkLateralSlots = { -16.5f, -13.0f, -9.5f, -6.2f, -3.0f, 3.0f, 6.2f, 9.5f, 13.0f, 16.5f };
                int slotIdx = 0;
                for (int i = 0; i < _allOutfield.Count; i++)
                {
                    SoccerPlayerController p = _allOutfield[i];
                    if (p == null || p == _fkKicker)
                        continue;

                    float zPos = pkLateralSlots[slotIdx % pkLateralSlots.Length];
                    float xPos = outsideArcX - atkSign * ((slotIdx / pkLateralSlots.Length) * 3.2f + (slotIdx % 2) * 0.85f);
                    p.transform.position = new Vector3(xPos, 0f, zPos);
                    p.transform.rotation = Quaternion.LookRotation(toGoal);
                    slotIdx++;
                }
            }
            else if (_fkSetPieceType == SetPieceType.DistantPassKick)
            {
                // [장거리 프리킥 전술 배치]: 수비벽 없음! 키커 한 명이 공을 잡아놓고 우리 팀 동료들에게 패스를 줄 수 있도록 오픈 패스 길 확보!
                int mateIdx = 0;
                int oppIdx = 0;
                for (int i = 0; i < _allOutfield.Count; i++)
                {
                    SoccerPlayerController p = _allOutfield[i];
                    if (p == null || p == _fkKicker)
                        continue;

                    if (p.attackingGoalSign == atkSign)
                    {
                        float xMate;
                        float zMate;
                        if (mateIdx == 0)
                        {
                            xMate = Mathf.Clamp(fkX + atkSign * 10.5f, -ShotCalculator.PitchHalfLength + 6f, ShotCalculator.PitchHalfLength - 11f);
                            zMate = Mathf.Clamp(Mathf.Lerp(fkZ, 0f, 0.45f), -ShotCalculator.PitchHalfWidth + 4f, ShotCalculator.PitchHalfWidth - 4f);
                        }
                        else if (mateIdx == 1)
                        {
                            xMate = Mathf.Clamp(fkX + atkSign * 7.8f, -ShotCalculator.PitchHalfLength + 6f, ShotCalculator.PitchHalfLength - 11f);
                            float leftZ = fkZ - 11.5f;
                            if (leftZ < -ShotCalculator.PitchHalfWidth + 4f) leftZ = fkZ + 17.5f;
                            zMate = Mathf.Clamp(leftZ, -ShotCalculator.PitchHalfWidth + 4f, ShotCalculator.PitchHalfWidth - 4f);
                        }
                        else if (mateIdx == 2)
                        {
                            xMate = Mathf.Clamp(fkX + atkSign * 8.5f, -ShotCalculator.PitchHalfLength + 6f, ShotCalculator.PitchHalfLength - 11f);
                            float rightZ = fkZ + 11.5f;
                            if (rightZ > ShotCalculator.PitchHalfWidth - 4f) rightZ = fkZ - 17.5f;
                            zMate = Mathf.Clamp(rightZ, -ShotCalculator.PitchHalfWidth + 4f, ShotCalculator.PitchHalfWidth - 4f);
                        }
                        else
                        {
                            FormationSlot slot = p.AssignedSlot;
                            xMate = Mathf.Clamp(fkX + atkSign * (slot.normDepthX * 26f + 6f), -ShotCalculator.PitchHalfLength + 7f, ShotCalculator.PitchHalfLength - 9f);
                            zMate = Mathf.Clamp(slot.normLaneZ * (ShotCalculator.PitchHalfWidth * 0.72f) * atkSign, -ShotCalculator.PitchHalfWidth + 4.5f, ShotCalculator.PitchHalfWidth - 4.5f);
                        }

                        p.transform.position = new Vector3(xMate, 0f, zMate);
                        Vector3 lookAtBall = _fkBallPos - p.transform.position;
                        lookAtBall.y = 0f;
                        p.transform.rotation = Quaternion.LookRotation(lookAtBall.sqrMagnitude > 0.01f ? lookAtBall.normalized : -toGoal);
                        mateIdx++;
                    }
                    else
                    {
                        // 상대 필드플레이어들: 수비벽을 세우지 않고 볼에서 최소 13.5m 이상 떨어진 수비 진영에 포진!
                        FormationSlot slot = p.AssignedSlot;
                        float xDef = Mathf.Clamp(fkX + atkSign * (14.5f + Mathf.Abs(slot.normDepthX) * 18f + (oppIdx % 3) * 2.2f), -ShotCalculator.PitchHalfLength + 7f, ShotCalculator.PitchHalfLength - 7f);
                        float zDef = Mathf.Clamp(slot.normLaneZ * (ShotCalculator.PitchHalfWidth * 0.70f) * (-atkSign), -ShotCalculator.PitchHalfWidth + 4.5f, ShotCalculator.PitchHalfWidth - 4.5f);
                        p.transform.position = new Vector3(xDef, 0f, zDef);
                        Vector3 lookAtBall = _fkBallPos - p.transform.position;
                        lookAtBall.y = 0f;
                        p.transform.rotation = Quaternion.LookRotation(lookAtBall.sqrMagnitude > 0.01f ? lookAtBall.normalized : -toGoal);
                        oppIdx++;
                    }
                }
            }
            else
            {
                // [근거리 직접 프리킥(DirectFreeKick) 전술 배치]: FIFA 정규 9.15m 거리에 3인 수비벽(3-Man Wall) 배치!
                Vector3 wallCenter = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) + toGoal * 9.15f;
                for (int i = 0; i < _fkWallDefenders.Count; i++)
                {
                    float lateralOffset = (i - 1) * 0.82f;
                    SoccerPlayerController wd = _fkWallDefenders[i];
                    wd.transform.position = wallCenter + kickRight * lateralOffset;
                    wd.transform.rotation = Quaternion.LookRotation(-toGoal);
                }

                // 수비벽/키커가 아닌 동료 및 상대 선수 전술 배치:
                float openSide = fkZ >= 0f ? -1f : 1f;
                int kickerMateIdx = 0;
                int otherSupportIdx = 0;
                for (int i = 0; i < _allOutfield.Count; i++)
                {
                    SoccerPlayerController p = _allOutfield[i];
                    if (p == _fkKicker || _fkWallDefenders.Contains(p))
                        continue;

                    if (p.attackingGoalSign == atkSign)
                    {
                        if (kickerMateIdx == 0)
                        {
                            float xShort = Mathf.Clamp(fkX + atkSign * 4.2f, -ShotCalculator.PitchHalfLength + 8f, ShotCalculator.PitchHalfLength - 11f);
                            float zShort = Mathf.Clamp(fkZ + openSide * 9.6f, -25f, 25f);
                            p.transform.position = new Vector3(xShort, 0f, zShort);
                            Vector3 lookBack = (_fkBallPos - p.transform.position);
                            lookBack.y = 0f;
                            p.transform.rotation = Quaternion.LookRotation(lookBack.sqrMagnitude > 0.01f ? lookBack.normalized : toGoal);
                        }
                        else if (kickerMateIdx <= 3)
                        {
                            float boxEdgeX = _fkGoalCenter.x - atkSign * (13.2f + (kickerMateIdx - 1) * 1.6f);
                            float boxZ = (kickerMateIdx - 2) * 6.2f;
                            p.transform.position = new Vector3(boxEdgeX, 0f, boxZ);
                            p.transform.rotation = Quaternion.LookRotation((_fkGoalCenter - p.transform.position).normalized);
                        }
                        else
                        {
                            FormationSlot slot = p.AssignedSlot;
                            float xSup = Mathf.Clamp(slot.normDepthX * (ShotCalculator.PitchHalfLength * 0.65f) * atkSign, -ShotCalculator.PitchHalfLength + 8f, ShotCalculator.PitchHalfLength - 16f);
                            float zSup = Mathf.Clamp(slot.normLaneZ * (ShotCalculator.PitchHalfWidth * 0.72f) * atkSign, -26f, 26f);
                            p.transform.position = new Vector3(xSup, 0f, zSup);
                            p.transform.rotation = Quaternion.LookRotation(toGoal);
                        }
                        kickerMateIdx++;
                    }
                    else
                    {
                        float sideSign = (otherSupportIdx % 2 == 0) ? -openSide : openSide;
                        float zSpot = Mathf.Clamp(fkZ * 0.3f + sideSign * (7.5f + (otherSupportIdx % 4) * 4.2f), -26f, 26f);
                        float xSpot = Mathf.Clamp(fkX + atkSign * (8.5f + (otherSupportIdx / 2) * 2.2f), -ShotCalculator.PitchHalfLength + 6f, ShotCalculator.PitchHalfLength - 6f);
                        p.transform.position = new Vector3(xSpot, 0f, zSpot);
                        p.transform.rotation = Quaternion.LookRotation(-toGoal);
                        otherSupportIdx++;
                    }
                }
            }

            _fkAimPoint = new Vector3(_fkGoalCenter.x, 1.55f, Mathf.Clamp(-fkZ * 0.16f, -2.3f, 2.3f));

            if (!_fkKicker.isAI)
            {
                float initialPitch = _fkSetPieceType == SetPieceType.DistantPassKick ? 12.5f : 16.5f;
                _humanPlayer.AlignFirstPersonToDirection(toGoal, initialPitch);
                if (_dynamicCam != null)
                    _dynamicCam.SetFreeKickCamera(true, _fkBallPos, Vector3.Lerp(_fkGoalCenter + Vector3.up * 1.25f, _fkAimPoint, 0.45f), humanIsKicker: true);
            }
            else
            {
                Vector3 humanLookDir = (_fkBallPos - _humanPlayer.transform.position);
                humanLookDir.y = 0f;
                if (humanLookDir.sqrMagnitude < 0.01f) humanLookDir = -toGoal;
                _humanPlayer.AlignFirstPersonToDirection(humanLookDir.normalized, 4.5f);
                if (_dynamicCam != null)
                    _dynamicCam.SetFreeKickCamera(true, _fkBallPos, _fkBallPos + Vector3.up * 0.90f, humanIsKicker: false);
            }

            UpdateActiveRedCursorPlayer();
            _ui.UpdateFifaCursorNameplates(_humanPlayer, _activeRedCursorPlayer, _ball);
            _ui.UpdateTacticalMinimap(_humanPlayer, _blueOutfield, _aiPlayer, _redDefenders, _playerKeeper, _aiKeeper, _ball, _activeRedCursorPlayer);
            _state = MatchState.FreeKick;
        }

        private void TriggerWallGroupJump()
        {
            for (int i = 0; i < _fkWallDefenders.Count; i++)
            {
                if (_fkWallDefenders[i] != null)
                    _fkWallDefenders[i].TriggerDefensiveWallJump();
            }
        }

        private void UpdateFreeKickMode(float dt)
        {
            if (_fkExecutingStrike || _fkKicker == null)
                return;

            // 프리킥/스로인 준비 중에는 공이 절대로 굴러가거나 떨어지지 않도록 세트피스 스팟(스로인은 두 손 사이)에 완벽 고정!
            if (_fkSetPieceType == SetPieceType.ThrowIn && _fkKicker != null)
            {
                _fkKicker.transform.position = _fkThrowInAnchorPos;
                if (_fkKicker.visualRig != null)
                    _fkBallPos = _fkKicker.visualRig.GetThrowInHandsWorldPosition();
            }
            if (_ball != null)
            {
                _ball.transform.position = _fkBallPos;
                if (_ball.Rb != null && !_ball.Rb.isKinematic)
                {
                    _ball.Rb.linearVelocity = Vector3.zero;
                    _ball.Rb.angularVelocity = Vector3.zero;
                }
            }

            UpdateActiveRedCursorPlayer();
            _ui.UpdateFifaCursorNameplates(_humanPlayer, _activeRedCursorPlayer, _ball);
            _ui.UpdateTacticalMinimap(_humanPlayer, _blueOutfield, _aiPlayer, _redDefenders, _playerKeeper, _aiKeeper, _ball, _activeRedCursorPlayer);

            if (!_fkKicker.isAI)
            {
                // 1. 1인칭 키커 360도 마우스 시선 회전 (동료를 바라보면 좌클릭 패스 가능! 슛 드래그 중에는 시점 고정해 커브 제스처 집중!)
                _fkKicker.UpdateFreeKickHumanLookAndAim(dt, lockLookForCurveDrag: _fkIsCharging);

                bool isPenalty = _fkSetPieceType == SetPieceType.PenaltyKick;
                bool isThrowIn = _fkSetPieceType == SetPieceType.ThrowIn;
                bool isCornerKick = _fkSetPieceType == SetPieceType.CornerKick;
                bool isGoalKick = _fkSetPieceType == SetPieceType.GoalKick;
                bool isDistantPass = _fkSetPieceType == SetPieceType.DistantPassKick || isThrowIn || isCornerKick || isGoalKick;

                // 중계 시점(Broadcast) 및 키보드 플레이어를 위해 스로인·코너킥·골킥·빌드업 프리킥 시 방향키로 자유롭게 조준 회전!
                if (isDistantPass)
                {
                    Vector2 setPieceAim = SoccerPlayerController.ReadMoveInput();
                    if (setPieceAim.sqrMagnitude > 0.04f)
                    {
                        Vector3 aimWorld = new Vector3(setPieceAim.x, 0f, setPieceAim.y).normalized;
                        if (isThrowIn)
                        {
                            float sideSignClamp = _fkBallPos.z >= 0f ? 1f : -1f;
                            if (aimWorld.z * (-sideSignClamp) < 0.16f)
                                aimWorld = new Vector3(aimWorld.x, 0f, -sideSignClamp * 0.35f).normalized;
                        }
                        Vector3 curFlat = Quaternion.Euler(0f, _fkKicker.FirstPersonYaw, 0f) * Vector3.forward;
                        Vector3 blended = Vector3.Slerp(curFlat, aimWorld, 1f - Mathf.Exp(-12f * dt)).normalized;
                        _fkKicker.AlignFirstPersonToDirection(blended, _fkKicker.FirstPersonEulerPitch);
                    }
                }

                // 시야를 어느 방향으로 돌리든 공(_fkBallPos)을 중심으로 키커가 스탠스를 회전하여 공이 항상 선수 정면(1.25m 앞)에 있도록 보장!
                Vector3 flatLook = Quaternion.Euler(0f, _fkKicker.FirstPersonYaw, 0f) * Vector3.forward;
                flatLook.y = 0f;
                if (flatLook.sqrMagnitude < 0.001f)
                    flatLook = Vector3.right * _fkKicker.attackingGoalSign;
                flatLook.Normalize();
                _fkKicker.transform.position = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) - flatLook * 1.25f;

                if (isThrowIn)
                {
                    // FIFA Law 15: 스로인은 키커가 터치라인 바깥 고정 위치에 두 발을 딛고 양손으로 공을 머리 위로 들어 조준!
                    _fkKicker.transform.position = _fkThrowInAnchorPos;
                    if (_fkKicker.visualRig != null)
                        _fkBallPos = _fkKicker.visualRig.GetThrowInHandsWorldPosition();
                    if (_ball != null) _ball.transform.position = _fkBallPos;
                }

                // 세트피스(코너킥/프리킥/스로인/골킥) 중 FIFA [Z] 선수 부르기: 호출된 동료가 실시간으로 달려와 짧은 패스 옵션 생성!
                if (_fkCalledShortMate != null && !_fkCalledShortMate.IsSentOff)
                {
                    Vector3 toSpot = _fkCalledShortSpot - _fkCalledShortMate.transform.position;
                    toSpot.y = 0f;
                    float distRem = toSpot.magnitude;
                    if (distRem > 0.35f)
                    {
                        Vector3 stepDir = toSpot / distRem;
                        float runSpd = 6.8f;
                        _fkCalledShortMate.transform.position += stepDir * Mathf.Min(distRem, runSpd * dt);
                        _fkCalledShortMate.transform.rotation = Quaternion.Slerp(
                            _fkCalledShortMate.transform.rotation,
                            Quaternion.LookRotation(stepDir, Vector3.up),
                            1f - Mathf.Exp(-14f * dt));
                        if (_fkCalledShortMate.visualRig != null)
                            _fkCalledShortMate.visualRig.UpdateProceduralAnimation(stepDir * runSpd, true, dt);
                    }
                    else
                    {
                        Vector3 faceKicker = _fkKicker.transform.position - _fkCalledShortMate.transform.position;
                        faceKicker.y = 0f;
                        if (faceKicker.sqrMagnitude > 0.01f)
                            _fkCalledShortMate.transform.rotation = Quaternion.Slerp(
                                _fkCalledShortMate.transform.rotation,
                                Quaternion.LookRotation(faceKicker.normalized, Vector3.up),
                                1f - Mathf.Exp(-12f * dt));
                    }
                }

                if (isDistantPass)
                {
                    // FIFA 세트피스 [Z] 선수 부르기 (코너킥 짧은 옵션 / 스로인 마중 / 프리킥·골킥 빌드업 옵션 호출!)
                    Keyboard kbSetPiece = Keyboard.current;
                    if (kbSetPiece != null && kbSetPiece.zKey.wasPressedThisFrame)
                    {
                        TriggerSetPieceCallShortTeammate();
                    }

                    // [장거리 프리킥 / 스로인 / 코너킥 / 골킥]: 방향키 또는 마우스로 동료를 조준해 즉시 패스·크로스·던지기 재개!
                    SoccerPlayerController passMate = (_fkKicker.CurrentAimTargetType == AimTargetType.Teammate && _fkKicker.CurrentAimTargetPlayer != null)
                        ? _fkKicker.CurrentAimTargetPlayer
                        : _fkKicker.FindBestPassTarget(_fkKicker.GetFirstPersonAimDirection(), preferForward: !isThrowIn);

                    if (_fkCalledShortMate != null && !_fkCalledShortMate.IsSentOff && (isCornerKick || isThrowIn || isGoalKick))
                    {
                        passMate = _fkCalledShortMate;
                    }

                    if (_dynamicCam != null)
                    {
                        Vector3 lookPt = passMate != null
                            ? passMate.transform.position + Vector3.up * 1.15f
                            : _fkBallPos + _fkKicker.GetFirstPersonAimDirection() * 14f;
                        _dynamicCam.SetFreeKickLookPoint(lookPt);
                    }

                    bool passKey = SoccerPlayerController.ReadPassPressedThisFrame() || SoccerPlayerController.ReadThroughPassWPressedThisFrame();
                    bool lobKey = SoccerPlayerController.ReadLobAPressedThisFrame();
                    bool shootKey = SoccerPlayerController.ReadShootPressedThisFrame();

                    if (isCornerKick && (lobKey || shootKey))
                    {
                        StartCoroutine(ExecuteFreeKickCrossSequence(passMate == _fkCalledShortMate ? null : passMate));
                        return;
                    }
                    if (isThrowIn && (passKey || lobKey || shootKey))
                    {
                        StartCoroutine(ExecuteThrowInSequence(passMate, isLongThrow: lobKey || shootKey));
                        return;
                    }
                    if (isGoalKick && (lobKey || shootKey))
                    {
                        StartCoroutine(ExecuteGoalKickLongSequence(passMate == _fkCalledShortMate ? null : passMate));
                        return;
                    }
                    if (passKey || shootKey)
                    {
                        StartCoroutine(ExecuteFreeKickPassSequence(passMate));
                        return;
                    }
                    if (lobKey)
                    {
                        bool holdQ = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.qKey.isPressed;
                        if (holdQ) StartCoroutine(ExecuteFreeKickCrossSequence(passMate));
                        else StartCoroutine(ExecuteFreeKickPassSequence(passMate));
                        return;
                    }

                    string setPieceBanner = isThrowIn
                        ? "<b>스로인 (FIFA Law 15)</b>  ·  방향키 조준 · <b>[Z] 선수 부르기</b> · <b>[S]/[W]</b> 스로인 · <b>[A]/[D]</b> 롱 스로인"
                        : (isCornerKick
                            ? "<b>코너킥 (FIFA Law 17)</b>  ·  <b>[A]/[D]</b> 페널티박스 크로스 · <b>[Z] 선수 부르기</b> · <b>[S]/[W]</b> 짧은 코너"
                            : (isGoalKick
                                ? "<b>골킥 (FIFA Law 16)</b>  ·  <b>[Z] 선수 부르기</b> · <b>[S]/[W]</b> 짧은 패스 · <b>[A]/[D]</b> 전방 롱킥"
                                : null));
                    string setPieceModeLbl = isThrowIn
                        ? "{MATE}에게 스로인 [S] / 롱스로인 [A] / 부르기 [Z]"
                        : (isCornerKick
                            ? "{MATE}에게 짧은코너 [S] / 박스크로스 [A] / 부르기 [Z]"
                            : (isGoalKick
                                ? "{MATE}에게 골킥 패스 [S] / 롱킥 [A] / 부르기 [Z]"
                                : null));

                    _ui.UpdatePlayerWorldHud(_humanPlayer);
                    _ui.UpdateFreeKickHud(
                        true,
                        true,
                        _fkAimPoint,
                        0f,
                        false,
                        _fkKicker,
                        isPenaltyKick: false,
                        isDistantPassKick: true,
                        suggestedPassMate: passMate,
                        customBannerText: setPieceBanner,
                        customModeLabel: setPieceModeLbl);
                    return;
                }

                if (!_fkIsCharging)
                {
                    // 시선이 골문 쪽을 향할 때 1인칭 조준선이 가리키는 골문 지점으로 프리킥/페널티킥 타겟 자동 동기화
                    Vector3 eye = _fkKicker.GetFirstPersonEyePosition();
                    Vector3 aimDir = _fkKicker.GetFirstPersonAimDirection();
                    if (aimDir.x * _fkKicker.attackingGoalSign > 0.15f)
                    {
                        float tPlane = (_fkGoalCenter.x - eye.x) / aimDir.x;
                        if (tPlane > 1f && tPlane < 95f)
                        {
                            Vector3 hitGoal = eye + aimDir * tPlane;
                            if (Mathf.Abs(hitGoal.z) <= ShotCalculator.GoalHalfWidth + 3.2f)
                            {
                                _fkAimPoint.z = Mathf.Lerp(_fkAimPoint.z, Mathf.Clamp(hitGoal.z, -ShotCalculator.GoalHalfWidth + 0.20f, ShotCalculator.GoalHalfWidth - 0.20f), 1f - Mathf.Exp(-18f * dt));
                                _fkAimPoint.y = Mathf.Lerp(_fkAimPoint.y, Mathf.Clamp(hitGoal.y, 0.32f, ShotCalculator.GoalHeight - 0.14f), 1f - Mathf.Exp(-18f * dt));
                            }
                        }
                    }
                }

                // WASD로도 골문 타겟 미세 조준 지원
                Vector2 aimMove = SoccerPlayerController.ReadMoveInput();
                Camera cam = Camera.main;
                Vector3 camRight = cam != null ? cam.transform.right : new Vector3(0f, 0f, -1f);
                camRight.y = 0f;
                if (camRight.sqrMagnitude < 0.001f) camRight = new Vector3(0f, 0f, -1f);
                camRight.Normalize();

                _fkAimPoint += camRight * (aimMove.x * 4.8f * dt);
                _fkAimPoint.y += aimMove.y * 2.6f * dt;
                _fkAimPoint.x = _fkGoalCenter.x;
                _fkAimPoint.z = Mathf.Clamp(_fkAimPoint.z, -ShotCalculator.GoalHalfWidth + 0.20f, ShotCalculator.GoalHalfWidth - 0.20f);
                _fkAimPoint.y = Mathf.Clamp(_fkAimPoint.y, 0.32f, ShotCalculator.GoalHeight - 0.14f);

                if (_dynamicCam != null)
                    _dynamicCam.SetFreeKickLookPoint(Vector3.Lerp(_fkGoalCenter + Vector3.up * 1.20f, _fkAimPoint, 0.45f));

                bool holdZ = SoccerPlayerController.ReadHoldZ();

                // 직접 프리킥일 때 마우스 우클릭: 기본 [우클릭]은 동료에게 땅볼 패스! ([Q + 우클릭] 조합 시 페널티 박스 크로스!)
                if (!isPenalty && SoccerPlayerController.ReadPassPressedThisFrame() && !_fkIsCharging)
                {
                    SoccerPlayerController aimedMate = _fkKicker.CurrentAimTargetType == AimTargetType.Teammate
                        ? _fkKicker.CurrentAimTargetPlayer
                        : null;
                    bool holdQ = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.qKey.isPressed;
                    if (holdQ)
                    {
                        StartCoroutine(ExecuteFreeKickCrossSequence(aimedMate));
                    }
                    else
                    {
                        StartCoroutine(ExecuteFreeKickPassSequence(aimedMate));
                    }
                    return;
                }

                // 마우스 좌클릭: (직접 프리킥 시 동료 조준이면 패스), 그 외에는 직접 슈팅 & 포켓몬고 드래그 감아차기 차징 시작!
                if (SoccerPlayerController.ReadShootPressedThisFrame() && !_fkIsCharging)
                {
                    if (!isPenalty && _fkKicker.CurrentAimTargetType == AimTargetType.Teammate && _fkKicker.CurrentAimTargetPlayer != null)
                    {
                        StartCoroutine(ExecuteFreeKickPassSequence(_fkKicker.CurrentAimTargetPlayer));
                        return;
                    }

                    _fkIsCharging = true;
                    _fkCharge01 = 0.14f;
                    _fkCurveMode = holdZ;
                    _fkKicker.BeginExternalCurveDragTracking();
                }

                if (_fkIsCharging)
                {
                    _fkKicker.UpdateExternalCurveDragTracking(dt);
                    float liveBias = _fkKicker.DragCurveBias;
                    _fkCurveMode = holdZ || Mathf.Abs(liveBias) >= 0.70f;

                    if (SoccerPlayerController.ReadShootHeld())
                    {
                        _fkCharge01 = Mathf.Clamp01(_fkCharge01 + dt / 0.68f);
                        if (_fkCharge01 >= 1.0f)
                        {
                            float finalBias = _fkKicker.EndExternalCurveDragTracking();
                            bool useCurve = holdZ || Mathf.Abs(finalBias) >= 0.70f;
                            StartCoroutine(ExecuteFreeKickStrikeSequence(_fkAimPoint, useCurve, _fkCharge01, finalBias));
                            return;
                        }
                    }

                    if (SoccerPlayerController.ReadShootReleasedThisFrame())
                    {
                        float finalBias = _fkKicker.EndExternalCurveDragTracking();
                        bool useCurve = holdZ || Mathf.Abs(finalBias) >= 0.70f;
                        float finalCharge = Mathf.Abs(finalBias) >= 0.70f
                            ? Mathf.Max(0.68f, _fkCharge01)
                            : Mathf.Max(0.35f, _fkCharge01);
                        StartCoroutine(ExecuteFreeKickStrikeSequence(_fkAimPoint, useCurve, finalCharge, finalBias));
                        return;
                    }
                }

                _ui.UpdatePlayerWorldHud(_humanPlayer);
                _ui.UpdateFreeKickHud(
                    true,
                    true,
                    _fkAimPoint,
                    _fkIsCharging ? _fkCharge01 : 0f,
                    _fkIsCharging ? _fkCurveMode : holdZ,
                    _fkKicker,
                    isPenaltyKick: isPenalty,
                    isDistantPassKick: false,
                    suggestedPassMate: null);
            }
            else
            {
                bool isPenalty = _fkSetPieceType == SetPieceType.PenaltyKick;
                bool isThrowIn = _fkSetPieceType == SetPieceType.ThrowIn;
                bool isCornerKick = _fkSetPieceType == SetPieceType.CornerKick;
                bool isGoalKick = _fkSetPieceType == SetPieceType.GoalKick;
                bool isDistantPass = _fkSetPieceType == SetPieceType.DistantPassKick || isThrowIn || isCornerKick || isGoalKick;

                string aiSetPieceBanner = isThrowIn
                    ? "<b>상대 팀 스로인 (FIFA Law 15)</b>  ·  상대 팀이 터치라인에서 경기를 재개합니다"
                    : (isCornerKick
                        ? "<b>상대 팀 코너킥 (FIFA Law 17)</b>  ·  박스 안 수비와 공중볼 경합에 대비하세요"
                        : (isGoalKick
                            ? "<b>상대 팀 골킥 (FIFA Law 16)</b>  ·  상대 팀이 골킥으로 빌드업을 재개합니다"
                            : null));

                _ui.UpdatePlayerWorldHud(_humanPlayer);
                _ui.UpdateFreeKickHud(
                    true,
                    false,
                    Vector3.zero,
                    0f,
                    false,
                    null,
                    isPenaltyKick: isPenalty,
                    isDistantPassKick: isDistantPass,
                    customBannerText: aiSetPieceBanner);

                if (_fkWallDefenders.Count > 0 && SoccerPlayerController.ReadJumpOrDashSpacePressedThisFrame())
                {
                    TriggerWallGroupJump();
                }

                _fkAiWaitTimer -= dt;
                if (_fkAiWaitTimer <= 0f)
                {
                    if (isThrowIn)
                    {
                        StartCoroutine(ExecuteThrowInSequence(null, isLongThrow: Random.value < 0.30f));
                    }
                    else if (isCornerKick)
                    {
                        StartCoroutine(ExecuteFreeKickCrossSequence(null));
                    }
                    else if (isGoalKick)
                    {
                        if (Random.value < 0.55f)
                            StartCoroutine(ExecuteGoalKickLongSequence(null));
                        else
                            StartCoroutine(ExecuteFreeKickPassSequence(null));
                    }
                    else if (isDistantPass)
                    {
                        // AI 장거리 프리킥: 수비벽 없이 동료에게 빌드업 패스로 전개!
                        StartCoroutine(ExecuteFreeKickPassSequence(null));
                    }
                    else
                    {
                        float targetZ = (Random.value < 0.5f ? -1f : 1f) * Random.Range(2.10f, 3.25f);
                        float targetY = Random.Range(1.40f, 2.15f);
                        bool aiCurve = _fkKicker.Profile != null && _fkKicker.Profile.curve >= 76 && Random.value < 0.68f;
                        float aiCharge = Random.Range(0.58f, 0.85f);
                        StartCoroutine(ExecuteFreeKickStrikeSequence(new Vector3(_fkGoalCenter.x, targetY, targetZ), aiCurve, aiCharge, 0f));
                    }
                }
            }
        }

        private IEnumerator ExecuteFreeKickStrikeSequence(Vector3 aimPoint, bool isCurve, float charge01, float customCurveBias = 0f)
        {
            _fkExecutingStrike = true;
            _fkIsCharging = false;
            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            Vector3 toGoal = (_fkGoalCenter - _fkBallPos);
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f) toGoal = Vector3.right * _fkKicker.attackingGoalSign;
            toGoal.Normalize();

            Vector3 startKickerPos = _fkKicker.transform.position;
            Vector3 runDir = new Vector3(_fkBallPos.x - startKickerPos.x, 0f, _fkBallPos.z - startKickerPos.z);
            if (runDir.sqrMagnitude < 0.001f) runDir = toGoal;
            runDir.Normalize();
            // 도움닫기 시 공보다 앞으로 넘어가지 않도록 공 뒤쪽 0.90m 지점에서 정확히 타격!
            Vector3 strikeKickerPos = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) - runDir * 0.90f;

            float runDuration = 0.20f;
            float elapsed = 0f;
            while (elapsed < runDuration)
            {
                float stepDt = Time.deltaTime;
                elapsed += stepDt;
                float t = Mathf.Clamp01(elapsed / runDuration);
                if (_ball != null)
                    _ball.transform.position = _fkBallPos;
                _fkKicker.transform.position = Vector3.Lerp(startKickerPos, strikeKickerPos, t);
                if (_fkKicker.visualRig != null)
                    _fkKicker.visualRig.UpdateProceduralAnimation(runDir * 6.5f, false, stepDt);

                if (_fkKicker.isAI && SoccerPlayerController.ReadJumpOrDashSpacePressedThisFrame())
                {
                    TriggerWallGroupJump();
                }

                yield return null;
            }

            if (_ball != null)
            {
                _ball.SetKeeperHoldLock(false);
                _ball.ClearOutOfPlayLatch();
                _ball.transform.position = _fkBallPos;
            }

            for (int i = 0; i < _fkWallDefenders.Count; i++)
            {
                SoccerPlayerController wd = _fkWallDefenders[i];
                if (wd == null) continue;
                if (!_fkKicker.isAI && Random.value < 0.72f)
                    wd.TriggerDefensiveWallJump();
                wd.ActivateWallBlockCheck(0.65f);
            }

            _state = MatchState.Playing;
            _fkExecutingStrike = false;
            _outOfPlayGraceTimer = 0.85f;

            _fkKicker.ExecuteFreeKickStrike(aimPoint, isCurve, charge01, customCurveBias);

            yield return new WaitForSeconds(0.28f);

            if (_state == MatchState.Playing)
            {
                if (_dynamicCam != null)
                    _dynamicCam.SetFreeKickCamera(false);
                SetAllOutfieldControls(true);
            }
        }

        private IEnumerator ExecuteFreeKickPassSequence(SoccerPlayerController explicitReceiver = null)
        {
            _fkExecutingStrike = true;
            _fkIsCharging = false;
            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            SoccerPlayerController kicker = _fkKicker;
            Vector3 searchDir = kicker.isAI
                ? (Vector3.right * kicker.attackingGoalSign)
                : kicker.GetFirstPersonAimDirection();
            SoccerPlayerController receiver = explicitReceiver != null
                ? explicitReceiver
                : kicker.FindBestPassTarget(searchDir, preferForward: true);

            if (receiver == null)
            {
                for (int i = 0; i < _allOutfield.Count; i++)
                {
                    SoccerPlayerController candidate = _allOutfield[i];
                    if (candidate != null && candidate != kicker && !candidate.IsSentOff && candidate.attackingGoalSign == kicker.attackingGoalSign)
                    {
                        receiver = candidate;
                        break;
                    }
                }
            }

            Vector3 startPos = kicker.transform.position;
            Vector3 runDir = new Vector3(_fkBallPos.x - startPos.x, 0f, _fkBallPos.z - startPos.z);
            if (runDir.sqrMagnitude < 0.001f) runDir = Vector3.right * kicker.attackingGoalSign;
            runDir.Normalize();
            Vector3 strikePos = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) - runDir * 0.88f;

            float runDuration = 0.14f;
            float elapsed = 0f;
            while (elapsed < runDuration)
            {
                elapsed += Time.deltaTime;
                if (_ball != null)
                    _ball.transform.position = _fkBallPos;
                kicker.transform.position = Vector3.Lerp(startPos, strikePos, Mathf.Clamp01(elapsed / runDuration));
                yield return null;
            }

            if (_ball != null)
            {
                _ball.SetKeeperHoldLock(false);
                _ball.ClearOutOfPlayLatch();
                _ball.transform.position = _fkBallPos;
            }

            _state = MatchState.Playing;
            _fkExecutingStrike = false;
            _outOfPlayGraceTimer = 1.25f;

            if (_dynamicCam != null)
                _dynamicCam.SetFreeKickCamera(false);

            // 먼저 공을 정면에서 정확히 패스 발사 (공이 받는 선수의 발에 닿는 순간 자동으로 조작 전환!)
            if (receiver != null)
            {
                string rName = receiver.Profile != null ? receiver.Profile.playerName : "동료 선수";
                kicker.ExecuteGroundPass(receiver, isThroughPass: false);
                if (!kicker.isAI)
                {
                    _ui.ShowShotToast($"🎯 세트피스 패스! {rName} 선수에게 연결", false);
                }
            }

            SetAllOutfieldControls(true);
        }

        private IEnumerator ExecuteGoalKickLongSequence(SoccerPlayerController explicitReceiver = null)
        {
            _fkExecutingStrike = true;
            _fkIsCharging = false;
            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            SoccerPlayerController kicker = _fkKicker;
            int atkSign = kicker.attackingGoalSign;
            List<SoccerPlayerController> kickerTeam = atkSign > 0 ? _blueOutfield : _redOutfield;

            Vector3 aimDir = kicker.isAI
                ? new Vector3(atkSign, 0f, Random.Range(-0.28f, 0.28f)).normalized
                : kicker.GetFirstPersonAimDirection();
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.01f || aimDir.x * atkSign < 0.15f)
                aimDir = new Vector3(atkSign, 0f, aimDir.z * 0.4f).normalized;
            else
                aimDir.Normalize();

            SoccerPlayerController targetMate = explicitReceiver;
            if (targetMate == null || targetMate == kicker)
            {
                float bestScore = -999f;
                for (int i = 0; i < kickerTeam.Count; i++)
                {
                    SoccerPlayerController m = kickerTeam[i];
                    if (m == null || m == kicker || m.IsSentOff) continue;
                    float dist = Vector2.Distance(
                        new Vector2(m.transform.position.x, m.transform.position.z),
                        new Vector2(_fkBallPos.x, _fkBallPos.z));
                    if (dist < 22f || dist > 62f) continue;
                    Vector3 toM = new Vector3(m.transform.position.x - _fkBallPos.x, 0f, m.transform.position.z - _fkBallPos.z).normalized;
                    float align = Vector3.Dot(toM, aimDir);
                    float score = align * 20f + (m.transform.position.x * atkSign) * 0.25f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        targetMate = m;
                    }
                }
            }

            Vector3 startPos = kicker.transform.position;
            Vector3 runDir = new Vector3(_fkBallPos.x - startPos.x, 0f, _fkBallPos.z - startPos.z);
            if (runDir.sqrMagnitude < 0.001f) runDir = Vector3.right * atkSign;
            runDir.Normalize();
            Vector3 strikePos = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) - runDir * 0.90f;

            float runDuration = 0.18f;
            float elapsed = 0f;
            while (elapsed < runDuration)
            {
                float stepDt = Time.deltaTime;
                elapsed += stepDt;
                if (_ball != null)
                    _ball.transform.position = _fkBallPos;
                kicker.transform.position = Vector3.Lerp(startPos, strikePos, Mathf.Clamp01(elapsed / runDuration));
                if (kicker.visualRig != null)
                    kicker.visualRig.UpdateProceduralAnimation(runDir * 6.0f, false, stepDt);
                yield return null;
            }

            Vector3 landingPos;
            if (targetMate != null && targetMate != kicker)
            {
                landingPos = new Vector3(
                    Mathf.Clamp(targetMate.transform.position.x + atkSign * 5.0f, -ShotCalculator.PitchHalfLength + 8f, ShotCalculator.PitchHalfLength - 8f),
                    1.15f,
                    Mathf.Clamp(targetMate.transform.position.z, -ShotCalculator.PitchHalfWidth + 4.5f, ShotCalculator.PitchHalfWidth - 4.5f));
            }
            else
            {
                landingPos = _fkBallPos + aimDir * 46.0f;
                landingPos.x = Mathf.Clamp(landingPos.x, -ShotCalculator.PitchHalfLength + 10f, ShotCalculator.PitchHalfLength - 10f);
                landingPos.z = Mathf.Clamp(landingPos.z, -ShotCalculator.PitchHalfWidth + 5f, ShotCalculator.PitchHalfWidth - 5f);
                landingPos.y = 1.15f;
            }

            _state = MatchState.Playing;
            _fkExecutingStrike = false;
            _outOfPlayGraceTimer = 1.25f;

            if (_dynamicCam != null)
                _dynamicCam.SetFreeKickCamera(false);

            if (_ball != null)
            {
                _ball.SetKeeperHoldLock(false);
                _ball.ClearOutOfPlayLatch();
                _ball.transform.position = _fkBallPos;
                _ball.ReleaseFromOwner(kicker, 0.50f);

                float planarDist = Vector2.Distance(new Vector2(_fkBallPos.x, _fkBallPos.z), new Vector2(landingPos.x, landingPos.z));
                float flightTime = Mathf.Clamp(planarDist / 22.5f, 1.05f, 2.05f);
                Vector3 kickVel = ShotCalculator.ComputeDampedBallisticVelocity(_ball, _fkBallPos, landingPos, flightTime);
                if (kickVel.magnitude > 34.5f) kickVel = kickVel.normalized * 34.5f;

                if (kicker.visualRig != null)
                {
                    PreferredFoot pf = kicker.Profile != null ? kicker.Profile.preferredFoot : PreferredFoot.Right;
                    kicker.visualRig.TriggerNormalKick(pf, false);
                }

                if (_ball.Rb != null)
                {
                    _ball.Rb.position = _fkBallPos;
                    _ball.Rb.linearVelocity = kickVel;
                    _ball.Rb.angularVelocity = Vector3.Cross(Vector3.up, kickVel.normalized) * 18f;
                }
                _ball.NotifyExternalTeamTouch(atkSign);

                if (targetMate != null && targetMate != kicker)
                {
                    targetMate.NotifyIncomingGroundPass(
                        kicker,
                        flightTime + 0.85f,
                        autoSwitchOnTouch: !kicker.isAI && targetMate.attackingGoalSign == atkSign,
                        isThroughPass: false);
                }
            }

            SetAllOutfieldControls(true);
        }

        private IEnumerator ExecuteThrowInSequence(SoccerPlayerController explicitReceiver, bool isLongThrow)
        {
            _fkExecutingStrike = true;
            _fkIsCharging = false;
            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            SoccerPlayerController kicker = _fkKicker;
            float sideSign = _fkBallPos.z >= 0f ? 1f : -1f;
            Vector3 inwardDir = new Vector3(0f, 0f, -sideSign);
            Vector3 aimDir = kicker.isAI ? inwardDir : kicker.GetFirstPersonAimDirection();
            if (aimDir.z * (-sideSign) < 0.16f)
                aimDir = (aimDir + inwardDir * 1.25f).normalized;

            SoccerPlayerController receiver = explicitReceiver != null
                ? explicitReceiver
                : kicker.FindBestPassTarget(aimDir, preferForward: false);

            // FIFA Law 15: 터치라인 위/밖에서 머리 위로 양손 스로인, 공은 경기장 안쪽으로 정확히 진입!
            Vector3 throwOrigin = new Vector3(kicker.transform.position.x, 1.72f, sideSign * (ShotCalculator.PitchHalfWidth + 0.30f));
            Vector3 targetPos;
            if (receiver != null && receiver != kicker)
            {
                targetPos = new Vector3(
                    Mathf.Clamp(receiver.transform.position.x, -ShotCalculator.PitchHalfLength + 2.5f, ShotCalculator.PitchHalfLength - 2.5f),
                    0.55f,
                    Mathf.Clamp(receiver.transform.position.z, -ShotCalculator.PitchHalfWidth + 2.4f, ShotCalculator.PitchHalfWidth - 2.4f));
            }
            else
            {
                float throwDist = isLongThrow ? 19.0f : 11.5f;
                targetPos = throwOrigin + aimDir * throwDist;
                targetPos.x = Mathf.Clamp(targetPos.x, -ShotCalculator.PitchHalfLength + 3.0f, ShotCalculator.PitchHalfLength - 3.0f);
                targetPos.z = Mathf.Clamp(targetPos.z, -ShotCalculator.PitchHalfWidth + 3.2f, ShotCalculator.PitchHalfWidth - 3.2f);
                targetPos.y = 0.55f;
            }

            Vector3 flatThrowDir = new Vector3(targetPos.x - throwOrigin.x, 0f, targetPos.z - throwOrigin.z);
            if (flatThrowDir.sqrMagnitude > 0.01f)
                kicker.transform.rotation = Quaternion.LookRotation(flatThrowDir.normalized, Vector3.up);

            // FIFA Law 15 양손 오버헤드 스로인 투척 모션 구동 (머리 뒤 와인드업 -> 머리 위 전방 채찍 투척 순간까지 두 손 사이에 공 밀착!)
            float throwAnimDur = isLongThrow ? 0.54f : 0.46f;
            float releaseTime = throwAnimDur * 0.48f;
            if (kicker.visualRig != null)
                kicker.visualRig.TriggerThrowInThrow(throwAnimDur);

            float throwElapsed = 0f;
            while (throwElapsed < releaseTime)
            {
                throwElapsed += Time.deltaTime;
                kicker.transform.position = _fkThrowInAnchorPos;
                if (kicker.visualRig != null && _ball != null)
                {
                    Vector3 handPos = kicker.visualRig.GetThrowInHandsWorldPosition();
                    _ball.transform.position = handPos;
                }
                yield return null;
            }

            // 정확히 양손이 이마 위로 뻗어 공을 놓는 릴리즈 시점의 실제 두 손 위치에서 공 발사!
            if (kicker.visualRig != null)
                throwOrigin = kicker.visualRig.GetThrowInHandsWorldPosition();

            _state = MatchState.Playing;
            _fkExecutingStrike = false;
            _outOfPlayGraceTimer = 1.35f;

            if (_dynamicCam != null)
                _dynamicCam.SetFreeKickCamera(false);

            if (_ball != null)
            {
                _ball.SetKeeperHoldLock(false);
                _ball.ClearOutOfPlayLatch();
                _ball.transform.position = throwOrigin;
                // FIFA Law 15: 스로인 던진 선수는 다른 선수가 터치하기 전까지 재터치 불가!
                _ball.ReleaseFromOwner(kicker, 0.85f);

                float planarDist = Vector2.Distance(new Vector2(throwOrigin.x, throwOrigin.z), new Vector2(targetPos.x, targetPos.z));
                float flightTime = Mathf.Clamp(planarDist / (isLongThrow ? 16.5f : 13.5f), 0.42f, 1.25f);
                Vector3 throwVel = ShotCalculator.ComputeDampedBallisticVelocity(_ball, throwOrigin, targetPos, flightTime);
                if (throwVel.magnitude > 24.5f) throwVel = throwVel.normalized * 24.5f;
                if (_ball.Rb != null)
                {
                    _ball.Rb.position = throwOrigin;
                    _ball.Rb.linearVelocity = throwVel;
                    _ball.Rb.angularVelocity = Vector3.zero;
                }
                _ball.NotifyExternalTeamTouch(kicker.attackingGoalSign);

                if (receiver != null && receiver != kicker)
                {
                    receiver.NotifyIncomingGroundPass(
                        kicker,
                        flightTime + 0.95f,
                        autoSwitchOnTouch: !kicker.isAI && receiver.attackingGoalSign == kicker.attackingGoalSign,
                        isThroughPass: false);
                }
            }

            SetAllOutfieldControls(true);
            if (!kicker.isAI)
            {
                string rName = (receiver != null && receiver.Profile != null) ? receiver.Profile.playerName : "경기장 안쪽";
                _ui.ShowShotToast($"🤾 스로인 재개! {rName} 방향으로 던졌습니다!", false);
            }
        }

        private bool CheckOutOfPlayAndAwardSetPiece()
        {
            if (_ball == null || _state != MatchState.Playing) return false;
            if (_outOfPlayGraceTimer > 0f)
            {
                _outOfPlayGraceTimer -= Time.deltaTime;
                _ball.ClearOutOfPlayLatch();
                return false;
            }
            if (_ball.IsHeldByGoalkeeper || _ball.IsLockedForCinematic)
                return false;

            // FIFA Law 9: 물리 스텝 중 외곽선 통과가 이미 래치되었다면 그 정확한 이탈 지점을 사용, 아니면 현재 공 위치 검사!
            Vector3 bp = _ball.HasCrossedOutOfPlayLine ? _ball.LastOutOfPlayCrossingPos : _ball.transform.position;
            float touchOutZ = ShotCalculator.PitchHalfWidth + SoccerBall.BallRadius;   // 34.0 + 0.19 = 34.19m (공 전체 완전 이탈)
            float goalOutX = ShotCalculator.PitchHalfLength + SoccerBall.BallRadius;   // 52.5 + 0.19 = 52.69m (공 전체 완전 이탈)

            // 실제 FIFA 골문 내부(골포스트 안쪽 & 크로스바 아래)로 들어간 공은 GoalTrigger 득점 판정에 위임
            bool strictInGoalOpening = Mathf.Abs(bp.z) < (ShotCalculator.GoalHalfWidth - 0.04f)
                                    && bp.y < (ShotCalculator.GoalHeight - 0.04f);

            float touchOvershoot = Mathf.Abs(bp.z) - touchOutZ;
            float goalOvershoot = !strictInGoalOpening ? (Mathf.Abs(bp.x) - goalOutX) : -999f;

            if (touchOvershoot < 0f && goalOvershoot < 0f)
                return false;

            _ball.ClearOutOfPlayLatch();

            int lastTouchTeam = _ball.CurrentOwner != null
                ? _ball.CurrentOwner.attackingGoalSign
                : (_ball.LastTouchTeamSign != 0
                    ? _ball.LastTouchTeamSign
                    : (_ball.LastTouchPlayer != null ? _ball.LastTouchPlayer.attackingGoalSign : 1));

            // 1) FIFA Law 15: 터치라인 완전 이탈 (코너 대각선 이탈 시 터치라인 쪽 이탈이 먼저였으면 스로인!)
            if (touchOvershoot >= 0f && touchOvershoot >= goalOvershoot)
            {
                bool awardedToBlue = lastTouchTeam < 0;
                Vector3 spot = new Vector3(
                    Mathf.Clamp(bp.x, -ShotCalculator.PitchHalfLength + 1.0f, ShotCalculator.PitchHalfLength - 1.0f),
                    0f,
                    Mathf.Sign(bp.z) * (ShotCalculator.PitchHalfWidth + 0.55f));
                StartCoroutine(OutOfPlayRestartRoutine(SetPieceType.ThrowIn, spot, awardedToBlue));
                return true;
            }

            // 2) FIFA Law 16 / 17: 골라인 완전 이탈 (골문 바깥 — 크로스바 위, 포스트 옆, 옆그물/윗그물 바깥 포함!)
            if (goalOvershoot >= 0f)
            {
                int outEndSign = bp.x >= 0f ? 1 : -1; // +1 = 레드 수비 골라인, -1 = 블루 수비 골라인
                int defendingTeamAtkSign = -outEndSign;
                bool lastTouchWasDefender = lastTouchTeam == defendingTeamAtkSign;

                if (lastTouchWasDefender)
                {
                    // FIFA Law 17: 수비 팀(골키퍼 선방/굴절 포함)이 마지막 터치 -> 공격 팀 코너킥!
                    bool awardedToBlue = outEndSign > 0;
                    float cornerZ = (bp.z >= 0f ? 1f : -1f) * (ShotCalculator.PitchHalfWidth - 0.55f);
                    Vector3 spot = new Vector3(outEndSign * (ShotCalculator.PitchHalfLength - 0.55f), 0f, cornerZ);
                    StartCoroutine(OutOfPlayRestartRoutine(SetPieceType.CornerKick, spot, awardedToBlue));
                    return true;
                }
                else
                {
                    // FIFA Law 16: 공격 팀이 마지막 터치 -> 수비 팀 골킥! (6야드 골 에어리어 내부)
                    bool awardedToBlue = defendingTeamAtkSign > 0;
                    Vector3 spot = new Vector3(
                        outEndSign * (ShotCalculator.PitchHalfLength - 5.2f),
                        0f,
                        Mathf.Clamp(bp.z, -5.5f, 5.5f));
                    StartCoroutine(OutOfPlayRestartRoutine(SetPieceType.GoalKick, spot, awardedToBlue));
                    return true;
                }
            }

            return false;
        }

        private IEnumerator OutOfPlayRestartRoutine(SetPieceType setPieceType, Vector3 spot, bool awardedToBlue)
        {
            _state = MatchState.FoulSequence;
            SetAllOutfieldControls(false);
            if (_ball != null)
            {
                _ball.ClearOutOfPlayLatch();
                _ball.SetOwner(null);
                if (_ball.Rb != null && !_ball.Rb.isKinematic)
                {
                    _ball.Rb.linearVelocity *= 0.2f;
                    _ball.Rb.angularVelocity = Vector3.zero;
                }
            }

            string teamLabel = awardedToBlue ? "우리 팀" : "상대 팀";
            string banner = setPieceType switch
            {
                SetPieceType.ThrowIn => $"🤾 스로인! ({teamLabel} — [S]/[W]/[A] 키로 던지기)",
                SetPieceType.CornerKick => $"🚩 코너킥! ({teamLabel} — [A]/[D] 박스 크로스 · [S] 짧은 패스)",
                SetPieceType.GoalKick => $"🥅 골킥! ({teamLabel} — [S] 짧은 패스 · [A]/[D] 롱킥)",
                _ => $"세트피스 재개 ({teamLabel})"
            };
            _ui.ShowShotToast(banner, false);

            yield return new WaitForSeconds(0.55f);
            if (_state != MatchState.FoulSequence)
                yield break;

            SetupOutOfPlaySetPiece(setPieceType, spot, awardedToBlue);
        }

        private void SetupOutOfPlaySetPiece(SetPieceType setPieceType, Vector3 spot, bool awardedToBlue)
        {
            _fkSetPieceType = setPieceType;
            _fkWallDefenders.Clear();
            _fkIsCharging = false;
            _fkCharge01 = 0f;
            _fkCurveMode = false;
            _fkExecutingStrike = false;
            _fkAiWaitTimer = 0.95f;

            int atkSign = awardedToBlue ? 1 : -1;
            _fkGoalCenter = new Vector3(atkSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            List<SoccerPlayerController> attackTeam = awardedToBlue ? _blueOutfield : _redOutfield;
            List<SoccerPlayerController> defendTeam = awardedToBlue ? _redOutfield : _blueOutfield;

            // 가장 가까운 아군을 키커(스로인/코너/골킥 담당)로 선정
            SoccerPlayerController kicker = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < attackTeam.Count; i++)
            {
                SoccerPlayerController cand = attackTeam[i];
                if (cand == null || cand.IsSentOff) continue;
                float d = Vector2.Distance(new Vector2(cand.transform.position.x, cand.transform.position.z), new Vector2(spot.x, spot.z));
                if (d < bestDist) { bestDist = d; kicker = cand; }
            }
            if (kicker == null && attackTeam.Count > 0) kicker = attackTeam[0];
            _fkKicker = kicker;

            if (setPieceType == SetPieceType.ThrowIn)
            {
                float sideSign = spot.z >= 0f ? 1f : -1f;
                Vector3 kickerPos = new Vector3(spot.x, 0f, sideSign * (ShotCalculator.PitchHalfWidth + 0.72f));
                _fkThrowInAnchorPos = kickerPos;
                Vector3 inwardDir = new Vector3(0f, 0f, -sideSign);

                if (kicker != null)
                {
                    kicker.ResetStateForKickoff();
                    kicker.transform.position = kickerPos;
                    kicker.transform.rotation = Quaternion.LookRotation(inwardDir, Vector3.up);
                    if (kicker.visualRig != null)
                    {
                        // 양손으로 공을 머리 위로 높이 들어올린 FIFA 스로인 자세 즉시 적용!
                        kicker.visualRig.SetThrowInHolding(true);
                        kicker.visualRig.UpdateProceduralAnimation(Vector3.zero, false, 0.25f);
                        _fkBallPos = kicker.visualRig.GetThrowInHandsWorldPosition();
                    }
                    else
                    {
                        _fkBallPos = new Vector3(spot.x, 1.78f, sideSign * (ShotCalculator.PitchHalfWidth + 0.50f));
                    }
                }
                else
                {
                    _fkBallPos = new Vector3(spot.x, 1.78f, sideSign * (ShotCalculator.PitchHalfWidth + 0.50f));
                }

                // 동료 3명을 스로인 받을 수 있도록 라인 안쪽 6~17m 지점으로 마중 배치
                int mateIdx = 0;
                for (int i = 0; i < attackTeam.Count; i++)
                {
                    SoccerPlayerController m = attackTeam[i];
                    if (m == null || m == kicker || m.IsSentOff) continue;
                    m.ResetStateForKickoff();
                    Vector3 mPos;
                    if (mateIdx == 0)
                        mPos = new Vector3(Mathf.Clamp(spot.x + atkSign * 6.5f, -47f, 47f), 0f, sideSign * (ShotCalculator.PitchHalfWidth - 6.0f));
                    else if (mateIdx == 1)
                        mPos = new Vector3(Mathf.Clamp(spot.x - atkSign * 5.5f, -47f, 47f), 0f, sideSign * (ShotCalculator.PitchHalfWidth - 7.5f));
                    else if (mateIdx == 2)
                        mPos = new Vector3(Mathf.Clamp(spot.x + atkSign * 14.5f, -47f, 47f), 0f, sideSign * (ShotCalculator.PitchHalfWidth - 11.5f));
                    else
                    {
                        FormationSlot sl = m.AssignedSlot;
                        mPos = new Vector3(
                            Mathf.Clamp(sl.normDepthX * 34f * atkSign + spot.x * 0.25f, -46f, 46f),
                            0f,
                            Mathf.Clamp(sl.normLaneZ * 22f * atkSign, -28f, 28f));
                    }
                    m.transform.position = mPos;
                    m.transform.rotation = Quaternion.LookRotation((kickerPos - mPos).normalized, Vector3.up);
                    mateIdx++;
                }

                for (int i = 0; i < defendTeam.Count; i++)
                {
                    SoccerPlayerController d = defendTeam[i];
                    if (d == null || d.IsSentOff) continue;
                    d.ResetStateForKickoff();
                    FormationSlot sl = d.AssignedSlot;
                    Vector3 dPos = new Vector3(
                        Mathf.Clamp(sl.normDepthX * 34f * (-atkSign) + spot.x * 0.25f, -46f, 46f),
                        0f,
                        Mathf.Clamp(sl.normLaneZ * 22f * (-atkSign), -26f, 26f));
                    // FIFA Law 15: 상대 선수는 스로인 지점에서 최소 2m 이상 이격! (여유 확보 4.5m)
                    if (Vector2.Distance(new Vector2(dPos.x, dPos.z), new Vector2(spot.x, spot.z)) < 4.5f)
                        dPos.z -= sideSign * 5.0f;
                    d.transform.position = dPos;
                    d.transform.rotation = Quaternion.LookRotation((spot - dPos).normalized, Vector3.up);
                }
            }
            else if (setPieceType == SetPieceType.CornerKick)
            {
                _fkBallPos = new Vector3(spot.x, SoccerBall.BallRadius, spot.z);
                Vector3 toBox = (new Vector3(atkSign * (ShotCalculator.PitchHalfLength - 10.5f), 0f, 0f) - spot);
                toBox.y = 0f;
                Vector3 kickDir = toBox.sqrMagnitude > 0.01f ? toBox.normalized : new Vector3(-atkSign, 0f, -Mathf.Sign(spot.z)).normalized;

                if (kicker != null)
                {
                    kicker.ResetStateForKickoff();
                    kicker.transform.position = spot - kickDir * 1.15f;
                    kicker.transform.rotation = Quaternion.LookRotation(kickDir, Vector3.up);
                }

                // 공격수들을 페널티 박스 중앙 헤더 포인트에 집결!
                int attIdx = 0;
                for (int i = 0; i < attackTeam.Count; i++)
                {
                    SoccerPlayerController m = attackTeam[i];
                    if (m == null || m == kicker || m.IsSentOff) continue;
                    m.ResetStateForKickoff();
                    Vector3 mPos;
                    if (attIdx < 4)
                    {
                        float bx = atkSign * (ShotCalculator.PitchHalfLength - (8.5f + (attIdx % 2) * 3.4f));
                        float bz = (attIdx - 1.5f) * 3.8f;
                        mPos = new Vector3(bx, 0f, bz);
                    }
                    else if (attIdx == 4)
                    {
                        // 짧은 코너킥 옵션 동료
                        mPos = new Vector3(spot.x - atkSign * 6.5f, 0f, spot.z - Mathf.Sign(spot.z) * 4.5f);
                    }
                    else
                    {
                        mPos = new Vector3(atkSign * (ShotCalculator.PitchHalfLength - 22.0f - (attIdx - 5) * 4.0f), 0f, (attIdx % 2 == 0 ? 1f : -1f) * 8.5f);
                    }
                    m.transform.position = mPos;
                    m.transform.rotation = Quaternion.LookRotation((_fkGoalCenter - mPos).normalized, Vector3.up);
                    attIdx++;
                }

                for (int i = 0; i < defendTeam.Count; i++)
                {
                    SoccerPlayerController d = defendTeam[i];
                    if (d == null || d.IsSentOff) continue;
                    d.ResetStateForKickoff();
                    float dx = atkSign * (ShotCalculator.PitchHalfLength - (6.2f + (i % 3) * 3.2f));
                    float dz = ((i % 5) - 2f) * 3.8f;
                    Vector3 dPos = new Vector3(dx, 0f, dz);
                    // FIFA Law 17: 상대 수비수는 코너 아크로부터 최소 9.15m 이상 이격!
                    Vector2 fromCorner = new Vector2(dPos.x - spot.x, dPos.z - spot.z);
                    if (fromCorner.magnitude < 9.5f)
                    {
                        Vector2 pushDir = fromCorner.sqrMagnitude > 0.01f ? fromCorner.normalized : new Vector2(-atkSign, -Mathf.Sign(spot.z)).normalized;
                        dPos.x = spot.x + pushDir.x * 9.5f;
                        dPos.z = spot.z + pushDir.y * 9.5f;
                    }
                    d.transform.position = dPos;
                    d.transform.rotation = Quaternion.LookRotation((spot - dPos).normalized, Vector3.up);
                }
            }
            else
            {
                // FIFA Law 16 골킥 (Goal Kick): 6야드 박스 안에 공을 두고 수비 빌드업 대형 배치!
                _fkBallPos = new Vector3(spot.x, SoccerBall.BallRadius, spot.z);
                Vector3 kickDir = Vector3.right * atkSign;
                if (kicker != null)
                {
                    kicker.ResetStateForKickoff();
                    kicker.transform.position = spot - kickDir * 1.25f;
                    kicker.transform.rotation = Quaternion.LookRotation(kickDir, Vector3.up);
                }

                for (int i = 0; i < attackTeam.Count; i++)
                {
                    SoccerPlayerController m = attackTeam[i];
                    if (m == null || m == kicker || m.IsSentOff) continue;
                    m.ResetStateForKickoff();
                    FormationSlot sl = m.AssignedSlot;
                    Vector3 mPos = new Vector3(
                        Mathf.Clamp(sl.normDepthX * 36f * atkSign + atkSign * 6.0f, -44f, 44f),
                        0f,
                        Mathf.Clamp(sl.normLaneZ * 26f * atkSign, -29f, 29f));
                    m.transform.position = mPos;
                    m.transform.rotation = Quaternion.LookRotation(kickDir, Vector3.up);
                }

                float ownBoxEdgeLimit = ShotCalculator.PitchHalfLength - 18.5f; // 16.5m 페널티박스 완전 바깥 (여유 2m)
                for (int i = 0; i < defendTeam.Count; i++)
                {
                    SoccerPlayerController d = defendTeam[i];
                    if (d == null || d.IsSentOff) continue;
                    d.ResetStateForKickoff();
                    FormationSlot sl = d.AssignedSlot;
                    // FIFA Law 16: 골킥 시 모든 상대 선수는 우리 팀 페널티 박스 바깥에 위치!
                    float rawX = sl.normDepthX * 32f * (-atkSign);
                    float safeOutBoxX = (rawX * (-atkSign)) > ownBoxEdgeLimit
                        ? (-atkSign) * ownBoxEdgeLimit
                        : rawX;
                    Vector3 dPos = new Vector3(safeOutBoxX, 0f, Mathf.Clamp(sl.normLaneZ * 24f * (-atkSign), -26f, 26f));
                    d.transform.position = dPos;
                    d.transform.rotation = Quaternion.LookRotation((spot - dPos).normalized, Vector3.up);
                }
            }

            if (_playerKeeper != null) _playerKeeper.ResetPosition();
            if (_aiKeeper != null) _aiKeeper.ResetPosition();

            if (_ball != null)
            {
                // 세트피스 대기 중 공이 중력으로 떨어지거나(스로인 y=1.68m) 굴러가지 않도록 키네마틱 고정!
                _ball.SetKeeperHoldLock(true, heldInHands: false);
                _ball.ClearOutOfPlayLatch();
                _ball.transform.position = _fkBallPos;
                if (_ball.Rb != null)
                {
                    _ball.Rb.position = _fkBallPos;
                }
            }

            _fkCalledShortMate = null;
            bool isCornerCam = setPieceType == SetPieceType.CornerKick;

            if (awardedToBlue && kicker != null)
            {
                SwitchControlledBluePlayer(kicker, showToast: false, force: true);
                Vector3 initLook = setPieceType == SetPieceType.ThrowIn
                    ? new Vector3(0f, 0f, spot.z >= 0f ? -1f : 1f)
                    : (setPieceType == SetPieceType.CornerKick ? (_fkGoalCenter - _fkBallPos).normalized : Vector3.right * atkSign);
                kicker.AlignFirstPersonToDirection(initLook, 12f);
                SetCursorLocked(false);
                if (_dynamicCam != null)
                    _dynamicCam.SetFreeKickCamera(true, _fkBallPos, _fkBallPos + initLook * 14f, humanIsKicker: true, isCornerKick: isCornerCam);
            }
            else
            {
                SetCursorLocked(false);
                if (_dynamicCam != null)
                    _dynamicCam.SetFreeKickCamera(true, _fkBallPos, _fkBallPos + Vector3.up * 0.90f, humanIsKicker: false, isCornerKick: isCornerCam);
            }

            UpdateActiveRedCursorPlayer();
            _ui.UpdateFifaCursorNameplates(_humanPlayer, _activeRedCursorPlayer, _ball);
            _ui.UpdateTacticalMinimap(_humanPlayer, _blueOutfield, _aiPlayer, _redDefenders, _playerKeeper, _aiKeeper, _ball, _activeRedCursorPlayer);
            _state = MatchState.FreeKick;
        }

        private IEnumerator ExecuteFreeKickCrossSequence(SoccerPlayerController explicitRunner = null)
        {
            _fkExecutingStrike = true;
            _fkIsCharging = false;
            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            SoccerPlayerController kicker = _fkKicker;
            List<SoccerPlayerController> kickerTeam = kicker.attackingGoalSign > 0 ? _blueOutfield : _redOutfield;

            // 페널티 박스로 가장 빠르게 침투할 아군 러너 선정 (조준한 동료 우선, 없으면 박스 앞 대기 중인 동료 선정!)
            SoccerPlayerController runner = explicitRunner;
            if (runner == null || runner == kicker || runner.attackingGoalSign != kicker.attackingGoalSign)
            {
                runner = null;
                float bestDist = float.MaxValue;
                Vector2 boxSpotXZ = new Vector2(_fkGoalCenter.x - kicker.attackingGoalSign * 10.0f, 0f);
                for (int i = 0; i < kickerTeam.Count; i++)
                {
                    SoccerPlayerController mate = kickerTeam[i];
                    if (mate == null || mate == kicker || mate.IsSentOff) continue;
                    float d = Vector2.Distance(new Vector2(mate.transform.position.x, mate.transform.position.z), boxSpotXZ);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        runner = mate;
                    }
                }
            }

            Vector3 startPos = kicker.transform.position;
            Vector3 toBall = new Vector3(_fkBallPos.x - startPos.x, 0f, _fkBallPos.z - startPos.z);
            if (toBall.sqrMagnitude < 0.01f) toBall = Vector3.right * kicker.attackingGoalSign;
            toBall.Normalize();
            Vector3 strikePos = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) - toBall * 0.88f;

            float runDuration = 0.16f;
            float elapsed = 0f;
            while (elapsed < runDuration)
            {
                float stepDt = Time.deltaTime;
                elapsed += stepDt;
                if (_ball != null)
                    _ball.transform.position = _fkBallPos;
                kicker.transform.position = Vector3.Lerp(startPos, strikePos, Mathf.Clamp01(elapsed / runDuration));
                if (kicker.visualRig != null)
                    kicker.visualRig.UpdateProceduralAnimation(toBall * 6.0f, false, stepDt);
                yield return null;
            }

            if (_ball != null)
            {
                _ball.SetKeeperHoldLock(false);
                _ball.ClearOutOfPlayLatch();
                _ball.transform.position = _fkBallPos;
            }

            // 즉시 인플레이로 전환하고 물리 기반 크로스 발사 + AI 동료 박스 침투 & 다이빙 파워 헤딩 연결!
            _state = MatchState.Playing;
            _fkExecutingStrike = false;
            _outOfPlayGraceTimer = 1.25f;

            if (_dynamicCam != null)
            {
                _dynamicCam.SetFreeKickCamera(false);
                _dynamicCam.TriggerCrossWideCamera(_fkBallPos, kicker.attackingGoalSign, 2.75f);
            }

            kicker.ExecuteOpenPlayCross(runner, forceBoxCross: true);
            SetAllOutfieldControls(true);

            if (runner != null && !kicker.isAI)
            {
                string rName = runner.Profile != null ? runner.Profile.playerName : "동료 선수";
                _ui.ShowShotToast($"🚀 세트피스 크로스! {rName} 박스 침투 헤딩 찬스!! ([C] 누르면 직접 공중 슈팅 전환!)", false);
            }
        }

        private void HandleGoalTriggered(int goalSideSign)
        {
            // 갓 핸드 필살 선방 중이거나 골키퍼가 공을 품에 안아 캐치/드리블 조작 중인 상태에서는 실점을 판정하지 않음!
            if (goalSideSign < 0 && _playerKeeper != null && (_playerKeeper.IsPerformingGodHand || _playerKeeper.IsHoldingBall))
                return;
            if (goalSideSign > 0 && _aiKeeper != null && (_aiKeeper.IsPerformingGodHand || _aiKeeper.IsHoldingBall))
                return;

            // 인플레이(Playing) 중이거나, 슛 직후 동시에 반칙 판정(FoulSequence)이 났을 때도 골이 들어가면 반칙을 취소하고 골을 인정!
            if (_state != MatchState.Playing && _state != MatchState.FoulSequence)
                return;

            if (_foulSetupCoroutine != null)
            {
                StopCoroutine(_foulSetupCoroutine);
                _foulSetupCoroutine = null;
            }

            StartCoroutine(GoalScoredSequence(goalSideSign));
        }

        private IEnumerator GoalScoredSequence(int goalSideSign)
        {
            _state = MatchState.GoalCelebration;
            SetAllOutfieldControls(false);
            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            bool playerScored = goalSideSign > 0; // +1은 오른쪽 레드 골대 -> 블루(플레이어) 팀 득점!
            if (playerScored)
                _playerScore++;
            else
                _aiScore++;

            _lastConcededIsPlayer = !playerScored;
            _ui.UpdateScoreAndTimer(_playerScore, _aiScore, _remainingTime);

            ShotMetadata lastShot = _ball.LastShot;
            SoccerPlayerController dribbleOwner = _ball.CurrentOwner;
            SoccerPlayerController scorer = (dribbleOwner != null && (dribbleOwner.attackingGoalSign > 0) == playerScored)
                ? dribbleOwner
                : ((lastShot.shooter != null && (lastShot.shooter.attackingGoalSign > 0) == playerScored)
                    ? lastShot.shooter
                    : ((_ball.LastTouchPlayer != null && (_ball.LastTouchPlayer.attackingGoalSign > 0) == playerScored)
                        ? _ball.LastTouchPlayer
                        : (playerScored ? _humanPlayer : _aiPlayer)));
            _ball.SetOwner(null);

            bool wasAcrobatic = lastShot.shotType == ShotType.OverheadKick
                || lastShot.shotType == ShotType.AcrobaticVolley
                || lastShot.shotType == ShotType.CloneShot
                || lastShot.shotType == ShotType.FireTornado;

            Time.timeScale = 0.35f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            if (_dynamicCam != null)
            {
                _dynamicCam.TriggerImpactShake(0.68f, 0.42f);
                _dynamicCam.TriggerGoalCelebrationFocus(scorer.transform, 3.1f);
            }

            List<SoccerPlayerController> celebratingTeam = playerScored ? _blueOutfield : _redOutfield;
            for (int i = 0; i < celebratingTeam.Count; i++)
            {
                celebratingTeam[i].PlayGoalCelebration(isScorer: celebratingTeam[i] == scorer);
            }

            if (scorer != null && scorer.Profile != null && _ui != null)
            {
                _ui.ShowShotToast($"⚽ #{scorer.Profile.jerseyNumber} {scorer.Profile.playerName} 득점!  [고유 세레머니: {scorer.Profile.celebrationNameKor}]", false);
            }

            Vector3 goalCenter = new Vector3(goalSideSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Color teamColor = scorer.Profile != null ? scorer.Profile.jerseyPrimaryColor : Color.yellow;
            if (GoalCelebrationManager.Instance != null)
            {
                GoalCelebrationManager.Instance.PlayGoalSpectacle(goalCenter, teamColor, wasAcrobatic);
            }

            _ui.HideGoalCelebrationBanner();

            yield return new WaitForSecondsRealtime(0.75f);
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = 0.02f;

            yield return new WaitForSecondsRealtime(2.35f);

            _ui.HideGoalCelebrationBanner();

            if (_remainingTime <= 0f)
            {
                FinishMatch();
                yield break;
            }

            // 점수상 지고 있는 사람이 아니라, 방금 골을 먹힌 팀(_lastConcededIsPlayer)에게 100% 킥오프 볼 소유권 지급!
            // 킥오프 대기 상태로 전환하여, 선수가 중앙에서 동료에게 패스를 줘야 경기가 재개됨!
            bool concededTeamIsPlayer = DetermineKickoffPlayerGetsBall();
            string kickoffHint = concededTeamIsPlayer
                ? "⚽ [킥오프 대기] [S] 패스 키로 우리 팀 동료에게 패스하면 경기가 재개됩니다!"
                : "⚽ [상대 킥오프] 실점한 상대 팀이 중앙에서 패스로 경기를 재개합니다...";
            EnterKickoffReadyState(concededTeamIsPlayer, kickoffHint);
        }

        private void FinishMatch()
        {
            _state = MatchState.MatchEnded;
            SetCursorLocked(false);
            SetAllOutfieldControls(false);
            if (_dynamicCam != null)
                _dynamicCam.SetFreeKickCamera(false);
            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);
            Time.timeScale = 1f;

            string pName = _humanPlayer.Profile != null ? _humanPlayer.Profile.playerName : "BLUE TEAM";
            string aName = _aiPlayer.Profile != null ? _aiPlayer.Profile.playerName : "RED TEAM";
            _ui.ShowMatchEndScreen(_playerScore, _aiScore, pName, aName);
        }

        /// <summary>
        /// 오른쪽 진영(RED / AI)에서 현재 커서를 잡고 있는 활성 선수 산출:
        /// 1) 레드팀 볼 소유자, 2) 레드팀 프리킥 키커, 3) 수비/루즈볼 시 공에 가장 가까운 레드팀 필드 선수 (히스테리시스 적용)
        /// </summary>
        private void UpdateActiveRedCursorPlayer()
        {
            SoccerPlayerController nextRed = null;

            if (_ball != null && _ball.CurrentOwner != null && _ball.CurrentOwner.attackingGoalSign < 0)
            {
                nextRed = _ball.CurrentOwner;
            }
            else if (_state == MatchState.FreeKick && _fkKicker != null && _fkKicker.attackingGoalSign < 0)
            {
                nextRed = _fkKicker;
            }
            else if (_ball != null && _redOutfield.Count > 0)
            {
                Vector2 ballXZ = new Vector2(_ball.transform.position.x, _ball.transform.position.z);
                float bestDist = float.MaxValue;

                for (int i = 0; i < _redOutfield.Count; i++)
                {
                    SoccerPlayerController rp = _redOutfield[i];
                    if (rp == null) continue;
                    float d = Vector2.Distance(new Vector2(rp.transform.position.x, rp.transform.position.z), ballXZ);
                    // 현재 커서를 잡고 있는 선수에게 1.1m 여유(히스테리시스)를 주어 불필요한 깜빡임 전환 방지
                    if (rp == _activeRedCursorPlayer)
                        d -= 1.1f;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        nextRed = rp;
                    }
                }
            }

            if (nextRed == null)
                nextRed = _aiPlayer;

            if (nextRed != _activeRedCursorPlayer)
            {
                if (_activeRedCursorPlayer != null && _activeRedCursorPlayer.visualRig != null)
                    _activeRedCursorPlayer.visualRig.SetOpponentCursorHighlight(false);

                _activeRedCursorPlayer = nextRed;

                if (_activeRedCursorPlayer != null && _activeRedCursorPlayer.visualRig != null)
                    _activeRedCursorPlayer.visualRig.SetOpponentCursorHighlight(true);
            }
        }

        private void ResetGodHandCombo()
        {
            _godHandComboStage = 0;
            _godHandComboTimer = 0f;
            if (_godHandSlowMoActive)
            {
                _godHandSlowMoActive = false;
                _godHandSlowMoTimer = 0f;
                if (_state == MatchState.Playing && (_playerKeeper == null || !_playerKeeper.IsPerformingGodHand) &&
                    (_humanPlayer == null || !_humanPlayer.IsPerformingAcrobatic))
                {
                    Time.timeScale = 1f;
                    Time.fixedDeltaTime = 0.02f;
                }
            }
        }

        private bool IsOpponentShotFlyingToOurGoal()
        {
            if (_ball == null || _ball.CurrentOwner != null || _ball.Rb == null)
                return false;
            Vector3 vel = _ball.Rb.linearVelocity;
            if (vel.x >= -3.5f)
                return false;
            bool isShotOrFast = _ball.IsSuperShotActive || vel.magnitude > 9.5f;
            bool aimedByOpponent = _ball.LastShot.targetTeamGoal == -1 ||
                                   (_ball.LastTouchPlayer != null && _ball.LastTouchPlayer.attackingGoalSign < 0) ||
                                   _ball.transform.position.x < 12f;
            return isShotOrFast && aimedByOpponent;
        }

        private bool IsOpponentAttackingThreat()
        {
            if (IsOpponentShotFlyingToOurGoal())
                return true;
            if (_state == MatchState.FreeKick && _fkKicker != null && _fkKicker.attackingGoalSign < 0)
                return true;
            if (_ball != null && _ball.CurrentOwner != null && _ball.CurrentOwner.attackingGoalSign < 0)
                return true;
            return false;
        }

        /// <summary>
        /// 상대방이 슛을 쏠 때 / 공격 위기 시: Space×3 -> Z×2 -> ↓ 입력으로 썬더일레븐 '갓 핸드' 발동!
        /// 상대 슈팅이 날아오는 도중 Space를 연타하기 시작하면 커맨드 완성을 돕기 위해 짧은 긴장 슬로모션을 자동 지원합니다.
        /// </summary>
        private void HandleGodHandComboInput(Keyboard kb)
        {
            if (_playerKeeper == null || _playerKeeper.IsPerformingGodHand)
            {
                if (_godHandSlowMoActive)
                {
                    _godHandSlowMoActive = false;
                    _godHandSlowMoTimer = 0f;
                }
                return;
            }

            bool incomingShot = IsOpponentShotFlyingToOurGoal();
            bool threat = IsOpponentAttackingThreat();

            if (_godHandComboStage > 0)
            {
                _godHandComboTimer -= Time.unscaledDeltaTime;
                if (_godHandComboTimer <= 0f || !threat)
                {
                    ResetGodHandCombo();
                }
            }

            // 상대 슛이 날아오는 중 Space를 2회 이상 눌러 갓 핸드 입력에 돌입하면 1.6초간 불릿타임 슬로모션 지원!
            if (_godHandSlowMoActive)
            {
                _godHandSlowMoTimer -= Time.unscaledDeltaTime;
                if (!incomingShot || _godHandSlowMoTimer <= 0f || _godHandComboStage == 0)
                {
                    _godHandSlowMoActive = false;
                    _godHandSlowMoTimer = 0f;
                    if (_state == MatchState.Playing && (_humanPlayer == null || !_humanPlayer.IsPerformingAcrobatic))
                    {
                        Time.timeScale = 1f;
                        Time.fixedDeltaTime = 0.02f;
                    }
                }
            }

            if (kb == null || !threat)
                return;

            // Space × 3
            if (kb.spaceKey.wasPressedThisFrame)
            {
                if (_playerKeeper.GodHandUsesRemaining <= 0)
                {
                    if (_godHandSlowMoActive)
                        ResetGodHandCombo();

                    _godHandComboStage++;
                    _godHandComboTimer = 0.90f;
                    if (_godHandComboStage >= 3)
                    {
                        _godHandComboStage = 0;
                        _godHandComboTimer = 0f;
                        if (_ui != null)
                            _ui.ShowShotToast($"✋ 갓 핸드 사용 횟수를 모두 소진했습니다! (0/{GoalkeeperAI.MaxGodHandUsesPerMatch})", false);
                    }
                    return;
                }

                if (_godHandComboStage < 3)
                {
                    _godHandComboStage++;
                    _godHandComboTimer = 1.05f;

                    if (_godHandComboStage >= 2 && incomingShot && !_godHandSlowMoActive)
                    {
                        _godHandSlowMoActive = true;
                        _godHandSlowMoTimer = 1.65f;
                        Time.timeScale = 0.34f;
                        Time.fixedDeltaTime = 0.02f * Time.timeScale;
                    }

                    if (_godHandComboStage == 3 && _ui != null)
                        _ui.ShowShotToast($"✋ [갓 핸드 커맨드 3/6] Z → Z → ↓ 입력! (남은 {_playerKeeper.GodHandUsesRemaining}/{GoalkeeperAI.MaxGodHandUsesPerMatch}회)", false);
                }
                else
                {
                    _godHandComboTimer = 1.05f;
                }
                return;
            }

            // Z × 2
            if (kb.zKey.wasPressedThisFrame)
            {
                if (_playerKeeper.GodHandUsesRemaining <= 0)
                {
                    ResetGodHandCombo();
                    return;
                }

                if (_godHandComboStage == 3 || _godHandComboStage == 4)
                {
                    _godHandComboStage++;
                    _godHandComboTimer = 1.05f;

                    if (_godHandComboStage == 5 && _ui != null)
                        _ui.ShowShotToast("✋ [갓 핸드 커맨드 5/6] 지금 아래 화살표(↓) 입력!!", false);
                }
                else if (_godHandComboStage > 0)
                {
                    ResetGodHandCombo();
                }
                return;
            }

            // 밑에 화살표(↓) 1회 -> 갓 핸드 발동 / 대기!
            if (kb.downArrowKey.wasPressedThisFrame && _godHandComboStage == 5)
            {
                bool wasSlowMo = _godHandSlowMoActive;
                _godHandSlowMoActive = false;
                _godHandSlowMoTimer = 0f;
                _godHandComboStage = 0;
                _godHandComboTimer = 0f;

                if (wasSlowMo && _state == MatchState.Playing && (_humanPlayer == null || !_humanPlayer.IsPerformingAcrobatic))
                {
                    Time.timeScale = 1f;
                    Time.fixedDeltaTime = 0.02f;
                }

                if (_playerKeeper.GodHandUsesRemaining <= 0)
                {
                    if (_ui != null)
                        _ui.ShowShotToast($"✋ 갓 핸드 사용 횟수를 모두 소진했습니다! (0/{GoalkeeperAI.MaxGodHandUsesPerMatch})", false);
                    return;
                }

                // 이미 공이 골키퍼 바로 근처까지 날아왔으면 즉시 갓 핸드 발동, 아직 멀면 일반 시점을 유지하다가 키퍼 근처에서 발동!
                if (incomingShot && _playerKeeper.IsBallNearKeeperForGodHand())
                {
                    _playerKeeper.TryTriggerGodHandNow();
                }
                else
                {
                    if (_playerKeeper.ArmGodHand(6.0f) && _ui != null)
                    {
                        string msg = incomingShot
                            ? $"✋✨ [갓 핸드 대기!!] 공이 골키퍼 앞에 다가오는 순간 발동! (남은 {_playerKeeper.GodHandUsesRemaining}/{GoalkeeperAI.MaxGodHandUsesPerMatch}회)"
                            : $"✋✨ [갓 핸드 준비 완료!!] 상대 슛이 골키퍼 근처에 오면 발동! (남은 {_playerKeeper.GodHandUsesRemaining}/{GoalkeeperAI.MaxGodHandUsesPerMatch}회)";
                        _ui.ShowShotToast(msg, false);
                    }
                }
            }
        }

        /// <summary>
        /// 우리 팀 전용 [1] 키 썬더일레븐 고유 필살기 발동 핸들러 (AI 팀은 절대 사용 불가!)
        /// - 상대 슈팅이 우리 골문으로 날아오는 중이면 우리 골키퍼 필살기(마신 더 핸드 / 갓 핸드) 우선 발동!
        /// - 그 외 상황에서는 현재 내가 조작 중인 선수의 고유 필살기 발동!
        /// </summary>
        private void HandlePlayerTeamSkillInput(Keyboard kb)
        {
            if (kb == null || _ball == null)
                return;
            bool skillKeyPressed = kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
            if (!skillKeyPressed)
                return;

            // 1) 상대 슈팅이 우리 골문(-X)으로 빠르게 날아오는 위기 상황 -> 우리 팀 골키퍼 필살기(돈나룸마: 마신 더 핸드 / 야신: 갓 핸드)!
            bool enemyShotFlyingToOurGoal = _ball.CurrentOwner == null
                && !_ball.IsHeldByGoalkeeper
                && !_ball.IsLockedForCinematic
                && _ball.Rb != null
                && _ball.Rb.linearVelocity.x < -7.5f
                && _ball.transform.position.x < -6.0f;

            if (enemyShotFlyingToOurGoal && _playerKeeper != null && _playerKeeper.IsSkillReady)
            {
                if (_playerKeeper.TryTriggerPlayerKeeperSkill())
                    return;
            }

            // 2) 일반 인플레이 상황 -> 현재 내가 조작 중인 필드 선수의 고유 필살기 발동! (AI 사용 불가)
            if (_state == MatchState.Playing && _humanPlayer != null && !_humanPlayer.isAI)
            {
                _humanPlayer.TryActivateSignatureSkill(SoccerPlayerController.ReadMoveInput());
            }
        }

        private void TriggerSetPieceCallShortTeammate()
        {
            if (_fkKicker == null || _fkKicker.isAI) return;

            SoccerPlayerController best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                SoccerPlayerController m = _blueOutfield[i];
                if (m == null || m == _fkKicker || m.IsSentOff || m == _fkCalledShortMate) continue;
                float d = Vector2.Distance(
                    new Vector2(m.transform.position.x, m.transform.position.z),
                    new Vector2(_fkBallPos.x, _fkBallPos.z));
                if (d < bestDist)
                {
                    bestDist = d;
                    best = m;
                }
            }
            if (best == null) best = _fkCalledShortMate;
            if (best == null) return;

            Vector3 inward;
            if (_fkSetPieceType == SetPieceType.ThrowIn)
            {
                float sideSign = _fkBallPos.z >= 0f ? 1f : -1f;
                inward = new Vector3(_fkKicker.attackingGoalSign * 0.45f, 0f, -sideSign).normalized;
            }
            else if (_fkSetPieceType == SetPieceType.CornerKick)
            {
                float sideSign = _fkBallPos.z >= 0f ? 1f : -1f;
                inward = new Vector3(-_fkKicker.attackingGoalSign * 0.72f, 0f, -sideSign * 0.72f).normalized;
            }
            else
            {
                inward = new Vector3(_fkKicker.attackingGoalSign, 0f, _fkBallPos.z >= 0f ? -0.35f : 0.35f).normalized;
            }

            Vector3 spot = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) + inward * 5.8f;
            spot.x = Mathf.Clamp(spot.x, -ShotCalculator.PitchHalfLength + 3.2f, ShotCalculator.PitchHalfLength - 3.2f);
            spot.z = Mathf.Clamp(spot.z, -ShotCalculator.PitchHalfWidth + 3.0f, ShotCalculator.PitchHalfWidth - 3.0f);

            _fkCalledShortMate = best;
            _fkCalledShortSpot = spot;
            best.CommandCallShort(_fkKicker, 4.5f);

            string mName = best.Profile != null ? best.Profile.playerName : "동료 선수";
            SoccerPlayerController.RaiseFifaQuickCallout($"[Z 선수 부르기] {mName} 짧은 패스 옵션 접근!", new Color(0.24f, 0.92f, 1.0f));
        }

        private void HandleFifaQuickTacticsInput(Keyboard kb)
        {
            float dt = Time.deltaTime;
            if (_blueOffsideTrapTimer > 0f) _blueOffsideTrapTimer = Mathf.Max(0f, _blueOffsideTrapTimer - dt);
            if (_blueTeamPressTimer > 0f) _blueTeamPressTimer = Mathf.Max(0f, _blueTeamPressTimer - dt);

            if (kb != null)
            {
                if (kb.f1Key.wasPressedThisFrame)
                {
                    SoccerPlayerController.BlueTeamMentality = Mathf.Clamp(SoccerPlayerController.BlueTeamMentality - 1, -2, 2);
                    string label = SoccerPlayerController.BlueTeamMentality switch
                    {
                        -2 => "초수비 (Ultra Defensive)",
                        -1 => "수비적 (Defensive)",
                        0 => "균형 (Balanced)",
                        1 => "공격적 (Attacking)",
                        _ => "전원 공격 (Ultra Attacking)"
                    };
                    SoccerPlayerController.RaiseFifaQuickCallout($"[F1] 전술 멘탈리티: {label}", new Color(0.32f, 0.74f, 1.0f));
                }
                else if (kb.f2Key.wasPressedThisFrame)
                {
                    SoccerPlayerController.BlueTeamMentality = Mathf.Clamp(SoccerPlayerController.BlueTeamMentality + 1, -2, 2);
                    string label = SoccerPlayerController.BlueTeamMentality switch
                    {
                        -2 => "초수비 (Ultra Defensive)",
                        -1 => "수비적 (Defensive)",
                        0 => "균형 (Balanced)",
                        1 => "공격적 (Attacking)",
                        _ => "전원 공격 (Ultra Attacking)"
                    };
                    SoccerPlayerController.RaiseFifaQuickCallout($"[F2] 전술 멘탈리티: {label}", new Color(1.0f, 0.62f, 0.22f));
                }

                if (kb.f3Key.wasPressedThisFrame)
                {
                    _blueOffsideTrapTimer = 2.8f;
                    for (int i = 0; i < _blueOutfield.Count; i++)
                    {
                        SoccerPlayerController bp = _blueOutfield[i];
                        if (bp != null && !bp.IsSentOff && bp.AssignedSlot.line == PositionLine.Defender)
                            bp.CommandOffsideTrap(2.8f);
                    }
                    SoccerPlayerController.RaiseFifaQuickCallout("[F3] 오프사이드 트랩! 수비라인 일제 전진!", new Color(1.0f, 0.78f, 0.20f));
                }

                if (kb.f4Key.wasPressedThisFrame)
                {
                    if (_blueTeamPressTimer > 0f)
                    {
                        _blueTeamPressTimer = 0f;
                        for (int i = 0; i < _blueOutfield.Count; i++)
                        {
                            if (_blueOutfield[i] != null)
                                _blueOutfield[i].CommandTeamPress(0f);
                        }
                        SoccerPlayerController.RaiseFifaQuickCallout("[F4] 전원 압박 해제", new Color(0.68f, 0.76f, 0.86f));
                    }
                    else
                    {
                        _blueTeamPressTimer = 7.5f;
                        for (int i = 0; i < _blueOutfield.Count; i++)
                        {
                            SoccerPlayerController bp = _blueOutfield[i];
                            if (bp != null && !bp.IsSentOff)
                                bp.CommandTeamPress(7.5f);
                        }
                        SoccerPlayerController.RaiseFifaQuickCallout("[F4] 전원 압박 발동! (7.5초 전방 압박)", new Color(0.98f, 0.34f, 0.34f));
                    }
                }
            }

            if (_ui != null)
            {
                _ui.UpdateFifaQuickTacticsHud(
                    SoccerPlayerController.BlueTeamMentality,
                    _blueOffsideTrapTimer > 0f,
                    _blueTeamPressTimer > 0f,
                    _blueFormation.formationName);
            }
        }

        private void Update()
        {
            if (_referee != null)
                _referee.SetMatchPlaying(_state == MatchState.Playing);
            RecordReplayFrameIfPlaying(Time.deltaTime);

            Keyboard kb = Keyboard.current;
            if (_state == MatchState.KickoffReady || _state == MatchState.Playing || _state == MatchState.FreeKick)
            {
                HandleFifaQuickTacticsInput(kb);
            }

            if (_state == MatchState.TitleScreen)
            {
                if (kb != null)
                {
                    if (kb.f1Key.wasPressedThisFrame)
                    {
                        OnTitleTeamSelected(playLegends: false);
                        return;
                    }
                    if (kb.f2Key.wasPressedThisFrame)
                    {
                        OnTitleTeamSelected(playLegends: true);
                        return;
                    }
                    if (kb.gKey.wasPressedThisFrame)
                    {
                        CycleBlueFormation(1);
                        return;
                    }
                    if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                    {
                        if (_ui != null && _ui.IsTitleScreenOpen)
                            _ui.TriggerTitleStartPressed();
                    }
                }
                return;
            }

            if (_state == MatchState.VsIntro)
            {
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                {
                    if (_ui != null && _ui.IsVsIntroActive)
                        _ui.SkipVsIntroIfReady();
                }
                return;
            }

            if (_state == MatchState.PreMatchStats || _state == MatchState.PausedPeekStats)
            {
                if (kb != null)
                {
                    if (kb.f1Key.wasPressedThisFrame)
                    {
                        SelectPlayableTeam(playLegends: false);
                        return;
                    }
                    if (kb.f2Key.wasPressedThisFrame)
                    {
                        SelectPlayableTeam(playLegends: true);
                        return;
                    }
                    if (kb.gKey.wasPressedThisFrame)
                    {
                        CycleBlueFormation(1);
                        return;
                    }
                    if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                    {
                        if (_ui != null && _ui.IsStatWindowOpen)
                        {
                            _ui.CloseStatWindowAndStart();
                        }
                    }
                }
                return;
            }

            if (kb != null && kb.gKey.wasPressedThisFrame && (_state == MatchState.Playing || _state == MatchState.KickoffReady || _state == MatchState.FreeKick))
            {
                CycleBlueFormation(1);
            }

            if (kb != null && kb.vKey.wasPressedThisFrame && _dynamicCam != null && (_state == MatchState.Playing || _state == MatchState.FreeKick || _state == MatchState.KickoffReady))
            {
                _dynamicCam.UseThirdPersonBroadcast = !_dynamicCam.UseThirdPersonBroadcast;
                SetCursorLocked(!_dynamicCam.UseThirdPersonBroadcast);
                if (_ui != null)
                    _ui.ShowShotToast(_dynamicCam.UseThirdPersonBroadcast ? "🎥 3인칭 중계 시점(FIFA 뷰) 전환! [V]" : "👁 1인칭 선수 시점 전환! [V]", false);
            }

            bool isBroadcastView = _dynamicCam != null && _dynamicCam.UseThirdPersonBroadcast;
            if (isBroadcastView)
            {
                if (Cursor.lockState == CursorLockMode.Locked)
                    SetCursorLocked(false);
            }
            else if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(false);
            }
            else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi && (_state == MatchState.Playing || _state == MatchState.FreeKick || _state == MatchState.KickoffReady))
                {
                    SetCursorLocked(true);
                }
            }

            if (_state == MatchState.KickoffReady)
            {
                _ui.UpdateOverheadPlayerTags(_blueOutfield, _playerKeeper, null, _humanPlayer, null);
                UpdateKickoffReadyMode(Time.deltaTime, kb);
                return;
            }

            if (_state == MatchState.FreeKick)
            {
                HandlePlayerTeamSkillInput(kb);
                if (kb != null && kb.tKey.wasPressedThisFrame)
                {
                    BeginNewMatchWithRandomPlayers();
                    return;
                }
                _ui.UpdateOverheadPlayerTags(_blueOutfield, _playerKeeper, null, _humanPlayer, null);
                UpdateFreeKickMode(Time.deltaTime);
                return;
            }

            if (_state == MatchState.Playing)
            {
                if (CheckOutOfPlayAndAwardSetPiece())
                    return;

                EnforceAutoSwitchToBlueBallOwner();
                HandlePlayerTeamSkillInput(kb);
                HandlePlayerSwitchingInput(kb);
                UpdateActiveRedCursorPlayer();

                _remainingTime -= Time.deltaTime;
                _ui.UpdateScoreAndTimer(_playerScore, _aiScore, _remainingTime);
                _ui.UpdatePlayerWorldHud(_humanPlayer);
                GoalkeeperAI activeGk = (_playerKeeper != null && _playerKeeper.IsPlayerControllingKeeper) ? _playerKeeper : null;
                _ui.UpdateFifaCursorNameplates(_humanPlayer, _activeRedCursorPlayer, _ball, activeGk, _playerKeeper);
                _ui.UpdateTacticalMinimap(_humanPlayer, _blueOutfield, _aiPlayer, _redDefenders, _playerKeeper, _aiKeeper, _ball, _activeRedCursorPlayer);
                _ui.UpdateOverheadPlayerTags(_blueOutfield, _playerKeeper, null, _humanPlayer, null);

                if (kb != null)
                {
                    if (kb.tabKey.wasPressedThisFrame)
                    {
                        _stateBeforePeek = MatchState.Playing;
                        _state = MatchState.PausedPeekStats;
                        SetCursorLocked(false);
                        SetAllOutfieldControls(false);
                        Time.timeScale = 0f;
                        if (_dynamicCam != null)
                            _dynamicCam.SetPreMatchPreview(true);
                        _ui.UpdateControlledPlayerHudInfo(_humanPlayer);
                        _ui.ShowPreMatchStats(isMidGamePeek: true);
                        return;
                    }

                    if (kb.tKey.wasPressedThisFrame)
                    {
                        BeginNewMatchWithRandomPlayers();
                        return;
                    }
                }

                if (_remainingTime <= 0f)
                {
                    FinishMatch();
                }
            }
        }
    }
}
