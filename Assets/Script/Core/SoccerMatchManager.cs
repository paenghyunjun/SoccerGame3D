using System.Collections;
using System.Collections.Generic;
using Soccer3D.CameraSystem;
using Soccer3D.Data;
using Soccer3D.Effects;
using Soccer3D.Gameplay;
using Soccer3D.UI;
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
            DistantPassKick
        }

        // 반칙 & 세트피스 상태 (직접 프리킥 / 페널티킥 / 장거리 노월 빌드업 프리킥 지원!)
        private Coroutine _foulSetupCoroutine;
        private SetPieceType _fkSetPieceType = SetPieceType.DirectFreeKick;
        private SoccerPlayerController _fkKicker;
        private readonly List<SoccerPlayerController> _fkWallDefenders = new List<SoccerPlayerController>();
        private Vector3 _fkBallPos;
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

        // 11 vs 11 정규 풀 매치 로스터: 각 팀 필드플레이어 10명 + 골키퍼 1명 = 총 11명씩 (합산 22명)!
        public const int OutfieldCountPerTeam = 10;

        private FormationPreset _blueFormation;
        private FormationPreset _redFormation;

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
                _dynamicCam.SetFreeKickCamera(false);

            _playerScore = 0;
            _aiScore = 0;
            _remainingTime = matchDurationSeconds;
            _lastConcededIsPlayer = true;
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

            // 1P 플레이 팀 선택에 따라 현재 베스트 11(2025 FIFPRO XI) ↔ 옛날 베스트 11(발롱도르 드림팀) 배정!
            if (_playerPlaysLegendsTeam)
            {
                _blueFormation = PlayerProfileGenerator.GetLegendsBestXIFormation();
                _redFormation = PlayerProfileGenerator.GetCurrentBestXIFormation();
            }
            else
            {
                _blueFormation = PlayerProfileGenerator.GetCurrentBestXIFormation();
                _redFormation = PlayerProfileGenerator.GetLegendsBestXIFormation();
            }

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

            for (int i = 0; i < _blueOutfield.Count; i++)
            {
                FormationSlot slot = _blueFormation.outfieldSlots[i % _blueFormation.outfieldSlots.Length];
                PlayerProfile prof = blueRoster[i % blueRoster.Length];
                TacticalRole role = MapSlotToTacticalRole(slot);
                _blueOutfield[i].SetupPlayer(prof, aiControlled: i != 0, attackSign: +1, matchBall: _ball, role: role, formationSlot: slot, squadIndex: i);
                if (_blueOutfield[i].visualRig != null)
                    _blueOutfield[i].visualRig.SetControlledPlayerHighlight(i == 0);
            }

            for (int i = 0; i < _redOutfield.Count; i++)
            {
                FormationSlot slot = _redFormation.outfieldSlots[i % _redFormation.outfieldSlots.Length];
                PlayerProfile prof = redRoster[i % redRoster.Length];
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
                _ui.PopulateMatchLineupsAndProfiles(_blueFormation, _redFormation, _playerKeeper, _blueOutfield, _aiKeeper, _redOutfield, _playerPlaysLegendsTeam);
                _ui.PopulatePlayerProfiles(_humanPlayer.Profile, _aiPlayer.Profile, _playerPlaysLegendsTeam);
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

            string foulDesc = foul.isFromBehind
                ? "위험한 백태클 반칙!!"
                : (foul.isSlideTackle ? "거친 슬라이딩 태클 반칙!!" : "깊숙한 다리 걸기 반칙!!");
            string offenderName = foul.offender != null && foul.offender.Profile != null
                ? foul.offender.Profile.playerName
                : "수비수";

            bool awardedToBlue = foul.victim != null && foul.victim.attackingGoalSign > 0;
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

            // 반칙 위험도(tackleSeverity · 백태클 · 슬라이딩 · 페널티박스)에 따른 심판 옐로카드 / 레드카드 판정!
            RefereeCardType suggestedCard = RefereeCardType.None;
            if ((foul.isSlideTackle && foul.isFromBehind && foul.tackleSeverity >= 0.78f)
                || (isPenaltyBoxFoul && foul.isFromBehind && foul.tackleSeverity >= 0.72f))
            {
                suggestedCard = RefereeCardType.DirectRed;
            }
            else if ((foul.isSlideTackle && foul.tackleSeverity >= 0.48f)
                || (foul.isFromBehind && foul.tackleSeverity >= 0.45f)
                || foul.tackleSeverity >= 0.62f)
            {
                suggestedCard = RefereeCardType.Yellow;
            }

            RefereeCardType issuedCard = RefereeCardType.None;
            int offenderJersey = (foul.offender != null && foul.offender.Profile != null) ? foul.offender.Profile.jerseyNumber : 0;
            if (foul.offender != null && suggestedCard != RefereeCardType.None)
            {
                List<SoccerPlayerController> offenderSquad = foul.offender.attackingGoalSign > 0 ? _blueOutfield : _redOutfield;
                int activeCount = 0;
                for (int i = 0; i < offenderSquad.Count; i++)
                {
                    if (offenderSquad[i] != null && !offenderSquad[i].IsSentOff && offenderSquad[i].gameObject.activeInHierarchy)
                        activeCount++;
                }
                bool allowSendOff = activeCount > 7; // FIFA 최소 경기 인원 유지
                issuedCard = foul.offender.ApplyRefereeCard(suggestedCard, allowSendOff);
            }

            string cardDetailNote = issuedCard switch
            {
                RefereeCardType.DirectRed => $"{foulDesc}  ▶  다이렉트 레드카드 즉시 퇴장!!",
                RefereeCardType.SecondYellowRed => $"{foulDesc}  ▶  경고 누적(2번째 옐로) 퇴장!!",
                RefereeCardType.Yellow => $"{foulDesc}  ▶  옐로카드 경고! (다음 거친 태클 시 퇴장)",
                _ => $"{foulDesc}  ▶  주심 구두 주의"
            };

            float cardDisplayDur = issuedCard != RefereeCardType.None ? 2.15f : 1.40f;
            if (_referee != null)
                _referee.BeginCardSequence(foul.foulSpot, foul.offender, issuedCard, cardDisplayDur);

            _ui.ShowRefereeCardPopup(issuedCard, offenderName, offenderJersey, cardDetailNote, awardSide);

            float foulWaitElapsed = 0f;
            while (foulWaitElapsed < cardDisplayDur)
            {
                if (_state != MatchState.FoulSequence)
                {
                    _ui.HideRefereeCardPopup();
                    if (_referee != null) _referee.EndCardSequence();
                    yield break;
                }
                foulWaitElapsed += Time.deltaTime;
                yield return null;
            }

            if (_state != MatchState.FoulSequence)
            {
                _ui.HideRefereeCardPopup();
                if (_referee != null) _referee.EndCardSequence();
                yield break;
            }

            _ui.HideRefereeCardPopup();
            if (_referee != null) _referee.EndCardSequence();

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

            // 프리킥 준비 중에는 공이 절대로 굴러가거나 선수 뒤로 빠지지 않도록 세트피스 스팟(_fkBallPos)에 고정!
            if (_ball != null)
            {
                _ball.transform.position = _fkBallPos;
                if (_ball.Rb != null)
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

                // 시야를 어느 방향으로 돌리든 공(_fkBallPos)을 중심으로 키커가 스탠스를 회전하여 공이 항상 선수 정면(1.25m 앞)에 있도록 보장!
                Vector3 flatLook = Quaternion.Euler(0f, _fkKicker.FirstPersonYaw, 0f) * Vector3.forward;
                flatLook.y = 0f;
                if (flatLook.sqrMagnitude < 0.001f)
                    flatLook = Vector3.right * _fkKicker.attackingGoalSign;
                flatLook.Normalize();
                _fkKicker.transform.position = new Vector3(_fkBallPos.x, 0f, _fkBallPos.z) - flatLook * 1.25f;

                bool isPenalty = _fkSetPieceType == SetPieceType.PenaltyKick;
                bool isDistantPass = _fkSetPieceType == SetPieceType.DistantPassKick;

                if (isDistantPass)
                {
                    // [장거리 프리킥 빌드업 모드]: 수비벽 없이 키커 1명이 공을 잡아놓고 마우스로 동료 방향을 바라보며 패스로 전개!
                    SoccerPlayerController passMate = (_fkKicker.CurrentAimTargetType == AimTargetType.Teammate && _fkKicker.CurrentAimTargetPlayer != null)
                        ? _fkKicker.CurrentAimTargetPlayer
                        : _fkKicker.FindBestPassTarget(_fkKicker.GetFirstPersonAimDirection(), preferForward: true);

                    if (_dynamicCam != null)
                    {
                        Vector3 lookPt = passMate != null
                            ? passMate.transform.position + Vector3.up * 1.15f
                            : _fkBallPos + _fkKicker.GetFirstPersonAimDirection() * 14f;
                        _dynamicCam.SetFreeKickLookPoint(lookPt);
                    }

                    // [좌클릭] 또는 [우클릭]: 바라보는 동료에게 즉시 프리킥 패스 연결! ([Q + 우클릭] 시 전방 롱크로스 지원)
                    if (SoccerPlayerController.ReadShootPressedThisFrame())
                    {
                        StartCoroutine(ExecuteFreeKickPassSequence(passMate));
                        return;
                    }

                    if (SoccerPlayerController.ReadCrossPressedThisFrame())
                    {
                        bool holdQ = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.qKey.isPressed;
                        if (holdQ)
                        {
                            StartCoroutine(ExecuteFreeKickCrossSequence(passMate));
                        }
                        else
                        {
                            StartCoroutine(ExecuteFreeKickPassSequence(passMate));
                        }
                        return;
                    }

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
                        suggestedPassMate: passMate);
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
                bool isDistantPass = _fkSetPieceType == SetPieceType.DistantPassKick;

                _ui.UpdatePlayerWorldHud(_humanPlayer);
                _ui.UpdateFreeKickHud(true, false, Vector3.zero, 0f, false, null, isPenaltyKick: isPenalty, isDistantPassKick: isDistantPass);

                if (_fkWallDefenders.Count > 0 && SoccerPlayerController.ReadJumpOrDashSpacePressedThisFrame())
                {
                    TriggerWallGroupJump();
                }

                _fkAiWaitTimer -= dt;
                if (_fkAiWaitTimer <= 0f)
                {
                    if (isDistantPass)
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
                _ball.transform.position = _fkBallPos;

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
                    if (candidate != null && candidate != kicker && candidate.attackingGoalSign == kicker.attackingGoalSign)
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
                _ball.transform.position = _fkBallPos;

            _state = MatchState.Playing;
            _fkExecutingStrike = false;

            if (_dynamicCam != null)
                _dynamicCam.SetFreeKickCamera(false);

            // 먼저 공을 정면에서 정확히 패스 발사 (공이 받는 선수의 발에 닿는 순간 자동으로 조작 전환!)
            if (receiver != null)
            {
                string rName = receiver.Profile != null ? receiver.Profile.playerName : "동료 선수";
                kicker.ExecuteGroundPass(receiver, isThroughPass: false);
                if (!kicker.isAI)
                {
                    _ui.ShowShotToast($"🎯 프리킥 세트피스 패스! {rName} 선수에게 연결 (볼이 발에 닿는 순간 자동 전환!)", false);
                }
            }

            SetAllOutfieldControls(true);
        }

        private IEnumerator ExecuteFreeKickCrossSequence(SoccerPlayerController explicitRunner = null)
        {
            _fkExecutingStrike = true;
            _fkIsCharging = false;
            _ui.UpdateFreeKickHud(false, false, Vector3.zero, 0f, false);

            SoccerPlayerController kicker = _fkKicker;

            // 페널티 박스로 가장 빠르게 침투할 아군 러너 선정 (조준한 동료 우선, 없으면 박스 앞 대기 중인 동료 선정!)
            SoccerPlayerController runner = explicitRunner;
            if (runner == null || runner == kicker)
            {
                float bestDist = float.MaxValue;
                Vector2 boxSpotXZ = new Vector2(_fkGoalCenter.x - kicker.attackingGoalSign * 10.0f, 0f);
                for (int i = 0; i < _blueOutfield.Count; i++)
                {
                    SoccerPlayerController bp = _blueOutfield[i];
                    if (bp == null || bp == kicker) continue;
                    float d = Vector2.Distance(new Vector2(bp.transform.position.x, bp.transform.position.z), boxSpotXZ);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        runner = bp;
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
                _ball.transform.position = _fkBallPos;

            // 즉시 인플레이로 전환하고 물리 기반 크로스 발사 + AI 동료 박스 침투 & 다이빙 파워 헤딩 연결!
            _state = MatchState.Playing;
            _fkExecutingStrike = false;

            if (_dynamicCam != null)
                _dynamicCam.SetFreeKickCamera(false);

            kicker.ExecuteOpenPlayCross(runner, forceBoxCross: true);
            SetAllOutfieldControls(true);

            if (runner != null)
            {
                string rName = runner.Profile != null ? runner.Profile.playerName : "동료 선수";
                _ui.ShowShotToast($"🚀 프리킥 크로스! {rName} 박스 침투 헤딩 찬스!! ([C] 누르면 직접 공중 슈팅 전환!)", false);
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

        private void Update()
        {
            if (_referee != null)
                _referee.SetMatchPlaying(_state == MatchState.Playing);

            Keyboard kb = Keyboard.current;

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
                UpdateFreeKickMode(Time.deltaTime);
                return;
            }

            if (_state == MatchState.Playing)
            {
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
