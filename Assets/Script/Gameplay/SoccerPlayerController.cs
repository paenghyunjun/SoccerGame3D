using System;
using System.Collections;
using System.Collections.Generic;
using Soccer3D.CameraSystem;
using Soccer3D.Data;
using Soccer3D.Effects;
using Soccer3D.Visuals;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Soccer3D.Gameplay
{
    public enum TacticalRole
    {
        Striker = 0,
        LeftDefender = 1,
        CenterDefender = 2,
        RightDefender = 3
    }

    public struct FoulEventArgs
    {
        public SoccerPlayerController offender;
        public SoccerPlayerController victim;
        public Vector3 foulSpot;
        public bool isSlideTackle;
        public bool isFromBehind;
        public float tackleSeverity;       // 0.0(부주의) ~ 1.0(과도한 힘)
        public bool isHandball;            // FIFA 제12조 핸들링(팔·손 접촉) 반칙 여부
        public bool isBorderlineCall;      // 소매 경계선/자연스러운 자세/공 선터치 등 VAR 검토 대상 애매한 판정 여부
        public bool playedBallAttempt;     // FIFA 이중 처벌 완화(Double Jeopardy) 판별: 공을 플레이하려는 정당한 시도가 있었는지
        public bool isExcessiveForce;      // FIFA 제12조 과도한 힘(Serious Foul Play — 위치 무관 다이렉트 레드)
        public bool isDeliberateHandball;  // 고의적·비자연적으로 신체를 크게 확장한 핸들링 여부
        public bool isShotOnGoalBlocked;   // FIFA 제12조 골문 안으로 향하는 슛을 팔/손으로 차단(DOGSO 다이렉트 레드)
    }

    public enum AimTargetType
    {
        None = 0,
        Opponent = 1,
        Teammate = 2
    }

    public struct DribbleTouchEventArgs
    {
        public SoccerPlayerController player;
        public Vector3 contactPosition;
        public Vector3 kickDirection;
        public float impulseMagnitude;
        public float intensity01;
        public bool isSprintKnockOn;
        public bool isSharpTurnKeepStep;
        public bool usedRightFoot;
    }

    public class SoccerPlayerController : MonoBehaviour
    {
        public bool isAI;
        public int attackingGoalSign = 1; // 블루팀(플레이어 팀) = +1 (+X 골문 공격), 레드팀(AI 팀) = -1 (-X 골문 공격)
        public TacticalRole tacticalRole = TacticalRole.Striker;
        public FormationSlot AssignedSlot { get; private set; }
        public int SquadIndex { get; private set; }
        public PlayerProfile Profile { get; private set; }

        public void ApplyFormationSlot(FormationSlot slot, TacticalRole role)
        {
            AssignedSlot = slot;
            tacticalRole = role;
            // 포메이션을 변경하더라도 선수 본연의 원래 포지션(Profile.positionCode / Profile.positionLine)은 절대 덮어쓰지 않음!
        }

        public SoccerBall ball;
        public SoccerPlayerController opponent; // 매 프레임 가장 가까운 상대 선수로 자동 갱신
        public readonly List<SoccerPlayerController> teammates = new List<SoccerPlayerController>();
        public readonly List<SoccerPlayerController> opponents = new List<SoccerPlayerController>();
        public GoalkeeperAI targetGoalkeeper;
        public GoalkeeperAI ownGoalkeeper;
        public PlayerVisualRig visualRig;

        [Header("Physics Knock-On Dribble (Inspector 조절 가능)")]
        [Tooltip("저속 이동 시 드리블 터치 간격 (초)")]
        [SerializeField, Range(0.20f, 0.80f)] public float dribbleTouchIntervalSlow = 0.50f;
        [Tooltip("고속 이동 시 드리블 터치 간격 (초)")]
        [SerializeField, Range(0.18f, 0.65f)] public float dribbleTouchIntervalFast = 0.35f;
        [Tooltip("스프린트 치달(Knock-on) 시 터치 최소 간격 (초)")]
        [SerializeField, Range(0.25f, 0.85f)] public float sprintKnockOnInterval = 0.44f;
        [Tooltip("일반 드리블 최소 전방 터치 거리 (m)")]
        [SerializeField, Range(0.45f, 1.50f)] public float normalDribbleMinDistance = 0.80f;
        [Tooltip("일반 드리블 최대 전방 터치 거리 (m)")]
        [SerializeField, Range(0.80f, 2.00f)] public float normalDribbleMaxDistance = 1.20f;
        [Tooltip("스프린트 치달(Knock-on) 최소 전방 거리 (m)")]
        [SerializeField, Range(1.40f, 3.00f)] public float sprintKnockOnMinDistance = 2.00f;
        [Tooltip("스프린트 치달(Knock-on) 최대 전방 거리 (m)")]
        [SerializeField, Range(2.00f, 4.20f)] public float sprintKnockOnMaxDistance = 3.00f;
        [Tooltip("일반 드리블 Impulse 힘 배율")]
        [SerializeField, Range(0.40f, 2.20f)] public float normalDribbleImpulseMultiplier = 1.00f;
        [Tooltip("스프린트 치달(Knock-on) Impulse 힘 배율")]
        [SerializeField, Range(0.40f, 2.20f)] public float sprintKnockOnImpulseMultiplier = 1.00f;
        [Tooltip("발로 공을 칠 때 미세하게 튀어 오르는 상향 Impulse 크기")]
        [SerializeField, Range(0.0f, 1.20f)] public float dribbleTouchHopImpulse = 0.24f;
        [Tooltip("터치 순간 공 구름 회전(Angular Velocity) 강조 배율")]
        [SerializeField, Range(0.50f, 2.20f)] public float dribbleRollSpinMultiplier = 1.08f;
        [Tooltip("발이 공에 닿아 다음 터치를 가할 수 있는 최대 도달 거리 (m)")]
        [SerializeField, Range(0.55f, 1.50f)] public float dribbleFootTouchReach = 1.05f;
        [Tooltip("선수의 정강이/몸통과 공 사이의 최소 이격 거리 (m)")]
        [SerializeField, Range(0.28f, 0.65f)] public float dribbleMinBodyClearance = 0.38f;
        [Tooltip("치달 후 공이 최대 거리 이상 벌어졌을 때 허용하는 추격 여유 거리 (m)")]
        [SerializeField, Range(0.30f, 2.00f)] public float dribbleLooseRecoveryMargin = 0.85f;

        [Header("Dribble Inertia & Sharp Turn (Inspector 조절 가능)")]
        [Tooltip("급격한 방향 전환(Sharp Turn)으로 판정하는 진행 방향 vs 입력 방향 최소 각도 (도)")]
        [SerializeField, Range(60f, 150f)] public float sharpTurnAngleThreshold = 90f;
        [Tooltip("급턴 순간 일시 감속 비율 (0.50 = 50% 감속 후 재가속)")]
        [SerializeField, Range(0.25f, 0.80f)] public float sharpTurnSpeedScale = 0.50f;
        [Tooltip("급턴 감속 → 새 방향 재가속까지 걸리는 무게중심 전환 시간 (초)")]
        [SerializeField, Range(0.12f, 0.48f)] public float sharpTurnBrakeDuration = 0.26f;
        [Tooltip("볼 키핑 스텝 시 공의 기존 진행 속도 잔여 비율 (낮을수록 급턴 시 공을 강하게 세움)")]
        [SerializeField, Range(0.05f, 0.60f)] public float sharpTurnBallDamping = 0.25f;
        [Tooltip("볼 키핑 스텝으로 공을 새 방향 발 앞에 보정해 두는 거리 (m)")]
        [SerializeField, Range(0.40f, 1.15f)] public float sharpTurnBallKeepLead = 0.68f;

        [Header("Dribble Touch VFX & SFX Hooks (Inspector 설정 가능)")]
        [Tooltip("커스텀 잔디 파편 파티클 (비워두면 ImpactVfxManager 기본 잔디 파편 파티클 자동 재생)")]
        [SerializeField] public ParticleSystem customTurfDebrisParticles;
        [Tooltip("발 터치 효과음 재생용 AudioSource (비워두면 자동 생성)")]
        [SerializeField] public AudioSource dribbleAudioSource;
        [Tooltip("일반 드리블 짧은 발 터치 효과음 (비워두면 내장 가죽공 터치 사운드 자동 합성)")]
        [SerializeField] public AudioClip dribbleTouchSfx;
        [Tooltip("스프린트 치달(Knock-on) 강한 발 터치 효과음 (비워두면 일반 터치음/내장음 자동 사용)")]
        [SerializeField] public AudioClip sprintKnockOnSfx;
        [SerializeField, Range(0f, 1f)] public float dribbleTouchSfxVolume = 0.52f;
        [Tooltip("AudioClip 미할당 시 짧은 가죽공 터치 효과음을 런타임에 자동 합성해 재생")]
        [SerializeField] public bool enableProceduralFallbackTouchSfx = true;
        [Tooltip("드리블 터치 Impulse 발생 순간 외부 VFX/사운드/UI 연결용 UnityEvent (접촉 위치, 강도 0~1)")]
        [SerializeField] public UnityEvent<Vector3, float> onDribbleTouchUnityEvent;

        /// <summary>
        /// 드리블 터치 Impulse가 공에 가해지는 정확한 타이밍에 발행되는 C# 이벤트 훅.
        /// </summary>
        public event Action<DribbleTouchEventArgs> OnDribbleBallTouched;

        private static AudioClip _cachedProceduralTouchClip;

        // UI 표시용 상태 프로퍼티
        public bool IsChargingShot => _isChargingShot;
        public bool IsChargingPass => _isChargingPass;
        public float CurrentShotCharge01 => _isChargingShot ? _shotCharge01 : (_isChargingPass ? _passCharge01 : 0f);
        public float CurrentPassCharge01 => _passCharge01;
        public float DisplayedShotPower01 => _isChargingShot
            ? _shotCharge01
            : (_isChargingPass ? _passCharge01 : (_shotPowerFlashTimer > 0f ? _lastShotPowerFlash01 : 0f));
        public bool IsDisplayingPassPower => _isChargingPass
            || (!_isChargingShot && _shotPowerFlashTimer > 0f && _lastShotPowerWasPass);
        public string ActiveChargeGaugeLabel
        {
            get
            {
                if (_isChargingPass)
                {
                    switch (_chargingPassKind)
                    {
                        case PassChargeKind.ThroughPass: return "THROUGH";
                        case PassChargeKind.LobbedThrough: return "LOB THROUGH";
                        case PassChargeKind.LobCross: return "CROSS / LOB";
                        default: return "PASS";
                    }
                }
                return "POWER";
            }
        }
        public bool IsDisplayingCurvePower => _isChargingShot
            ? (_chargingFinesse || (_isDraggingCurveShot && Mathf.Abs(ComputeCurrentDragCurveBias()) >= 0.70f))
            : (_shotPowerFlashTimer > 0f && _lastShotPowerWasCurve);
        public float CurrentStamina01 => _stamina01;
        public bool IsFinesseCharge => _chargingFinesse;
        public bool CanDoAcrobaticNow { get; private set; }
        public bool IsAimingAtBall { get; private set; }
        public bool IsBallInAcrobaticRangeWithoutAim { get; private set; }
        public ShotType AvailableAcrobaticType { get; private set; }
        public bool IsPerformingAcrobatic => _isInAcrobaticRoutine || _isInCloneShotRoutine || _isInFireTornadoRoutine || _isPerformingHissatsuRoutine;
        public float SkillCooldownRemaining => Mathf.Max(0f, _hissatsuCooldownTimer);
        public bool IsSkillReady => !isAI && !IsSentOff && Profile != null && Profile.signatureSkill != PlayerHissatsuType.None && _hissatsuCooldownTimer <= 0f && !_isPerformingHissatsuRoutine;
        public bool IsHissatsuDribbleActive => _hissatsuBuffTimer > 0f;
        public int YellowCardCount { get; private set; }
        public bool IsSentOff { get; private set; }

        public void ResetMatchCards()
        {
            YellowCardCount = 0;
            IsSentOff = false;
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
        }

        public RefereeCardType ApplyRefereeCard(RefereeCardType cardType, bool allowSendOff)
        {
            if (cardType == RefereeCardType.None)
                return RefereeCardType.None;

            if (cardType == RefereeCardType.Yellow)
            {
                YellowCardCount++;
                if (YellowCardCount >= 2 && allowSendOff)
                {
                    IsSentOff = true;
                    return RefereeCardType.SecondYellowRed;
                }
                return RefereeCardType.Yellow;
            }

            if (cardType == RefereeCardType.DirectRed || cardType == RefereeCardType.SecondYellowRed)
            {
                if (allowSendOff)
                {
                    IsSentOff = true;
                    return cardType;
                }
                YellowCardCount = Mathf.Max(YellowCardCount, 1);
                return RefereeCardType.Yellow;
            }

            return RefereeCardType.None;
        }

        public void ExecuteSendOffRemoval()
        {
            IsSentOff = true;
            _controlsEnabled = false;
            _planarVelocity = Vector3.zero;
            if (ball != null && ball.CurrentOwner == this)
                ball.ReleaseFromOwner(this, 0.5f);
            if (visualRig != null)
                visualRig.SetControlledPlayerHighlight(false);
            gameObject.SetActive(false);
        }

        /// <summary>
        /// 항의 수용 또는 VAR 온필드 리뷰를 통해 판정이 번복되었을 때 방금 발부된 옐로/레드카드를 원복 취소한다.
        /// </summary>
        public void RevokeLastCard(RefereeCardType revokedCard)
        {
            if (revokedCard == RefereeCardType.Yellow || revokedCard == RefereeCardType.SecondYellowRed)
            {
                YellowCardCount = Mathf.Max(0, YellowCardCount - 1);
            }
            if (revokedCard == RefereeCardType.DirectRed || revokedCard == RefereeCardType.SecondYellowRed)
            {
                IsSentOff = false;
                if (!gameObject.activeSelf)
                    gameObject.SetActive(true);
            }
        }
        public bool IsPerformingCloneShot => _isInCloneShotRoutine;
        public bool IsPerformingFireTornado => _isInFireTornadoRoutine;
        public bool IsJumpingInWall => _wallJumpTimer > 0.08f || _jumpHeightOffset > 0.25f;
        public bool IsHeadering { get; set; }
        public bool IsJumping => _jumpHeightOffset > 0.03f;
        public float JumpHeightOffset => _jumpHeightOffset;
        public bool IsBlitzDashing => _blitzDashTimer > 0f;
        public float BlitzDashCooldownRemaining => Mathf.Max(0f, _dashStealCooldown);

        // 에임 타겟팅 및 포켓몬고 드래그 감아차기 프로퍼티
        public AimTargetType CurrentAimTargetType { get; private set; } = AimTargetType.None;
        public SoccerPlayerController CurrentAimTargetPlayer { get; private set; }
        public SoccerPlayerController BlitzDashCandidateTarget { get; private set; }
        public bool IsDraggingCurveShot => _isDraggingCurveShot;
        public Vector2 DragCursorOffset => _dragCursorOffset;
        public float DragCurveBias => ComputeCurrentDragCurveBias();
        public bool IsCurveSpinReady => _isDraggingCurveShot && Mathf.Abs(ComputeCurrentDragCurveBias()) >= 0.72f;

        // 선수 전환 스마트 타겟 추적용 (방금 패스/크로스를 보낸 동료 기억)
        public SoccerPlayerController LastIntendedReceiver { get; private set; }
        public float LastPassOrCrossTime { get; private set; } = -99f;

        // 1인칭 시점 전용 상태 프로퍼티
        public float FirstPersonYaw { get; private set; } = 90f;
        public float FirstPersonEulerPitch { get; private set; } = 14.5f;
        public Vector3 PlanarVelocity => _planarVelocity;
        public bool IsSprintingNow { get; private set; }
        public bool IsShieldingBall { get; private set; }
        public bool IsJockeying { get; private set; }
        public bool IsContainingOpponent { get; private set; }
        public bool IsSecondManPressing => _secondManPressActive;
        public bool IsChargingCross => _isChargingPass && _chargingPassKind == PassChargeKind.LobCross;
        public bool IsInFlankCrossingZone => ball != null && ball.CurrentOwner == this && (transform.position.x * attackingGoalSign) >= 18.0f && Mathf.Abs(transform.position.z) >= 16.5f;

        public enum FifaTacticalCommandKind
        {
            None = 0,
            InfiltrateRun = 1,
            CallShort = 2,
            OffsideTrap = 3,
            TeamPress = 4
        }

        public static int BlueTeamMentality { get; set; } = 0; // -2(초수비) ~ +2(전원 공격)
        public static event Action<string, Color> OnFifaQuickCallout;
        public static event Action<SoccerPlayerController, Vector3> OnOpenPlayPassOrKickReleased;

        public static void RaiseFifaQuickCallout(string text, Color accent)
        {
            OnFifaQuickCallout?.Invoke(text, accent);
        }

        public FifaTacticalCommandKind ActiveTacticalCommand
        {
            get
            {
                if (_callShortTimer > 0f) return FifaTacticalCommandKind.CallShort;
                if (_qInfiltrateRunTimer > 0f) return FifaTacticalCommandKind.InfiltrateRun;
                if (_offsideTrapTimer > 0f) return FifaTacticalCommandKind.OffsideTrap;
                if (_teamPressTimer > 0f) return FifaTacticalCommandKind.TeamPress;
                return FifaTacticalCommandKind.None;
            }
        }

        public bool IsCurrentOpponentCursor { get; set; }

        public event Action<string, bool> OnShotFeedback; // (메시지, 약발여부)
        public event Action<FoulEventArgs> OnFoulCommitted;
        public event Action<SoccerPlayerController> OnHumanPassExecuted; // 패스 시 받는 동료로 즉시 자동 조작 전환 이벤트

        private enum PassChargeKind
        {
            None,
            GroundPass,
            ThroughPass,
            LobbedThrough,
            LobCross
        }

        private Vector3 _planarVelocity;
        private bool _isChargingShot;
        private float _shotCharge01;
        private bool _isChargingPass;
        private float _passCharge01;
        private PassChargeKind _chargingPassKind = PassChargeKind.None;
        private bool _passChargeDriven;
        private bool _passChargeOneTwo;
        private bool _passChargeEarlyCross;
        private Vector3 _lastBroadcastAimDir = Vector3.right;
        private float _lastBroadcastAimTime = -99f;
        private Vector3 _passChargeAimDir;
        private float _lastShotPowerFlash01;
        private float _shotPowerFlashTimer;
        private bool _lastShotPowerWasCurve;
        private bool _lastShotPowerWasPass;
        private float _stamina01 = 1f;
        private float _staminaMatchCap = 1f;
        private bool _chargingFinesse;
        private bool _isInAcrobaticRoutine;

        // 분신 슛 (↓ -> ↓ -> D -> D) 커맨드 및 분신 오브젝트 관리
        private bool _isInCloneShotRoutine;
        private int _cloneComboStage;
        private float _cloneComboTimer;
        private bool _clonePendingFirstDShot;
        private float _cloneFirstDHeldTime;
        private float _clonePendingCharge01;
        private Vector2 _clonePendingAimInput;
        private float _cloneShotCooldown;
        private bool _cloneSavedFirstPersonMode;
        private readonly List<GameObject> _activeCloneObjects = new List<GameObject>();

        // 썬더일레븐 파이어 토네이도 (Z+D × 2) 커맨드 및 화염 회오리 상태 관리
        private bool _isInFireTornadoRoutine;
        private bool _fireTornadoComboWaitingSecondZD;
        private float _fireTornadoComboTimer;
        private float _fireTornadoFirstDHeldTime;
        private float _fireTornadoPendingCharge01;
        private Vector2 _fireTornadoPendingAimInput;
        private float _fireTornadoCooldown;
        private float _lastZActiveUnscaledTime = -99f;
        private bool _fireTornadoSavedFirstPersonMode;
        private GameObject _activeFireTornadoVfx;

        // 포켓몬고 스타일 스핀 & 드래그 감아차기 상태
        private bool _isDraggingCurveShot;
        private Vector2 _dragCursorOffset;
        private float _peakSwipeVelX;
        private float _circularSpinMomentum;
        private float _dragDuration;

        // 점프(Space 단타) & 순간 돌진 탈취(Space 2연타) & 어깨 몸싸움 탈취(F) 상태
        private float _jumpHeightOffset;
        private float _jumpVerticalVel;
        private float _spaceDoubleTapWindow;
        private float _blitzDashTimer;
        private Vector3 _blitzDashDir;
        private float _blitzDashSpeed;
        private SoccerPlayerController _blitzDashTargetPlayer;
        private float _dashStealCooldown;
        private float _shoulderBargeCooldown;
        private float _shieldBalance01 = 1f;
        private float _shieldPressure01;
        private Vector3 _shieldAnchorPos;
        private bool _hasShieldAnchor;
        private float _aiShieldOrbitSign = 1f;
        private float _aiShieldOrbitTimer;

        private float _tackleCooldown;
        // 활성 태클(슬라이딩/스탠딩) 물리 스윕 상태: 실제 3D 다리가 상대 다리에 닿은 정확한 프레임에만 넘어짐·반칙 발생!
        private float _activeTackleTimer;
        private bool _activeTackleIsSlide;
        private Vector3 _activeTackleDir = Vector3.forward;
        private SoccerPlayerController _activeTackleTarget;
        private bool _activeTackleResolvedBall;
        private bool _activeTackleResolvedContact;
        private bool _activeTackleJumpEvadeNotified;
        private float _stunTimer;
        private float _flickCooldown;
        private float _wallJumpTimer;
        private float _wallBlockWindowTimer;
        private bool _controlsEnabled;
        private float _eHoldTime;
        private bool _wasEPressedInPossession;
        private bool _qUsedAsModifier;
        private bool _zUsedAsModifier;
        private bool _finesseShotRequested;
        private bool _chipShotRequested;
        private bool _lowDrivenRequested;
        // FC 온라인 공식 [D+D] 드리븐 슛(낮게 깔아차기) 연타 판정 창 & [Space 홀드] 밀고 당기기 · [C 단타] 동료 지원 상태
        private float _pendingDrivenShotTimer;
        private float _pendingDrivenShotCharge01;
        private Vector2 _pendingDrivenShotMoveInput;
        private bool _pendingDrivenShotFinesse;
        private float _pendingDrivenShotDragBias;
        private float _defenseSpaceHoldTimer;
        private bool _defenseSpaceUsedAsBarge;
        private float _offenseCHoldTimer;
        private bool _offenseCUsedAsHold;
        private bool _secondManPressActive;
        private SoccerPlayerController _secondManPressTarget;
        private float _fakeShotBurstTimer;
        private Vector3 _fakeShotBurstDir;
        private float _turnYawSmoothVel;

        // 썬더일레븐 22인 고유 필살기 상태 (우리 팀 플레이어 전용 — AI 사용 불가)
        private float _hissatsuCooldownTimer;
        private float _hissatsuBuffTimer;
        private float _hissatsuSpeedMult = 1f;
        private bool _isPerformingHissatsuRoutine;
        private float _hissatsuWallBarrierTimer;
        private Vector3 _hissatsuWallCenter;
        private Vector3 _hissatsuWallForward = Vector3.right;
        private float _hissatsuKillerSlideTimer;
        private Vector3 _hissatsuKillerSlideDir;
        private SoccerPlayerController _hissatsuKillerSlideTarget;

        // AI 내부 타이머 및 크로스 침투 / 탈압박 드리블 상태
        private static float _nextBlueAiSlideAllowedTime;
        private static float _nextRedAiSlideAllowedTime;
        private float _aiDecisionTimer;
        private float _aiStrafeOffsetZ;
        private float _aiBallHoldTimer;
        private float _passCooldown;
        private float _aiEvasiveDribbleTimer;
        private float _aiEvasiveDribbleCooldown;
        private Vector3 _aiEvasiveDribbleDir;
        private float _aiPressStalkTimer;
        private float _aiTackleReadCooldown;
        private float _autoContactBargeCooldown;
        private Vector3 _smoothedDribbleDir = Vector3.right;
        private bool _dribbleBallInitialized;
        private float _dribbleTouchCooldown;
        private bool _dribbleNextRightFoot = true;
        private bool _dribbleWasSprinting;
        private float _sharpTurnTimer;
        private float _sharpTurnTotalDuration = 0.26f;
        private Vector3 _sharpTurnNewDir = Vector3.right;
        private bool _sharpTurnBallKept;
        private bool _hasIncomingCross;
        private Vector3 _incomingCrossSpot;
        private float _incomingCrossTimer;
        private float _incomingPassAssistTimer;
        private SoccerPlayerController _incomingPassSender;
        private bool _autoSwitchToMeOnTouch;
        private bool _incomingPassIsThrough;
        private Vector3 _incomingThroughTargetSpot;
        private float _qInfiltrateRunTimer;
        private Vector3 _qInfiltrateTarget;
        private float _callShortTimer;
        private SoccerPlayerController _callShortCaller;
        private float _offsideTrapTimer;
        private float _teamPressTimer;
        private float _dummyLetBallRunTimer;

        public bool IsPerformingEvasiveDribble => _aiEvasiveDribbleTimer > 0f;

        // 1인칭 플레이어 전용 발밑 3D 공 방향 네비게이션 화살표
        private Transform _groundBallArrowRoot;
        private Renderer[] _groundBallArrowRenderers;
        private Material _groundBallArrowMat;

        public void SetupPlayer(
            PlayerProfile profile,
            bool aiControlled,
            int attackSign,
            SoccerBall matchBall,
            TacticalRole role = TacticalRole.Striker,
            FormationSlot? formationSlot = null,
            int squadIndex = 0)
        {
            Profile = profile;
            isAI = aiControlled;
            attackingGoalSign = attackSign;
            tacticalRole = role;
            ball = matchBall;
            SquadIndex = squadIndex;

            if (formationSlot.HasValue)
            {
                AssignedSlot = formationSlot.Value;
            }
            else
            {
                AssignedSlot = role switch
                {
                    TacticalRole.Striker => new FormationSlot("ST", PositionLine.Forward, 0.36f, 0.0f, -2.2f, 0.0f),
                    TacticalRole.LeftDefender => new FormationSlot("LB", PositionLine.Defender, -0.54f, -0.72f, -31.0f, -21.5f),
                    TacticalRole.CenterDefender => new FormationSlot("CB", PositionLine.Defender, -0.66f, 0.0f, -35.5f, 0.0f),
                    TacticalRole.RightDefender => new FormationSlot("RB", PositionLine.Defender, -0.54f, 0.72f, -31.0f, 21.5f),
                    _ => new FormationSlot("CM", PositionLine.Midfielder, -0.06f, 0.0f, -15.0f, 0.0f)
                };
            }

            visualRig = GetComponent<PlayerVisualRig>();
            if (visualRig == null)
                visualRig = gameObject.AddComponent<PlayerVisualRig>();

            visualRig.BuildFromProfile(profile, isGoalkeeper: false);

            if (!isAI)
                EnsureGroundBallArrow();

            ResetMatchStamina();
            ResetStateForKickoff();
        }

        public void ResetMatchStamina()
        {
            _stamina01 = 1f;
            _staminaMatchCap = 1f;
            _hissatsuCooldownTimer = 0f;
            _hissatsuBuffTimer = 0f;
            _hissatsuSpeedMult = 1f;
            _hissatsuWallBarrierTimer = 0f;
            _hissatsuKillerSlideTimer = 0f;
            _isPerformingHissatsuRoutine = false;
        }

        private void EnsureGroundBallArrow()
        {
            if (_groundBallArrowRoot != null) return;

            GameObject root = new GameObject("PlayerGroundBallArrow3D");
            _groundBallArrowRoot = root.transform;

            _groundBallArrowMat = MaterialHelper.CreateHdrUnlitMaterial(new Color(1.0f, 0.86f, 0.18f), 2.5f);

            // 전방(+Z 로컬)을 가리키는 입체 네온 화살표 (몸통 + 좌우 화살촉 날개)
            GameObject shaft = CreateArrowPiece("Shaft", _groundBallArrowRoot,
                new Vector3(0f, 0f, -0.10f), new Vector3(0.11f, 0.025f, 0.44f), Quaternion.identity, _groundBallArrowMat);
            GameObject wingL = CreateArrowPiece("WingL", _groundBallArrowRoot,
                new Vector3(-0.14f, 0f, 0.14f), new Vector3(0.09f, 0.028f, 0.36f), Quaternion.Euler(0f, 38f, 0f), _groundBallArrowMat);
            GameObject wingR = CreateArrowPiece("WingR", _groundBallArrowRoot,
                new Vector3(0.14f, 0f, 0.14f), new Vector3(0.09f, 0.028f, 0.36f), Quaternion.Euler(0f, -38f, 0f), _groundBallArrowMat);

            _groundBallArrowRenderers = new[]
            {
                shaft.GetComponent<Renderer>(),
                wingL.GetComponent<Renderer>(),
                wingR.GetComponent<Renderer>()
            };
            _groundBallArrowRoot.gameObject.SetActive(false);
        }

        private static GameObject CreateArrowPiece(string name, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private void OnDestroy()
        {
            CleanupActiveCloneShotObjects();
            CleanupActiveFireTornado();
            RestoreHissatsuTimeScaleAndZoom();
            if (_groundBallArrowRoot != null)
            {
                if (Application.isPlaying) Destroy(_groundBallArrowRoot.gameObject);
                else DestroyImmediate(_groundBallArrowRoot.gameObject);
            }
        }

        public void SetControlsEnabled(bool enabled)
        {
            _controlsEnabled = enabled;
            if (!enabled)
            {
                ResetCloneComboState();
                ResetFireTornadoComboState();
                RestoreHissatsuTimeScaleAndZoom();
                _isChargingShot = false;
                _shotCharge01 = 0f;
                ResetPassChargeState();
                _isDraggingCurveShot = false;
                _dragCursorOffset = Vector2.zero;
                _peakSwipeVelX = 0f;
                _circularSpinMomentum = 0f;
                _blitzDashTimer = 0f;
                _activeTackleTimer = 0f;
                _planarVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// 인플레이 중 이 선수로 조작 전환(Player Switch)될 때 1인칭 시야 및 네비게이션 화살표를 즉시 활성화
        /// </summary>
        public void OnSwitchedToHuman(bool smartAlignView = true)
        {
            isAI = false;
            _hasIncomingCross = false;
            _incomingCrossTimer = 0f;
            _qInfiltrateRunTimer = 0f;
            _callShortTimer = 0f;
            _callShortCaller = null;
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            _secondManPressActive = false;
            _secondManPressTarget = null;
            IsShieldingBall = false;
            IsJockeying = false;
            IsContainingOpponent = false;
            _fakeShotBurstTimer = 0f;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;

            EnsureGroundBallArrow();
            bool isBroadcastView = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
            if (visualRig != null)
                visualRig.SetFirstPersonViewMode(!isBroadcastView);

            if (smartAlignView && !isBroadcastView)
            {
                if (ball != null && (ball.CurrentOwner == this || _incomingPassAssistTimer > 0f))
                {
                    // 패스를 받아 자동 전환되었거나 이미 볼을 소유 중인 경우:
                    // 카메라가 등 뒤(180도 반대)로 휙 돌아가 WASD 이동 방향이 꼬이지 않도록 공격 골문 방향(또는 전방 대각선) 유지!
                    Vector3 attackDir = Vector3.right * attackingGoalSign;
                    if (ball.CurrentOwner != this)
                    {
                        Vector3 toBall = ball.transform.position - transform.position;
                        toBall.y = 0f;
                        if (toBall.sqrMagnitude > 0.04f && Vector3.Dot(toBall.normalized, attackDir) > -0.15f)
                            attackDir = (attackDir * 1.35f + toBall.normalized * 0.45f).normalized;
                    }
                    AlignFirstPersonToDirection(attackDir, 13.5f);
                }
                else if (ball != null)
                {
                    Vector3 toBall = ball.transform.position - transform.position;
                    toBall.y = 0f;
                    if (toBall.sqrMagnitude > 0.04f)
                        AlignFirstPersonToDirection(toBall.normalized, 12.5f);
                    else
                        AlignFirstPersonToDirection(Vector3.right * attackingGoalSign, 13.0f);
                }
            }
        }

        /// <summary>
        /// 다른 동료에게 조작권을 넘기고 AI 자동 플레이로 전환될 때 호출
        /// </summary>
        public void OnSwitchedToAI()
        {
            isAI = true;
            ResetCloneComboState();
            CleanupActiveCloneShotObjects();
            ResetFireTornadoComboState();
            CleanupActiveFireTornado();
            RestoreHissatsuTimeScaleAndZoom();
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            _secondManPressActive = false;
            _secondManPressTarget = null;
            IsShieldingBall = false;
            IsJockeying = false;
            IsContainingOpponent = false;
            _fakeShotBurstTimer = 0f;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _blitzDashTimer = 0f;
            CurrentAimTargetType = AimTargetType.None;
            CurrentAimTargetPlayer = null;
            BlitzDashCandidateTarget = null;

            if (_groundBallArrowRoot != null)
                _groundBallArrowRoot.gameObject.SetActive(false);

            if (visualRig != null)
                visualRig.SetFirstPersonViewMode(false);
        }

        public void ResetStateForKickoff()
        {
            StopAllCoroutines();
            ResetCloneComboState();
            CleanupActiveCloneShotObjects();
            ResetFireTornadoComboState();
            CleanupActiveFireTornado();
            RestoreHissatsuTimeScaleAndZoom();
            if (DynamicSoccerCamera.Instance != null)
            {
                DynamicSoccerCamera.Instance.EndAcrobaticWindupZoom();
                DynamicSoccerCamera.Instance.EndCloneShotFocus();
                DynamicSoccerCamera.Instance.EndFireTornadoFocus();
            }
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            _planarVelocity = Vector3.zero;
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _lastShotPowerFlash01 = 0f;
            _shotPowerFlashTimer = 0f;
            _lastShotPowerWasCurve = false;
            _lastShotPowerWasPass = false;
            // 한 판 전체 동안 누적되는 FIFA식 스테미나: 골 후 킥오프 시 100% 초기화하지 않고 소폭 호흡만 회복
            _stamina01 = Mathf.Min(_staminaMatchCap, _stamina01 + 0.04f);
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _dragDuration = 0f;
            _jumpHeightOffset = 0f;
            _jumpVerticalVel = 0f;
            _spaceDoubleTapWindow = 0f;
            _blitzDashTimer = 0f;
            _blitzDashTargetPlayer = null;
            _dashStealCooldown = 0f;
            _shoulderBargeCooldown = 0f;
            _isInAcrobaticRoutine = false;
            _tackleCooldown = 0f;
            _activeTackleTimer = 0f;
            _stunTimer = 0f;
            _flickCooldown = 0f;
            _wallJumpTimer = 0f;
            _wallBlockWindowTimer = 0f;
            _aiBallHoldTimer = 0f;
            _passCooldown = 0f;
            _aiEvasiveDribbleTimer = 0f;
            _aiEvasiveDribbleCooldown = 0f;
            _aiEvasiveDribbleDir = Vector3.zero;
            _aiPressStalkTimer = 0f;
            _aiTackleReadCooldown = 0f;
            _autoContactBargeCooldown = 0f;
            _dribbleBallInitialized = false;
            _dribbleTouchCooldown = 0f;
            _dribbleWasSprinting = false;
            _sharpTurnTimer = 0f;
            _sharpTurnBallKept = false;
            _hasIncomingCross = false;
            _incomingCrossTimer = 0f;
            _incomingPassAssistTimer = 0f;
            _incomingPassSender = null;
            _autoSwitchToMeOnTouch = false;
            _incomingPassIsThrough = false;
            _incomingThroughTargetSpot = Vector3.zero;
            _qInfiltrateRunTimer = 0f;
            _turnYawSmoothVel = 0f;
            LastIntendedReceiver = null;
            IsSprintingNow = false;
            IsHeadering = false;

            if (!isAI)
            {
                EnsureGroundBallArrow();
                AlignFirstPersonToDirection(Vector3.right * attackingGoalSign, 14.5f);
            }
            else if (_groundBallArrowRoot != null)
            {
                _groundBallArrowRoot.gameObject.SetActive(false);
            }

            if (visualRig != null)
            {
                visualRig.ResetToIdle();
                visualRig.SetChargingFootAura(false, PreferredFoot.Right);
            }
        }

        public void AlignFirstPersonToDirection(Vector3 worldDir, float eulerPitch = 14.5f)
        {
            Vector3 flat = new Vector3(worldDir.x, 0f, worldDir.z);
            if (flat.sqrMagnitude > 0.0001f)
            {
                Quaternion q = Quaternion.LookRotation(flat.normalized, Vector3.up);
                FirstPersonYaw = q.eulerAngles.y;
                _turnYawSmoothVel = 0f;
                transform.rotation = q;
            }
            FirstPersonEulerPitch = Mathf.Clamp(eulerPitch, -48f, 56f);
        }

        public Quaternion GetFirstPersonLookRotation()
        {
            return Quaternion.Euler(FirstPersonEulerPitch, FirstPersonYaw, 0f);
        }

        public Vector3 GetFirstPersonAimDirection()
        {
            if (DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast && !isAI)
            {
                Vector2 mi = ReadMoveInput();
                if (mi.sqrMagnitude > 0.04f)
                    return new Vector3(mi.x, 0f, mi.y).normalized;

                // 중계 시점(키보드 조작)에서 방향키를 잠깐 뗀 순간 화면 어딘가에 놓인 마우스 커서로 패스가 엉뚱하게 튀는 버그 완전 제거!
                if ((Time.time - _lastBroadcastAimTime) <= 0.45f && _lastBroadcastAimDir.sqrMagnitude > 0.01f)
                    return _lastBroadcastAimDir.normalized;

                Vector3 bodyFwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
                return bodyFwd.sqrMagnitude > 0.01f ? bodyFwd.normalized : (Vector3.right * attackingGoalSign);
            }
            return GetFirstPersonLookRotation() * Vector3.forward;
        }

        public Vector3 GetFirstPersonEyePosition()
        {
            Vector3 flatFwd = Quaternion.Euler(0f, FirstPersonYaw, 0f) * Vector3.forward;
            if (visualRig != null)
                return visualRig.GetFirstPersonEyeWorldPosition(flatFwd);
            float hScale = Profile != null ? Profile.HeightScale : 1f;
            return transform.position + Vector3.up * (1.54f * hScale) + flatFwd * 0.16f;
        }

        public void PlayGoalCelebration(bool isScorer = true)
        {
            _planarVelocity = Vector3.zero;
            if (visualRig != null)
            {
                SignatureCelebration chosen = (isScorer && Profile != null)
                    ? Profile.signatureCelebration
                    : SignatureCelebration.FistPumpRoar;
                visualRig.TriggerCelebration(3.1f, chosen);
            }
        }

        public void PlayOffsideDisappointment(float duration = 3.8f)
        {
            _planarVelocity = Vector3.zero;
            if (visualRig != null)
                visualRig.TriggerGoalDisappointed(duration);
        }

        public void PlayFoulFall(Vector3 pushVel)
        {
            ResetCloneComboState();
            CleanupActiveCloneShotObjects();
            ResetFireTornadoComboState();
            CleanupActiveFireTornado();
            RestoreHissatsuTimeScaleAndZoom();
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            _secondManPressActive = false;
            _secondManPressTarget = null;
            IsShieldingBall = false;
            IsJockeying = false;
            IsContainingOpponent = false;
            _fakeShotBurstTimer = 0f;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _dragDuration = 0f;
            _blitzDashTimer = 0f;
            _activeTackleTimer = 0f;
            _jumpHeightOffset = 0f;
            _jumpVerticalVel = 0f;
            _planarVelocity = new Vector3(pushVel.x, 0f, pushVel.z) * 0.45f;
            _stunTimer = 1.45f;
            if (visualRig != null)
            {
                visualRig.SetJumpHeightOffset(0f);
                visualRig.TriggerFoulFall(1.42f);
            }
        }

        public void TriggerDefensiveWallJump()
        {
            if (_wallJumpTimer > 0.1f) return;
            _wallJumpTimer = 0.62f;
            _jumpVerticalVel = 5.8f;
            if (visualRig != null)
                visualRig.TriggerWallJump(0.62f);
        }

        public void ActivateWallBlockCheck(float duration = 0.58f)
        {
            _wallBlockWindowTimer = duration;
        }

        public void ExecuteFreeKickStrike(
            Vector3 aimedGoalPoint,
            bool isCurveShot,
            float charge01,
            float customCurveBias = 0f,
            bool isPanenkaChip = false,
            Vector2? fkSpinPoint = null,
            float timedFinishBonus = 0f)
        {
            if (ball == null) return;

            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Vector3 toGoal = (goalCenter - transform.position);
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(toGoal.normalized);
                if (!isAI)
                    FirstPersonYaw = transform.rotation.eulerAngles.y;
            }

            ComputedShotResult result = ShotCalculator.ComputeFreeKickShot(
                this, ball, attackingGoalSign, aimedGoalPoint, isCurveShot, charge01, customCurveBias, fkSpinPoint, timedFinishBonus);

            if (isPanenkaChip)
            {
                // FIFA [Q+D] 파넨카 칩 페널티킥: 골키퍼 머리 위로 부드럽게 솟아올라 골문 중앙으로 떨어지는 로빙 칩!
                Vector3 chipStart = ball.transform.position;
                Vector3 chipTarget = new Vector3(aimedGoalPoint.x, Mathf.Clamp(aimedGoalPoint.y + 0.35f, 1.35f, ShotCalculator.GoalHeight - 0.25f), Mathf.Clamp(aimedGoalPoint.z * 0.55f, -2.0f, 2.0f));
                Vector3 chipVel = ShotCalculator.ComputeDampedBallisticVelocity(ball, chipStart, chipTarget, 0.92f);
                result.launchVelocity = Vector3.ClampMagnitude(chipVel, 16.5f);
                result.magnusAcceleration = Vector3.zero;
                result.curveDuration = 0f;
                result.metadata.shotType = ShotType.ChipShot;
                result.feedbackSummary = "🎯 파넨카 칩 페널티킥!!";
            }

            if (visualRig != null)
            {
                visualRig.SetFreeKickStance(false);
                if (fkSpinPoint.HasValue)
                    visualRig.TriggerFreeKickStrike(result.metadata.footUsed, fkSpinPoint.Value);
                else
                    visualRig.TriggerNormalKick(result.metadata.footUsed, isCurveShot);
            }

            Vector3 footWorld = visualRig != null
                ? visualRig.GetFootWorldPosition(result.metadata.footUsed)
                : ball.transform.position;

            ball.LaunchShot(
                result.metadata,
                result.launchVelocity,
                result.magnusAcceleration,
                result.curveDuration,
                result.spinAngularVelocity);

            if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.TriggerShotImpactVfx(
                    footWorld, ball, result.launchVelocity.normalized, result.metadata.vfxType, isAcrobatic: true);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.38f + charge01 * 0.18f, 0.26f);

            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.25f);

            OnShotFeedback?.Invoke(result.feedbackSummary, false);
        }

        public float ComputeEffectivePhysicalStrength()
        {
            float phys = Profile != null ? Profile.physical : 74f;
            float weightBonus = Profile != null ? (Profile.weightKg - 75f) * 0.32f : 0f;
            float staminaPenalty = Mathf.Lerp(-8f, 0f, Mathf.Clamp01(_stamina01 / 0.45f));
            return phys + weightBonus + staminaPenalty;
        }

        private SoccerPlayerController FindNearestActiveOpponent(float maxDist)
        {
            SoccerPlayerController best = null;
            float bestDist = maxDist;
            Vector2 myXZ = new Vector2(transform.position.x, transform.position.z);

            if (opponents != null && opponents.Count > 0)
            {
                for (int i = 0; i < opponents.Count; i++)
                {
                    SoccerPlayerController opp = opponents[i];
                    if (opp == null || opp.IsSentOff || !opp.gameObject.activeInHierarchy) continue;
                    float d = Vector2.Distance(myXZ, new Vector2(opp.transform.position.x, opp.transform.position.z));
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = opp;
                    }
                }
            }
            if (best == null && opponent != null && !opponent.IsSentOff)
            {
                float d = Vector2.Distance(myXZ, new Vector2(opponent.transform.position.x, opponent.transform.position.z));
                if (d < bestDist) best = opponent;
            }
            return best;
        }

        public void ApplyShieldBounceBack(Vector3 pushVel)
        {
            _planarVelocity = new Vector3(pushVel.x, 0f, pushVel.z);
            if (visualRig != null)
                visualRig.TriggerShieldBraceImpact(0.45f);
        }

        public void ApplyPhysicalKnockdown(Vector3 pushVel, float duration = 1.05f)
        {
            ResetCloneComboState();
            ResetFireTornadoComboState();
            _stunTimer = Mathf.Max(_stunTimer, duration);
            _planarVelocity = new Vector3(pushVel.x, 0f, pushVel.z);
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            _secondManPressActive = false;
            _secondManPressTarget = null;
            IsShieldingBall = false;
            IsJockeying = false;
            IsContainingOpponent = false;
            _hasShieldAnchor = false;
            _shieldBalance01 = 0.25f;
            _shieldPressure01 = 0f;
            _fakeShotBurstTimer = 0f;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _blitzDashTimer = 0f;
            _dragDuration = 0f;
            if (visualRig != null)
            {
                visualRig.SetShieldingStance(false, 0f);
                visualRig.SetPhysicalDuelContact(false, 0f, 0f, 0f, false);
                visualRig.TriggerFoulFall(duration);
            }
        }

        /// <summary>
        /// FIFA / EA FC 피지컬 몸싸움 경합 판정:
        /// - 내 피지컬이 우세하거나 비등: 등지며 단단하게 버티기 (상대가 튕겨나감)
        /// - 상대 피지컬이 살짝 우세: 처음엔 버티다가 밀리며 휘청임 (Stagger)
        /// - 상대 피지컬이 크게 우세: 처음엔 휘청이며 잠깐 버틸 수도 있으나, 계속 밀리면 크게 밀리거나 넘어짐 (Knockdown)!
        /// </summary>
        public bool ReceivePhysicalBodyContest(
            SoccerPlayerController challenger,
            Vector3 pushDir,
            float bargePower01 = 0.75f,
            bool allowSteal = true)
        {
            if (challenger == null || IsHissatsuDribbleActive || IsPerformingAcrobatic)
                return false;

            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.001f)
                pushDir = (transform.position - challenger.transform.position);
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.001f) pushDir = transform.forward;
            pushDir.Normalize();

            float myPhys = ComputeEffectivePhysicalStrength();
            float oppPhys = challenger.ComputeEffectivePhysicalStrength();
            float rawGap = oppPhys - myPhys;

            // 피파처럼 피지컬이 더 좋은 상대를 만나도 등지기 자세 보너스 + 경합 랜덤 폭으로 잠깐씩 버틸 수 있음!
            float shieldingBonus = IsShieldingBall ? 5.2f : 0f;
            float contestRoll = UnityEngine.Random.Range(-5.5f, 5.5f);
            float effGap = rawGap + contestRoll - shieldingBonus;

            _shieldPressure01 = Mathf.Clamp01(_shieldPressure01 + 0.45f * bargePower01);

            // 경합 충돌 순간 양쪽 선수 모두 몸이 울리는 몸싸움 반동 펄스 트리거!
            if (visualRig != null)
                visualRig.TriggerPhysicalDuelPulse(Mathf.Clamp01(0.58f + bargePower01 * 0.35f));
            if (challenger.visualRig != null)
                challenger.visualRig.TriggerPhysicalDuelPulse(Mathf.Clamp01(0.55f + bargePower01 * 0.35f));

            bool humanInvolved = !isAI || !challenger.isAI;

            // ── 1단계: 내가 피지컬 우세 또는 대등 (단단하게 버티기!) ──
            if (effGap <= 2.5f)
            {
                _shieldBalance01 = Mathf.Clamp01(_shieldBalance01 - 0.10f * bargePower01);
                _planarVelocity += pushDir * 0.95f;
                if (_hasShieldAnchor)
                    _shieldAnchorPos += pushDir * 0.12f;

                if (visualRig != null)
                    visualRig.TriggerShieldBraceImpact(0.72f);

                if (humanInvolved && DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.08f, 0.10f);

                // 뒤에서/옆에서 들이받은 상대가 내 몸에 막혀 확실히 튕겨남!
                challenger.ApplyShieldBounceBack(-pushDir * 2.55f);
                return false;
            }

            // ── 2단계: 상대 피지컬이 살짝 더 좋음 (+2.5 ~ +14.5) -> 버티다 살짝 밀리며 휘청임! ──
            if (effGap < 14.5f)
            {
                float gapT = Mathf.Clamp01((effGap - 2.5f) / 12.0f);
                float drain = Mathf.Lerp(0.24f, 0.44f, gapT) * bargePower01;
                _shieldBalance01 = Mathf.Clamp01(_shieldBalance01 - drain);

                if (IsShieldingBall && _shieldBalance01 > 0.34f)
                {
                    // 피지컬이 조금 밀려도 중심을 잡으며 버텨냄! (약간 밀리면서 버티기)
                    float shove = Mathf.Lerp(1.85f, 3.05f, gapT);
                    _planarVelocity = pushDir * shove;
                    if (_hasShieldAnchor)
                        _shieldAnchorPos += pushDir * Mathf.Lerp(0.24f, 0.45f, gapT);
                    if (visualRig != null)
                        visualRig.TriggerShieldBraceImpact(0.95f);
                    if (humanInvolved && DynamicSoccerCamera.Instance != null)
                        DynamicSoccerCamera.Instance.TriggerImpactShake(0.10f, 0.11f);
                    return false;
                }

                // 중심이 흔들리며 휘청임 (Stagger)!
                float staggerShove = Mathf.Lerp(3.0f, 4.3f, gapT);
                float sev = Mathf.Lerp(0.48f, 0.78f, gapT);
                ApplyBriefStumble(pushDir * staggerShove, stunDuration: Mathf.Lerp(0.36f, 0.46f, gapT), severity01: sev);

                bool lostBall = allowSteal && ball != null && ball.CurrentOwner == this && (_shieldBalance01 <= 0.16f || !IsShieldingBall && UnityEngine.Random.value < 0.45f);
                if (lostBall)
                {
                    ball.ReleaseFromOwner(this, 0.48f);
                    ball.SetOwner(challenger);
                    if (DynamicSoccerCamera.Instance != null)
                        DynamicSoccerCamera.Instance.TriggerImpactShake(0.15f, 0.14f);
                    return true;
                }
                if (humanInvolved && DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.11f, 0.12f);
                return false;
            }

            // ── 3단계: 상대 피지컬이 크게 우세 (+14.5 이상) -> 크게 밀리거나 넘어짐! (단, 첫 충격은 휘청이며 버틸 여지 제공) ──
            float heavyT = Mathf.Clamp01((effGap - 14.5f) / 16.0f);
            float heavyDrain = Mathf.Lerp(0.46f, 0.80f, heavyT) * bargePower01;
            _shieldBalance01 = Mathf.Clamp01(_shieldBalance01 - heavyDrain);

            if (IsShieldingBall && _shieldBalance01 > 0.42f && effGap < 25.0f)
            {
                // 피지컬 격차가 꽤 커도 등지기 중 첫 한 번은 크게 휘청이며 잠깐 버텨낼 수 있음!
                ApplyBriefStumble(pushDir * Mathf.Lerp(3.6f, 4.7f, heavyT), stunDuration: 0.42f, severity01: 0.85f);
                if (humanInvolved && DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.14f, 0.14f);
                return false;
            }

            bool knockedDown = effGap >= 21.5f || _shieldBalance01 <= 0.14f;
            if (knockedDown)
            {
                // 피지컬에 완패해 밀려서 잔디에 넘어짐!
                float fallShove = Mathf.Lerp(4.8f, 6.6f, heavyT);
                ApplyPhysicalKnockdown(pushDir * fallShove, duration: Mathf.Lerp(0.95f, 1.18f, heavyT));
            }
            else
            {
                // 크게 밀려나며 강하게 휘청임!
                float bigShove = Mathf.Lerp(4.6f, 6.0f, heavyT);
                ApplyBriefStumble(pushDir * bigShove, stunDuration: 0.54f, severity01: 1.0f);
            }

            if (allowSteal && ball != null && ball.CurrentOwner == this)
            {
                ball.ReleaseFromOwner(this, 0.58f);
                ball.SetOwner(challenger);
                if (ImpactVfxManager.Instance != null)
                    ImpactVfxManager.Instance.TriggerDashBurstVfx(transform.position + Vector3.up * 0.8f, pushDir, isHeavyBlitz: false);
                if (DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(knockedDown ? 0.24f : 0.18f, 0.18f);
                return true;
            }

            return false;
        }

        public void ApplyBriefStumble(Vector3 pushVel, float stunDuration = 0.38f, float severity01 = 0.55f)
        {
            ResetCloneComboState();
            ResetFireTornadoComboState();
            _stunTimer = Mathf.Max(_stunTimer, stunDuration);
            _planarVelocity = new Vector3(pushVel.x, 0f, pushVel.z);
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            _secondManPressActive = false;
            _secondManPressTarget = null;
            IsShieldingBall = false;
            IsJockeying = false;
            IsContainingOpponent = false;
            _hasShieldAnchor = false;
            _fakeShotBurstTimer = 0f;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _blitzDashTimer = 0f;
            _dragDuration = 0f;
            if (visualRig != null)
            {
                visualRig.SetShieldingStance(false, 0f);
                visualRig.SetPhysicalDuelContact(false, 0f, 0f, 0f, false);
                visualRig.TriggerStumble(Mathf.Clamp(stunDuration, 0.32f, 0.58f), severity01);
            }
        }

        private bool _hissatsuKnockbackSliding;

        /// <summary>
        /// 필살기 수비·슛·드리블에 피격된 상대에게 강력한 날아감/빙결/감전/태풍 피격 반응 + 3D 상태 이펙트를 동시 적용!
        /// </summary>
        public void ApplyHissatsuHitReaction(
            Vector3 pushVel,
            float stunDuration,
            HissatsuHitReactionType reaction,
            Color themeColor)
        {
            ApplyBriefStumble(pushVel, stunDuration);
            _hissatsuKnockbackSliding = pushVel.sqrMagnitude > 16f;

            if (reaction == HissatsuHitReactionType.WallSlamKnockdown
                || reaction == HissatsuHitReactionType.FlameBlast
                || reaction == HissatsuHitReactionType.CycloneBlown)
            {
                _jumpVerticalVel = Mathf.Max(_jumpVerticalVel, 3.6f);
            }

            if (visualRig != null)
                visualRig.TriggerHissatsuHitReaction(reaction, Mathf.Clamp(stunDuration, 0.85f, 2.5f));

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.SpawnOpponentHitReactionVfx(transform, reaction, themeColor, stunDuration);
        }

        public void GrantSkyPassReceiverBoost(float duration = 1.85f, float speedMult = 1.26f)
        {
            _hissatsuBuffTimer = Mathf.Max(_hissatsuBuffTimer, duration);
            _hissatsuSpeedMult = Mathf.Max(_hissatsuSpeedMult, speedMult);
        }

        /// <summary>
        /// FIFA 슛 페이크(D→S)에 속아 잠시 역동작 경직
        /// </summary>
        public void ApplyFakeShotFreeze(float duration = 0.45f)
        {
            _stunTimer = Mathf.Max(_stunTimer, duration);
            _planarVelocity *= 0.25f;
        }

        /// <summary>
        /// FIFA 수비 시 [Q] 홀드: 2차 협력 수비(Second-Man Press) 지시
        /// </summary>
        public void SetSecondManPressActive(bool active, SoccerPlayerController targetCarrier)
        {
            _secondManPressActive = active && isAI && targetCarrier != null;
            _secondManPressTarget = _secondManPressActive ? targetCarrier : null;
        }

        /// <summary>
        /// FIFA [E+C] 슈퍼 캔슬: 모든 슛 차징·패스 자동보정·침투 락을 즉시 해제하고 100% 수동 조작으로 복귀!
        /// </summary>
        public void TriggerSuperCancel()
        {
            ResetCloneComboState();
            ResetFireTornadoComboState();
            _isChargingShot = false;
            _shotCharge01 = 0f;
            _chargingFinesse = false;
            _finesseShotRequested = false;
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _incomingPassAssistTimer = 0f;
            _incomingPassSender = null;
            _incomingPassIsThrough = false;
            _hasIncomingCross = false;
            _incomingCrossTimer = 0f;
            _qInfiltrateRunTimer = 0f;
        }

        /// <summary>
        /// 프리킥 세트피스 중 키커(인간 플레이어)의 자유로운 360도 마우스 시선 회전 및 포켓몬고 드래그 트래킹 지원
        /// </summary>
        public void UpdateFreeKickHumanLookAndAim(float dt, bool lockLookForCurveDrag)
        {
            if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null && !lockLookForCurveDrag)
            {
                Vector2 md = Mouse.current.delta.ReadValue();
                if (md.sqrMagnitude > 0.0001f)
                {
                    FirstPersonYaw += md.x * 0.14f;
                    FirstPersonEulerPitch = Mathf.Clamp(FirstPersonEulerPitch - md.y * 0.14f, -45f, 52f);
                }
            }

            if (ReadBallFocusHeld() && ball != null)
            {
                Vector3 toGoal = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 1.4f, 0f) - GetFirstPersonEyePosition();
                Vector3 flat = new Vector3(toGoal.x, 0f, toGoal.z);
                if (flat.sqrMagnitude > 0.01f)
                    FirstPersonYaw = Mathf.LerpAngle(FirstPersonYaw, Quaternion.LookRotation(flat.normalized).eulerAngles.y, dt * 10f);
            }

            transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
            UpdateAimTarget();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_tackleCooldown > 0f) _tackleCooldown -= dt;
            if (_flickCooldown > 0f) _flickCooldown -= dt;
            if (_passCooldown > 0f) _passCooldown -= dt;
            if (_aiEvasiveDribbleTimer > 0f) _aiEvasiveDribbleTimer -= dt;
            if (_aiEvasiveDribbleCooldown > 0f) _aiEvasiveDribbleCooldown -= dt;
            if (_aiTackleReadCooldown > 0f) _aiTackleReadCooldown -= dt;
            if (_autoContactBargeCooldown > 0f) _autoContactBargeCooldown -= dt;
            if (_dashStealCooldown > 0f) _dashStealCooldown -= dt;
            if (_shoulderBargeCooldown > 0f) _shoulderBargeCooldown -= dt;
            if (_aiShieldOrbitTimer > 0f) _aiShieldOrbitTimer -= dt;
            if (!IsShieldingBall)
            {
                _hasShieldAnchor = false;
                _shieldBalance01 = Mathf.MoveTowards(_shieldBalance01, 1.0f, 0.55f * dt);
                _shieldPressure01 = Mathf.MoveTowards(_shieldPressure01, 0f, 3.2f * dt);
                if (visualRig != null)
                    visualRig.SetShieldingStance(false, 0f);
            }
            else
            {
                _shieldPressure01 = Mathf.MoveTowards(_shieldPressure01, 0f, 1.4f * dt);
            }
            if (_cloneShotCooldown > 0f) _cloneShotCooldown -= Time.unscaledDeltaTime;
            if (_fireTornadoCooldown > 0f) _fireTornadoCooldown -= Time.unscaledDeltaTime;
            if (_hissatsuCooldownTimer > 0f) _hissatsuCooldownTimer = Mathf.Max(0f, _hissatsuCooldownTimer - dt);
            if (_hissatsuBuffTimer > 0f)
            {
                _hissatsuBuffTimer -= dt;
                if (_hissatsuBuffTimer <= 0f)
                    _hissatsuSpeedMult = 1f;
            }
            if (_hissatsuWallBarrierTimer > 0f)
            {
                _hissatsuWallBarrierTimer -= dt;
                CheckActiveHissatsuWallBarrier();
            }
            if (_shotPowerFlashTimer > 0f)
            {
                _shotPowerFlashTimer -= Time.unscaledDeltaTime;
                if (_shotPowerFlashTimer <= 0f)
                    _lastShotPowerFlash01 = 0f;
            }
            UpdateStamina(dt);
            if (_spaceDoubleTapWindow > 0f) _spaceDoubleTapWindow -= Time.unscaledDeltaTime;
            if (_incomingCrossTimer > 0f)
            {
                _incomingCrossTimer -= dt;
                if (_incomingCrossTimer <= 0f)
                    _hasIncomingCross = false;
            }
            if (_incomingPassAssistTimer > 0f)
            {
                _incomingPassAssistTimer -= dt;
                if (_incomingPassAssistTimer <= 0f)
                {
                    _incomingPassSender = null;
                    _autoSwitchToMeOnTouch = false;
                    _incomingPassIsThrough = false;
                }
            }
            if (_qInfiltrateRunTimer > 0f)
            {
                if (ball != null && ball.CurrentOwner != null && ball.CurrentOwner.attackingGoalSign != attackingGoalSign)
                    _qInfiltrateRunTimer = 0f;
                else
                    _qInfiltrateRunTimer -= isAI ? dt : (dt * 0.25f);
            }
            if (_callShortTimer > 0f)
            {
                _callShortTimer -= dt;
                if (_callShortTimer <= 0f) _callShortCaller = null;
            }
            if (_offsideTrapTimer > 0f) _offsideTrapTimer -= dt;
            if (_teamPressTimer > 0f) _teamPressTimer -= dt;
            if (_dummyLetBallRunTimer > 0f) _dummyLetBallRunTimer -= dt;
            if (_wallJumpTimer > 0f) _wallJumpTimer -= dt;
            if (_wallBlockWindowTimer > 0f)
            {
                _wallBlockWindowTimer -= dt;
                CheckWallDeflection();
            }

            if (visualRig != null && visualRig.IsReplayPoseOverride)
            {
                if (_groundBallArrowRoot != null && _groundBallArrowRoot.gameObject.activeSelf)
                    _groundBallArrowRoot.gameObject.SetActive(false);
                return;
            }

            UpdateVerticalJumpPhysics(dt);
            RefreshNearestOpponent();
            UpdateAimTarget();
            UpdateGroundBallArrowVisual();
            if (!isAI && visualRig != null && _controlsEnabled)
                visualRig.UpdateControlDirectionArrow(ReadMoveInput(), transform.forward);

            if (!_controlsEnabled)
            {
                if (_planarVelocity.sqrMagnitude > 0.01f)
                {
                    _planarVelocity = Vector3.Lerp(_planarVelocity, Vector3.zero, dt * 6f);
                    MovePlanarWithBounds(_planarVelocity * dt);
                }
                if (visualRig != null)
                {
                    visualRig.SetPhysicalDuelContact(false, 0f, 0f, 0f, false);
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, dt);
                }
                return;
            }

            if (_isInCloneShotRoutine || _isInFireTornadoRoutine || _isPerformingHissatsuRoutine)
                return;

            if (_isInAcrobaticRoutine)
            {
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, Time.unscaledDeltaTime);
                return;
            }

            // 실시간 오버헤드킥 / 아크로바틱 가능 자세 체크 (1인칭 플레이어는 마우스 에임이 공에 가 있을 때만 발동!)
            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            bool holdingAcroMod = !isAI && (_jumpHeightOffset > 0.25f || ReadHoldAcrobaticPosture());
            IsAimingAtBall = true;
            bool inRangeAny = ShotCalculator.CheckAcrobaticOpportunity(this, ball, goalCenter, holdingAcroMod, out ShotType acroType, requireMouseAimOnBall: false);
            CanDoAcrobaticNow = inRangeAny;
            IsBallInAcrobaticRangeWithoutAim = false;
            AvailableAcrobaticType = acroType;

            if (_stunTimer > 0f)
            {
                _stunTimer -= dt;
                float dragRate = _hissatsuKnockbackSliding ? 2.6f : 7.0f;
                _planarVelocity = Vector3.Lerp(_planarVelocity, Vector3.zero, dt * dragRate);
                MovePlanarWithBounds(_planarVelocity * dt);
                ResolveBodyJostleWithAllPlayers(dt);
                if (_stunTimer <= 0f) _hissatsuKnockbackSliding = false;
                if (visualRig != null)
                {
                    visualRig.SetPhysicalDuelContact(false, 0f, 0f, 0f, false);
                    visualRig.UpdateProceduralAnimation(_planarVelocity, false, dt);
                }
                return;
            }

            if (_activeTackleTimer > 0f)
            {
                _activeTackleTimer -= dt;
                float slideDrag = _activeTackleIsSlide ? 2.35f : 7.4f;
                _planarVelocity = Vector3.Lerp(_planarVelocity, Vector3.zero, dt * slideDrag);
                MovePlanarWithBounds(_planarVelocity * dt);
                // 몸통 관통 방지 먼저 적용 후 3D 다리/공 접촉 판정!
                ResolveBodyJostleWithAllPlayers(dt);
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(_planarVelocity, false, dt);

                // 실제 3D 뻗은 다리·발끝 본 위치가 갱신된 직후 공/상대 다리 접촉을 정밀 판정!
                EvaluateActiveTackleLegAndBallContact();
                return;
            }

            if (isAI)
                UpdateAI(dt, goalCenter);
            else
                UpdateHumanInput(dt, goalCenter);

            ResolveBodyJostleWithAllPlayers(dt);
            UpdateBallPossessionAndDribble(dt);
        }

        private void UpdateStamina(float dt)
        {
            if (!_controlsEnabled)
                return;

            // 한 판(180초) 전체 동안 충분히 사용하면서 서서히 줄어드는 FIFA식 누적 스테미나!
            float speed = _planarVelocity.magnitude;
            float physNorm = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.physical) : 0.6f;
            bool sprintingOrDash = IsSprintingNow || _blitzDashTimer > 0f;

            if (sprintingOrDash)
            {
                // 질주 시 60초 연속 달려도 약 30~40%만 소모되도록 넉넉하게 설정, 최대치도 서서히 감소
                float drain = Mathf.Lerp(0.0070f, 0.0044f, physNorm) * dt;
                float capDrain = Mathf.Lerp(0.0042f, 0.0025f, physNorm) * dt;
                _stamina01 -= drain;
                _staminaMatchCap -= capDrain;
            }
            else if (speed > 0.65f)
            {
                // 일반 조깅은 경기 전체에 걸쳐 아주 미세하게만 피로 누적
                float jogDrain = Mathf.Lerp(0.0013f, 0.0007f, physNorm) * dt;
                float capDrain = Mathf.Lerp(0.0008f, 0.00045f, physNorm) * dt;
                _stamina01 -= jogDrain;
                _staminaMatchCap -= capDrain;
            }
            else
            {
                // 멈춰 서거나 걸을 때는 현재 경기 누적 상한(_staminaMatchCap)까지만 소폭 숨 고르기 회복
                _stamina01 = Mathf.MoveTowards(_stamina01, _staminaMatchCap, 0.014f * dt);
            }

            _staminaMatchCap = Mathf.Clamp(_staminaMatchCap, 0.14f, 1.0f);
            _stamina01 = Mathf.Clamp(_stamina01, 0.04f, _staminaMatchCap);
        }

        private float GetStaminaSprintFactor()
        {
            // 스테미나가 25% 이하로 많이 떨어졌을 때만 최고 질주 속도를 부드럽게 소폭 감속 (최저 86%)
            return Mathf.Lerp(0.86f, 1.0f, Mathf.InverseLerp(0.04f, 0.25f, _stamina01));
        }

        private void ResetPassChargeState()
        {
            _isChargingPass = false;
            _passCharge01 = 0f;
            _chargingPassKind = PassChargeKind.None;
            _passChargeDriven = false;
            _passChargeOneTwo = false;
            _passChargeEarlyCross = false;
        }

        private void RecordShotPowerFlash(float power01, bool isCurve)
        {
            _lastShotPowerFlash01 = Mathf.Clamp01(power01);
            _lastShotPowerWasCurve = isCurve;
            _lastShotPowerWasPass = false;
            _shotPowerFlashTimer = 0.72f;
        }

        private void RecordPassPowerFlash(float power01)
        {
            _lastShotPowerFlash01 = Mathf.Clamp01(power01);
            _lastShotPowerWasCurve = false;
            _lastShotPowerWasPass = true;
            _shotPowerFlashTimer = 0.56f;
        }

        private void UpdateVerticalJumpPhysics(float dt)
        {
            if (_jumpHeightOffset > 0f || _jumpVerticalVel != 0f)
            {
                _jumpHeightOffset += _jumpVerticalVel * dt;
                _jumpVerticalVel -= 20.5f * dt;

                if (_jumpHeightOffset <= 0f)
                {
                    _jumpHeightOffset = 0f;
                    _jumpVerticalVel = 0f;
                }
            }

            if (visualRig != null)
                visualRig.SetJumpHeightOffset(_jumpHeightOffset);

            // 점프 중 공중 패스/크로스 자동 점프 인터셉트 (슈팅이나 아크로바틱 동작 중이 아닐 때)
            if (_controlsEnabled && _jumpHeightOffset > 0.22f && !_isInAcrobaticRoutine && !_isChargingShot &&
                ball != null && ball.CurrentOwner == null && ball.CanBeClaimedBy(this))
            {
                float h = ball.HeightAboveGround;
                if (h >= 0.72f && h <= 2.95f && ball.Rb.linearVelocity.magnitude < 27.5f && ball.LastTouchPlayer != this)
                {
                    float planarDist = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(ball.transform.position.x, ball.transform.position.z));

                    if (planarDist <= 1.38f)
                    {
                        SoccerPlayerController prevLastTouch = ball.LastTouchPlayer;
                        bool interceptedOpponent = prevLastTouch != null && prevLastTouch.attackingGoalSign != attackingGoalSign;
                        bool shouldSwitchOnTouch = isAI && (
                            _autoSwitchToMeOnTouch ||
                            (prevLastTouch != null && !prevLastTouch.isAI && prevLastTouch != this && prevLastTouch.attackingGoalSign == attackingGoalSign));

                        _incomingPassAssistTimer = 0f;
                        _incomingPassSender = null;
                        _autoSwitchToMeOnTouch = false;
                        _incomingPassIsThrough = false;
                        ball.SetOwner(this);

                        if (shouldSwitchOnTouch)
                        {
                            OnHumanPassExecuted?.Invoke(this);
                            string myName = Profile != null ? Profile.playerName : "동료 선수";
                            OnShotFeedback?.Invoke($"⚽ [패스 연결 완료!] {myName} 선수가 공을 이어받아 조작 전환!", false);
                        }
                        else if (!isAI && interceptedOpponent)
                        {
                            OnShotFeedback?.Invoke("🦘 [점프 인터셉트!] 공중볼을 점프로 깔끔하게 낚아챘습니다!", false);
                        }
                    }
                }
            }
        }

        public void TriggerManualJump()
        {
            if (_jumpHeightOffset > 0.08f) return;
            float acroNorm = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.acrobatics) : 0.6f;
            _jumpVerticalVel = Mathf.Lerp(6.1f, 7.0f, acroNorm);
        }

        /// <summary>
        /// 1인칭 플레이어의 마우스 에임(화면 중앙 조준선)이 현재 공 위에 정확히 올라가 있는지 판정
        /// </summary>
        public bool CheckMouseAimOnBall()
        {
            if (isAI) return true;
            if (ball == null) return false;

            Vector3 eye = GetFirstPersonEyePosition();
            Vector3 aimDir = GetFirstPersonAimDirection();
            if (aimDir.sqrMagnitude < 0.0001f)
                return false;
            aimDir.Normalize();

            Vector3 toBall = ball.transform.position - eye;
            float dist3D = toBall.magnitude;
            if (dist3D < 0.05f)
                return true;

            // 공이 카메라 정면 시야 쪽에 있어야 함 (등 뒤나 옆이면 발동 안 됨)
            float proj = Vector3.Dot(toBall, aimDir);
            if (proj <= 0.05f)
                return false;

            Vector3 closestOnRay = eye + aimDir * proj;
            float perpDist = Vector3.Distance(closestOnRay, ball.transform.position);
            float angleDeg = Vector3.Angle(aimDir, toBall);

            // 공 반지름(0.35m) + 공중 타격 에임 판정 반경(총 0.58~0.72m) 이내에 마우스 에임이 들어왔을 때만 true!
            float allowedRadius = Mathf.Lerp(0.72f, 0.56f, Mathf.InverseLerp(1.2f, 4.0f, dist3D));
            return perpDist <= allowedRadius && angleDeg <= 19.5f;
        }

        public bool CanDoJumpHeaderNow()
        {
            if (ball == null || ball.CurrentOwner == this) return false;

            float hScale = Profile != null ? Profile.HeightScale : 1f;
            float headY = 1.54f * hScale;
            float h = ball.HeightAboveGround;
            if (Mathf.Abs(h - headY) > 0.52f) return false;

            float planarDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));

            return planarDist <= 1.80f;
        }

        public void ExecuteHeaderShot()
        {
            if (ball == null) return;

            _isChargingShot = false;
            _isDraggingCurveShot = false;
            _hasIncomingCross = false;
            _incomingCrossTimer = 0f;
            IsHeadering = true;

            if (visualRig != null)
                visualRig.TriggerHeader(0.56f);

            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Vector3 toGoal = goalCenter - transform.position;
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude > 0.01f && isAI)
                transform.rotation = Quaternion.LookRotation(toGoal.normalized, Vector3.up);

            ComputedShotResult result = ShotCalculator.ComputeHeaderShot(this, ball, targetGoalkeeper, attackingGoalSign);
            ball.LaunchShot(
                result.metadata,
                result.launchVelocity,
                result.magnusAcceleration,
                result.curveDuration,
                result.spinAngularVelocity);

            if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.TriggerShotImpactVfx(
                    ball.transform.position,
                    ball,
                    result.launchVelocity.normalized,
                    result.metadata.vfxType,
                    isAcrobatic: true);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(isAI ? 0.20f : 0.30f, 0.26f);

            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.30f);

            OnShotFeedback?.Invoke(result.feedbackSummary, false);
            IsHeadering = false;
        }

        /// <summary>
        /// 스페이스 두 번(Space × 2): 순식간에 돌진해서 공을 뺏는 전광석화 돌진 탈취(Blitz Dash Steal)!
        /// </summary>
        private void StartBlitzDashSteal()
        {
            if (ball == null) return;

            _dashStealCooldown = 2.15f;
            _jumpHeightOffset = 0f;
            _jumpVerticalVel = 0f;
            if (visualRig != null)
                visualRig.SetJumpHeightOffset(0f);

            _blitzDashTargetPlayer = null;
            Vector3 targetWorld = transform.position + transform.forward * 4.2f;

            // 1순위: 조준한 상대 / 돌진 후보 상대 (과도한 워프 방지를 위해 합리적 사거리 8.2m로 조정)
            SoccerPlayerController candOpp = (CurrentAimTargetType == AimTargetType.Opponent && CurrentAimTargetPlayer != null)
                ? CurrentAimTargetPlayer
                : BlitzDashCandidateTarget;

            if (candOpp != null && Vector3.Distance(transform.position, candOpp.transform.position) <= 8.2f &&
                (ball.CurrentOwner == candOpp || Vector3.Distance(candOpp.transform.position, ball.transform.position) <= 3.0f))
            {
                _blitzDashTargetPlayer = candOpp;
                targetWorld = candOpp.transform.position;
            }
            else if (ball.CurrentOwner != null && ball.CurrentOwner.attackingGoalSign != attackingGoalSign &&
                     Vector3.Distance(transform.position, ball.CurrentOwner.transform.position) <= 8.2f)
            {
                // 2순위: 현재 볼을 소유한 상대 선수에게 돌진!
                _blitzDashTargetPlayer = ball.CurrentOwner;
                targetWorld = ball.CurrentOwner.transform.position;
            }
            else if (ball.CurrentOwner == null && Vector3.Distance(transform.position, ball.transform.position) <= 8.2f)
            {
                // 3순위: 루즈볼을 향해 돌진!
                targetWorld = ball.transform.position;
            }

            Vector3 dir = targetWorld - transform.position;
            dir.y = 0f;
            float dist = dir.magnitude;
            if (dist < 0.05f)
            {
                dir = transform.forward;
                dist = 3.8f;
            }
            else
            {
                dir /= dist;
            }

            float baseTop = Profile != null ? Profile.EffectiveTopSpeed : 8.0f;
            _jumpHeightOffset = 0f;
            _jumpVerticalVel = 0f;
            _blitzDashDir = dir;
            _blitzDashTimer = 0.30f;
            _blitzDashSpeed = Mathf.Clamp(baseTop * 1.62f, 12.8f, 15.6f);

            if (!isAI)
            {
                float dashYaw = Quaternion.LookRotation(_blitzDashDir, Vector3.up).eulerAngles.y;
                FirstPersonYaw = Mathf.LerpAngle(FirstPersonYaw, dashYaw, 0.72f);
                transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
            }

            if (visualRig != null)
            {
                visualRig.SetJumpHeightOffset(0f);
                visualRig.TriggerBlitzDash(0.30f);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerBlitzDashFov(0.24f);

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.TriggerDashBurstVfx(transform.position + Vector3.up * 0.65f, _blitzDashDir, isHeavyBlitz: true);
        }

        private void UpdateActiveBlitzDash(float dt)
        {
            _blitzDashTimer -= dt;

            // 이동 중 실시간으로 공 또는 볼 소유자 위치 추적 보정!
            if (ball != null)
            {
                Vector3 chasePoint = (_blitzDashTargetPlayer != null && ball.CurrentOwner == _blitzDashTargetPlayer)
                    ? _blitzDashTargetPlayer.transform.position
                    : ball.transform.position;

                Vector3 toTarget = chasePoint - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.04f)
                {
                    float trackRate = (_blitzDashTargetPlayer != null && _blitzDashTargetPlayer.IsPerformingEvasiveDribble) ? 3.2f : 6.5f;
                    _blitzDashDir = Vector3.Slerp(_blitzDashDir, toTarget.normalized, dt * trackRate).normalized;
                    if (!isAI)
                    {
                        float wantYaw = Quaternion.LookRotation(_blitzDashDir, Vector3.up).eulerAngles.y;
                        FirstPersonYaw = Mathf.LerpAngle(FirstPersonYaw, wantYaw, dt * 12f);
                        transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
                    }
                }
            }

            float baseTop = Profile != null ? Profile.EffectiveTopSpeed : 8.0f;
            float dashProgress = Mathf.Clamp01(_blitzDashTimer / 0.30f);
            float currentDashSpeed = Mathf.Lerp(baseTop * 0.92f, _blitzDashSpeed, dashProgress);

            _planarVelocity = _blitzDashDir * currentDashSpeed;
            MovePlanarWithBounds(_planarVelocity * dt);

            if (visualRig != null)
                visualRig.UpdateProceduralAnimation(_planarVelocity, true, dt);

            if (ball == null || ball.IsHeldByGoalkeeper || ball.IsLockedForCinematic) return;

            float planarDistToBall = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));

            SoccerPlayerController prevOwner = ball.CurrentOwner;
            float stealRadius = (prevOwner != null && prevOwner.IsPerformingEvasiveDribble) ? 1.08f : 1.62f;

            // 돌진 도중 공 반경 내 진입 시 볼 탈취 (단, 상대가 순간 탈압박 드리블로 꺾어 피하면 빗나갈 수 있음!)
            if (planarDistToBall <= stealRadius && ball.HeightAboveGround <= 2.15f)
            {
                if (prevOwner != null && prevOwner.attackingGoalSign == attackingGoalSign)
                    return; // 같은 팀 동료의 공은 뺏지 않음

                string stolenFromName = "루즈볼";
                if (prevOwner != null && prevOwner != this)
                {
                    stolenFromName = prevOwner.Profile != null ? prevOwner.Profile.playerName : "상대 선수";
                    prevOwner.ApplyBriefStumble(_blitzDashDir * 3.8f + transform.right * 1.2f, 0.56f);
                    ball.ReleaseFromOwner(prevOwner, 0.65f);
                }

                ball.SetOwner(this);
                _blitzDashTimer = 0f;

                // 탈취 직후 상대 골문을 향해 자연스럽게 치고 나갈 수 있도록 탄력 유지
                float exitSpeed = Profile != null ? Profile.EffectiveTopSpeed * 0.92f : 7.8f;
                _planarVelocity = transform.forward * exitSpeed;

                if (ImpactVfxManager.Instance != null)
                    ImpactVfxManager.Instance.TriggerDashBurstVfx(ball.transform.position + Vector3.up * 0.4f, transform.forward, isHeavyBlitz: true);

                if (DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.24f, 0.22f);

                if (!isAI)
                {
                    string msg = prevOwner != null
                        ? $"⚡ [순간 돌진 탈취!!] 전광석화 대시로 {stolenFromName} 선수의 공을 순식간에 뺏었습니다!"
                        : "⚡ [순간 돌진 회수!] 초고속 대시로 루즈볼을 단숨에 선점했습니다!";
                    OnShotFeedback?.Invoke(msg, false);
                }
            }
        }

        /// <summary>
        /// 태클 외 추가 탈취 수단 [F키]: 어깨 밀치기 / 피지컬 몸싸움 볼 탈취 (반칙 위험 없는 정당한 바디체크!)
        /// </summary>
        private void PerformShoulderBargeSteal()
        {
            if (ball == null || ball.IsHeldByGoalkeeper || ball.IsLockedForCinematic) return;
            _shoulderBargeCooldown = 1.05f;

            SoccerPlayerController targetOpp = (CurrentAimTargetType == AimTargetType.Opponent && CurrentAimTargetPlayer != null)
                ? CurrentAimTargetPlayer
                : opponent;

            Vector3 pressDir = transform.forward;
            float sideSign = 1f;
            float distToTarget = 99f;
            if (targetOpp != null)
            {
                Vector3 toOpp = targetOpp.transform.position - transform.position;
                toOpp.y = 0f;
                distToTarget = toOpp.magnitude;
                if (distToTarget <= 4.2f && toOpp.sqrMagnitude > 0.01f)
                {
                    pressDir = toOpp / distToTarget;
                    sideSign = Vector3.Dot(pressDir, transform.right) >= 0f ? 1f : -1f;
                    if (!isAI)
                    {
                        float yaw = Quaternion.LookRotation(pressDir, Vector3.up).eulerAngles.y;
                        FirstPersonYaw = Mathf.LerpAngle(FirstPersonYaw, yaw, 0.50f);
                        transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
                    }
                }
            }

            // 상대 몸통을 뚫고 날아가지 않도록 근접 시에는 어깨 옆으로 파고드는 제어된 임팩트 속도 적용!
            float surgeSpeed = distToTarget > 1.35f ? 6.4f : Mathf.Lerp(2.4f, 4.6f, Mathf.InverseLerp(0.85f, 1.35f, distToTarget));
            _planarVelocity = pressDir * surgeSpeed;
            if (visualRig != null)
            {
                visualRig.TriggerShoulderBarge(sideSign, 0.40f);
                visualRig.TriggerPhysicalDuelPulse(0.88f);
            }

            float planarDistToBall = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));

            SoccerPlayerController owner = ball.CurrentOwner;
            if (owner != null && owner != this && owner.attackingGoalSign != attackingGoalSign)
            {
                float distToCarrier = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(owner.transform.position.x, owner.transform.position.z));

                if (distToCarrier <= 2.25f)
                {
                    if (owner.IsHissatsuDribbleActive || owner.IsPerformingAcrobatic) return; // 필살 드리블·필살 슛 차징 중에는 절대 탈취 불가!
                    string oppName = owner.Profile != null ? owner.Profile.playerName : "상대 선수";
                    float bargePower = owner.IsShieldingBall ? 0.85f : 0.96f;
                    bool wonBall = owner.ReceivePhysicalBodyContest(this, pressDir, bargePower01: bargePower, allowSteal: true);

                    if (wonBall)
                    {
                        if (!isAI)
                            OnShotFeedback?.Invoke($"🛡️ [어깨 몸싸움 탈취!] 정당한 피지컬 경합으로 {oppName}의 볼을 깔끔하게 뺏었습니다!", false);
                    }
                    else if (!isAI)
                    {
                        OnShotFeedback?.Invoke("💢 몸싸움 경합! 상대 버티기가 강합니다 — 계속 밀어붙이거나 타이밍을 노려보세요!", false);
                    }
                    return;
                }
            }
            else if (owner == null && planarDistToBall <= 2.35f && ball.HeightAboveGround <= 1.5f)
            {
                ball.SetOwner(this);
                if (!isAI)
                    OnShotFeedback?.Invoke("🛡️ 몸을 던진 경합으로 루즈볼을 차지했습니다!", false);
            }
        }

        /// <summary>
        /// 포켓몬고 볼 스핀 / 드래그 제스처 기반 커브 바이어스 산출 (-1.55 좌측 감기 ~ +1.55 우측 감기, 0 = 직선 파워슛)
        /// </summary>
        public float ComputeCurrentDragCurveBias()
        {
            if (!_isDraggingCurveShot) return 0f;

            float absDispX = Mathf.Abs(_dragCursorOffset.x);
            float absVelX = Mathf.Abs(_peakSwipeVelX);
            float absSpin = Mathf.Abs(_circularSpinMomentum);

            // 1) 좌우로 빠르게 드래그/스와이프한 경우 또는 20px 이상 옆으로 당긴 경우 또는 포켓몬고처럼 원을 그리며 스핀을 준 경우!
            bool triggeredBySwipe = absDispX >= 18f || absVelX >= 280f;
            bool triggeredByCircleSpin = absSpin >= 850f;

            if (!triggeredBySwipe && !triggeredByCircleSpin)
                return 0f;

            float dirSign;
            if (absDispX >= 14f)
                dirSign = Mathf.Sign(_dragCursorOffset.x);
            else if (absVelX >= 200f)
                dirSign = Mathf.Sign(_peakSwipeVelX);
            else
                dirSign = Mathf.Sign(_circularSpinMomentum);

            float dispStrength = Mathf.InverseLerp(16f, 95f, absDispX);
            float velStrength = Mathf.InverseLerp(220f, 1350f, absVelX);
            float spinStrength = Mathf.InverseLerp(600f, 3200f, absSpin);

            float combined01 = Mathf.Clamp01(Mathf.Max(dispStrength, velStrength * 0.95f) + spinStrength * 0.35f);
            return dirSign * Mathf.Lerp(0.82f, 1.55f, combined01);
        }

        public void BeginExternalCurveDragTracking()
        {
            _isDraggingCurveShot = true;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _dragDuration = 0f;
        }

        public void UpdateExternalCurveDragTracking(float dt)
        {
            if (!_isDraggingCurveShot) return;
            _dragDuration += dt;
            _peakSwipeVelX = Mathf.MoveTowards(_peakSwipeVelX, 0f, dt * 1600f);

            if (Mouse.current != null)
            {
                Vector2 md = Mouse.current.delta.ReadValue();
                Vector2 prev = _dragCursorOffset;
                _dragCursorOffset += md;
                if (_dragCursorOffset.magnitude > 170f)
                    _dragCursorOffset = _dragCursorOffset.normalized * 170f;

                float instVelX = md.x / Mathf.Max(0.004f, dt);
                if (Mathf.Abs(instVelX) > Mathf.Abs(_peakSwipeVelX))
                    _peakSwipeVelX = instVelX;

                // 포켓몬고 몬스터볼 원형 스핀 감지 (외적 누적)
                float crossZ = prev.x * _dragCursorOffset.y - prev.y * _dragCursorOffset.x;
                _circularSpinMomentum = Mathf.Clamp(_circularSpinMomentum * 0.96f + crossZ * 0.35f, -4500f, 4500f);
            }
        }

        public float EndExternalCurveDragTracking()
        {
            float bias = ComputeCurrentDragCurveBias();
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            return bias;
        }

        private void UpdateHumanInput(float dt, Vector3 goalCenter)
        {
            // 순간 돌진 탈취 / 킬러 슬라이드 진행 중에는 전용 대시 물리 우선 수행!
            if (_hissatsuKillerSlideTimer > 0f)
            {
                UpdateActiveKillerSlide(dt);
                return;
            }
            if (_blitzDashTimer > 0f)
            {
                UpdateActiveBlitzDash(dt);
                return;
            }

            Vector2 moveInput = ReadMoveInput();
            if (moveInput.sqrMagnitude > 0.04f)
            {
                _lastBroadcastAimDir = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
                _lastBroadcastAimTime = Time.time;
            }
            bool sprinting = ReadSprint(); // E 키 = 달리기(질주)

            bool shootPressed = ReadShootPressedThisFrame();
            bool shootHeld = ReadShootHeld();
            bool shootReleased = ReadShootReleasedThisFrame();

            bool passPressed = ReadPassPressedThisFrame();
            bool throughWPressed = ReadThroughPassWPressedThisFrame();
            bool lobAPressed = ReadLobAPressedThisFrame();
            bool tackleRPressed = ReadTackleRPressedThisFrame();
            Keyboard kbCur = Keyboard.current;
            bool qHeld = kbCur != null && kbCur.qKey.isPressed;
            bool zHeld = ReadHoldZ();
            bool cHeld = kbCur != null && kbCur.cKey.isPressed;
            if (kbCur != null && kbCur.qKey.wasPressedThisFrame)
                _qUsedAsModifier = false;
            if (kbCur != null && kbCur.zKey.wasPressedThisFrame)
                _zUsedAsModifier = false;
            bool flickQReleasedUnused = kbCur != null && kbCur.qKey.wasReleasedThisFrame && !_qUsedAsModifier;
            bool zReleasedUnused = kbCur != null && kbCur.zKey.wasReleasedThisFrame && !_zUsedAsModifier;
            bool knockShiftHeld = ReadKnockOnBurstHeld();
            bool spacePressed = ReadJumpOrDashSpacePressedThisFrame(); // Space = 스탠딩 태클(수비) / 점프
            bool shoulderBargePressed = ReadShoulderBargePressedThisFrame(); // F키 = 어깨 몸싸움 볼 탈취!

            bool hasBall = ball != null && ball.CurrentOwner == this;
            float groundDistToBall = ball != null
                ? Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(ball.transform.position.x, ball.transform.position.z))
                : 999f;
            bool attackingBallInFlight = ball != null && ball.IsAttackingTeamInFlight(attackingGoalSign);
            bool nearPlayableGroundBall = ball != null
                && ball.CurrentOwner == null
                && ((!ball.IsAirborne && groundDistToBall <= 2.05f)
                    || (attackingBallInFlight && ball.HeightAboveGround <= 0.72f && groundDistToBall <= 2.45f));
            // 공격팀 발에서 공이 떨어졌어도 완전히 바닥에 떨어져 정착하거나 상대팀에게 가기 전까지는 공격 조작 모드 유지!
            bool offBallOrDefense = !hasBall && !nearPlayableGroundBall && !attackingBallInFlight && !CanDoAcrobaticNow && !CanDoJumpHeaderNow();

            // FIFA [E+C] 슈퍼 캔슬 (공격/루즈볼 중 모든 자동 보정·슛 차징 즉시 취소!)
            if (sprinting && cHeld && (_isChargingShot || _incomingPassAssistTimer > 0f || _hasIncomingCross || _clonePendingFirstDShot || _fireTornadoComboWaitingSecondZD))
            {
                TriggerSuperCancel();
            }

            // FIFA 상태 플래그 계산:
            // - 공격 [C] 홀드: 정교한 드리블 / 등지기 키핑 (Shielding & Close Control)
            // - 수비 [C] 홀드: 자키 수비 (Jockey) / [E+C]: 스피드 자키 (Sprint Jockey)
            // - 수비 [D] 홀드(상대 볼 소유자 거리 > 2.2m): 자동 대인 압박 추격 (Contain)
            IsShieldingBall = hasBall && cHeld && !sprinting;
            IsJockeying = offBallOrDefense && cHeld;
            SoccerPlayerController oppCarrierForContain = (ball != null && ball.CurrentOwner != null && ball.CurrentOwner.attackingGoalSign != attackingGoalSign)
                ? ball.CurrentOwner
                : null;
            float distToOppCarrier = oppCarrierForContain != null
                ? Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(oppCarrierForContain.transform.position.x, oppCarrierForContain.transform.position.z))
                : 999f;
            IsContainingOpponent = offBallOrDefense && shootHeld && oppCarrierForContain != null && distToOppCarrier > 2.2f && !IsJockeying;

            // 1. 카메라 시점에 따른 논-슬립 FIFA 이동 (자키 / 정교한 등지기 / 자동 대인 추격 / 슛 페이크 컷 반영!)
            bool isBroadcastView = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
            if (isBroadcastView)
                ApplyThirdPersonBroadcastMovement(moveInput, sprinting, dt);
            else
                ApplyFirstPersonMovementAndLook(moveInput, sprinting, dt);

            // 1-A. FIFA [D → S] 슛 페이크 / [A → S] 크로스 페이크 (차징 중 S 누르면 즉시 캔슬 + 급선회 돌파 & 수비 역동작!)
            if (passPressed && (_isChargingShot || (_isChargingPass && _chargingPassKind == PassChargeKind.LobCross)) && (hasBall || nearPlayableGroundBall))
            {
                bool wasCrossFake = !_isChargingShot && _isChargingPass && _chargingPassKind == PassChargeKind.LobCross;
                ResetPassChargeState();
                _pendingDrivenShotTimer = 0f;
                PerformFakeShotCancel(moveInput);
                RaiseFifaQuickCallout(wasCrossFake ? "크로스 페이크! [A→S]" : "슛 페이크! [D→S]", new Color(1.0f, 0.84f, 0.24f));
                return;
            }

            // 1-B. FC 온라인 공식 [D + D] 드리븐 슛(낮게 깔아차기) / [Z + D + D] 감기는 드리븐 슛 대기 창 처리!
            if (_pendingDrivenShotTimer > 0f)
            {
                if (!hasBall && !nearPlayableGroundBall)
                {
                    _pendingDrivenShotTimer = 0f;
                }
                else if (shootPressed)
                {
                    // [D + D] 두 번째 D 입력 감지 -> 즉시 낮고 빠른 드리븐 슛 발사!!
                    _pendingDrivenShotTimer = 0f;
                    _shotCharge01 = _pendingDrivenShotCharge01;
                    _finesseShotRequested = _pendingDrivenShotFinesse;
                    _chipShotRequested = false;
                    _lowDrivenRequested = true;
                    FireGroundShot(_pendingDrivenShotMoveInput);
                    _finesseShotRequested = false;
                    _lowDrivenRequested = false;
                    return;
                }
                else
                {
                    _pendingDrivenShotTimer -= dt;
                    if (_pendingDrivenShotTimer <= 0f)
                    {
                        // 두 번째 D 입력 없음 -> 원래 예약된 일반 슛 / 감아차기 그대로 발사!
                        _shotCharge01 = _pendingDrivenShotCharge01;
                        _finesseShotRequested = _pendingDrivenShotFinesse;
                        _chipShotRequested = false;
                        _lowDrivenRequested = false;
                        if (_finesseShotRequested || Mathf.Abs(_pendingDrivenShotDragBias) >= 0.70f)
                            FireDragCurveShot(_pendingDrivenShotMoveInput, Mathf.Abs(_pendingDrivenShotDragBias) >= 0.70f ? _pendingDrivenShotDragBias : 0f);
                        else
                            FireGroundShot(_pendingDrivenShotMoveInput);
                        _finesseShotRequested = false;
                        return;
                    }
                }
            }

            // 2. FC 온라인 공식 수비 조작:
            // - [A] = 무조건 슬라이딩 태클 (강한 반칙/긴 리치)
            // - [D] 근거리 단타 = 스탠딩 태클 / [D] 원거리 홀드 = 자동 압박(Contain)
            // - [Space] 단타(< 0.22초) = 스탠딩 태클 / [Space] 꾹 누르기(>= 0.22초) = 밀고 당기기(어깨 몸싸움 볼 탈취)!
            bool spaceHeldNow = kbCur != null && kbCur.spaceKey.isPressed;
            bool spaceReleasedNow = kbCur != null && kbCur.spaceKey.wasReleasedThisFrame;
            if (offBallOrDefense)
            {
                SoccerPlayerController targetOpp = (CurrentAimTargetType == AimTargetType.Opponent && CurrentAimTargetPlayer != null)
                    ? CurrentAimTargetPlayer
                    : opponent;

                if (spaceHeldNow)
                {
                    _defenseSpaceHoldTimer += dt;
                    if (_defenseSpaceHoldTimer >= 0.22f && _shoulderBargeCooldown <= 0f)
                    {
                        _defenseSpaceUsedAsBarge = true;
                        PerformShoulderBargeSteal();
                        return;
                    }
                }
                else if (spaceReleasedNow)
                {
                    bool quickStandingTap = !_defenseSpaceUsedAsBarge;
                    _defenseSpaceHoldTimer = 0f;
                    _defenseSpaceUsedAsBarge = false;
                    if (quickStandingTap && _tackleCooldown <= 0f)
                    {
                        PerformTackle(isSlide: false, explicitTarget: targetOpp);
                        return;
                    }
                }
                else
                {
                    _defenseSpaceHoldTimer = 0f;
                    _defenseSpaceUsedAsBarge = false;
                }

                bool triggerTackleByD = shootPressed && (oppCarrierForContain == null || distToOppCarrier <= 2.65f);
                if (_tackleCooldown <= 0f && (triggerTackleByD || lobAPressed || tackleRPressed))
                {
                    bool useSlide = lobAPressed;
                    PerformTackle(isSlide: useSlide, explicitTarget: targetOpp);
                    return;
                }
            }
            else
            {
                _defenseSpaceHoldTimer = 0f;
                _defenseSpaceUsedAsBarge = false;
                // 공격팀 공이 아직 공중에 떠 있는 동안 [Space]를 누르면 태클이 아니라 공중볼 경합 점프 실행!
                if (spacePressed && !hasBall && attackingBallInFlight && _jumpHeightOffset <= 0.02f)
                {
                    TriggerManualJump();
                }
            }

            // 3. 보조 F키 몸싸움도 호환 유지 (수비/루즈볼 경합 시에만 발동)
            if (shoulderBargePressed && offBallOrDefense && _shoulderBargeCooldown <= 0f)
            {
                PerformShoulderBargeSteal();
                return;
            }

            // 4. FC 온라인 공식 오프더볼 지원:
            // - [Q] 단타: 전방 동료 침투 요청 (Trigger Run)
            // - [Z] 단타 또는 [C] 단타(< 0.18초): 동료 가까이 부르기 / 지원 요청 (Call Short)!
            bool offenseOffBallAllowed = hasBall || nearPlayableGroundBall || attackingBallInFlight;
            bool cReleasedShortInOffense = false;
            if (offenseOffBallAllowed && !sprinting)
            {
                if (cHeld)
                {
                    _offenseCHoldTimer += dt;
                    if (_offenseCHoldTimer >= 0.18f) _offenseCUsedAsHold = true;
                }
                else if (kbCur != null && kbCur.cKey.wasReleasedThisFrame)
                {
                    cReleasedShortInOffense = !_offenseCUsedAsHold;
                    _offenseCHoldTimer = 0f;
                    _offenseCUsedAsHold = false;
                }
                else
                {
                    _offenseCHoldTimer = 0f;
                    _offenseCUsedAsHold = false;
                }
            }
            else
            {
                _offenseCHoldTimer = 0f;
                _offenseCUsedAsHold = false;
            }

            if (flickQReleasedUnused && !passPressed && !throughWPressed && !lobAPressed && _flickCooldown <= 0f && offenseOffBallAllowed)
            {
                _flickCooldown = 0.24f;
                TriggerTeammateInfiltrationRun(moveInput);
            }
            if ((zReleasedUnused || cReleasedShortInOffense) && !passPressed && !throughWPressed && !lobAPressed && !shootPressed && !_isChargingShot && _flickCooldown <= 0f && offenseOffBallAllowed)
            {
                _flickCooldown = 0.38f;
                TriggerCallTeammateShort(moveInput);
            }
            if (knockShiftHeld && (hasBall || nearPlayableGroundBall) && _flickCooldown <= 0f)
            {
                _wasEPressedInPossession = true;
                _eHoldTime = Mathf.Min(_eHoldTime + dt, 0.65f);
            }
            else if (_wasEPressedInPossession)
            {
                if ((hasBall || nearPlayableGroundBall) && _flickCooldown <= 0f)
                {
                    float charge01 = Mathf.Clamp01(_eHoldTime / 0.65f);
                    _flickCooldown = 0.50f;
                    Vector3 burstDir;
                    if (isBroadcastView)
                    {
                        burstDir = moveInput.sqrMagnitude > 0.04f
                            ? new Vector3(moveInput.x, 0f, moveInput.y).normalized
                            : transform.forward;
                    }
                    else
                    {
                        burstDir = (Mathf.Abs(moveInput.y) > 0.1f || Mathf.Abs(moveInput.x) > 0.1f)
                            ? (transform.forward * Mathf.Max(0.25f, moveInput.y) + transform.right * (moveInput.x * 0.45f)).normalized
                            : transform.forward;
                    }
                    if (burstDir.sqrMagnitude < 0.01f) burstDir = transform.forward;

                    float playerBurstSpeed = Profile.EffectiveTopSpeed * Mathf.Lerp(1.04f, 1.18f, charge01);
                    float knockBallSpeed = Mathf.Max(Mathf.Lerp(11.6f, 16.8f, charge01), playerBurstSpeed + 3.6f);
                    float lockoutDur = Mathf.Lerp(0.22f, 0.40f, charge01);
                    ball.ReleaseFromOwner(this, lockoutDur);
                    Vector3 knockStart = transform.position + burstDir * 0.58f + Vector3.up * SoccerBall.BallRadius;
                    knockStart.x = Mathf.Clamp(knockStart.x, -ShotCalculator.PitchHalfLength + SoccerBall.BallRadius, ShotCalculator.PitchHalfLength - SoccerBall.BallRadius);
                    knockStart.z = Mathf.Clamp(knockStart.z, -ShotCalculator.PitchHalfWidth + SoccerBall.BallRadius, ShotCalculator.PitchHalfWidth - SoccerBall.BallRadius);
                    ball.transform.position = knockStart;
                    if (ball.Rb != null)
                    {
                        ball.Rb.position = knockStart;
                        ball.Rb.linearVelocity = burstDir * knockBallSpeed + Vector3.up * Mathf.Lerp(0.32f, 0.65f, charge01);
                    }
                    _planarVelocity = burstDir * playerBurstSpeed;
                }
                _eHoldTime = 0f;
                _wasEPressedInPossession = false;
            }
            else
            {
                _eHoldTime = 0f;
            }

            // FIFA 패스 / 스루패스 / 로빙 스루 / 크로스 길게 누르기(게이지 차징) 입력 처리!
            // - 내가 공을 소유 중일 때: [S]/[W]/[A]를 길게 누를수록 파워 게이지가 차오르며 더 멀리 있는 동료·더 깊은 앞공간으로 패스!
            // - 동료 AI가 공을 소유 중일 때: 즉시 패스 콜!
            if (_isChargingPass)
            {
                if (!hasBall && !nearPlayableGroundBall)
                {
                    ResetPassChargeState();
                }
                else
                {
                    bool holdActive = false;
                    bool releasedNow = false;
                    switch (_chargingPassKind)
                    {
                        case PassChargeKind.GroundPass:
                            holdActive = ReadPassHeld();
                            releasedNow = ReadPassReleasedThisFrame();
                            break;
                        case PassChargeKind.ThroughPass:
                        case PassChargeKind.LobbedThrough:
                            holdActive = ReadThroughPassWHeld();
                            releasedNow = ReadThroughPassWReleasedThisFrame();
                            break;
                        case PassChargeKind.LobCross:
                            holdActive = ReadLobAHeld();
                            releasedNow = ReadLobAReleasedThisFrame();
                            break;
                    }

                    if (isBroadcastView && moveInput.sqrMagnitude > 0.04f)
                        _passChargeAimDir = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
                    else if (!isBroadcastView)
                        _passChargeAimDir = GetFirstPersonAimDirection();

                    if (holdActive)
                        _passCharge01 = Mathf.Clamp01(_passCharge01 + dt / 0.84f);

                    if (releasedNow || !holdActive || _passCharge01 >= 1.0f)
                    {
                        float finalCharge = Mathf.Clamp(_passCharge01, 0.12f, 1.0f);
                        PassChargeKind kind = _chargingPassKind;
                        bool isDriven = _passChargeDriven || zHeld;
                        bool isOneTwo = _passChargeOneTwo;
                        bool isEarlyCross = _passChargeEarlyCross;
                        Vector3 aimDir = _passChargeAimDir.sqrMagnitude > 0.01f ? _passChargeAimDir.normalized : GetFirstPersonAimDirection();
                        ResetPassChargeState();

                        if (kind == PassChargeKind.LobbedThrough)
                        {
                            SoccerPlayerController lobTarget = FindBestPassTarget(aimDir, preferForward: true, powerCharge01: finalCharge, isThroughPass: true);
                            RecordPassPowerFlash(finalCharge);
                            ExecuteLobbedThroughPass(lobTarget, passCharge01: finalCharge, explicitAimDir: aimDir);
                            return;
                        }
                        else if (kind == PassChargeKind.LobCross)
                        {
                            SoccerPlayerController crossTarget = FindBestPassTarget(aimDir, preferForward: true, powerCharge01: finalCharge, isThroughPass: false);
                            RecordPassPowerFlash(finalCharge);
                            ExecuteOpenPlayCross(crossTarget, forceBoxCross: true, isLowDrivenCross: isDriven, isEarlyCross: isEarlyCross, passCharge01: finalCharge, explicitAimDir: aimDir);
                            return;
                        }
                        else
                        {
                            bool isThrough = kind == PassChargeKind.ThroughPass;
                            SoccerPlayerController passTarget = FindBestPassTarget(aimDir, preferForward: true, powerCharge01: finalCharge, isThroughPass: isThrough);
                            RecordPassPowerFlash(finalCharge);
                            ExecuteGroundPass(passTarget, isThroughPass: isThrough, isDriven: isDriven, isOneTwo: isOneTwo, passCharge01: finalCharge, explicitAimDir: aimDir);
                            return;
                        }
                    }
                }
            }
            else if ((throughWPressed || lobAPressed || passPressed) && _passCooldown <= 0f)
            {
                if (qHeld && throughWPressed)
                {
                    // FIFA [Q+W] 로빙 스루패스: 길게 누를수록 더 멀리 수비수 머리 위를 넘겨 우리팀 앞 빈 공간으로!
                    _qUsedAsModifier = true;
                    if (hasBall || nearPlayableGroundBall)
                    {
                        _isChargingShot = false;
                        _shotCharge01 = 0f;
                        _isChargingPass = true;
                        _passCharge01 = 0.14f;
                        _passChargeAimDir = GetFirstPersonAimDirection();
                        _chargingPassKind = PassChargeKind.LobbedThrough;
                        _passChargeDriven = zHeld;
                        _passChargeOneTwo = false;
                        _passChargeEarlyCross = false;
                    }
                    else if (ball != null && ball.CurrentOwner != null && ball.CurrentOwner != this &&
                             ball.CurrentOwner.attackingGoalSign == attackingGoalSign && ball.CurrentOwner.isAI)
                    {
                        ball.CurrentOwner.ExecuteLobbedThroughPass(this, passCharge01: 0.52f);
                        return;
                    }
                }
                else if (lobAPressed)
                {
                    // FIFA [A] 크로스 / 로빙 롱패스 | [Z+A] 낮고 빠른 땅볼 크로스 | [Q+A] 얼리 크로스!
                    bool isLowDrivenCross = zHeld;
                    bool isEarlyCross = qHeld && !zHeld;
                    if (isLowDrivenCross) _zUsedAsModifier = true;
                    if (isEarlyCross) _qUsedAsModifier = true;

                    if (hasBall || nearPlayableGroundBall)
                    {
                        _isChargingShot = false;
                        _shotCharge01 = 0f;
                        _isChargingPass = true;
                        _passCharge01 = 0.14f;
                        _passChargeAimDir = GetFirstPersonAimDirection();
                        _chargingPassKind = PassChargeKind.LobCross;
                        _passChargeDriven = isLowDrivenCross;
                        _passChargeOneTwo = false;
                        _passChargeEarlyCross = isEarlyCross;
                    }
                    else if (ball != null && ball.CurrentOwner != null && ball.CurrentOwner != this &&
                             ball.CurrentOwner.attackingGoalSign == attackingGoalSign && ball.CurrentOwner.isAI)
                    {
                        ball.CurrentOwner.ExecuteOpenPlayCross(this, forceBoxCross: true, isLowDrivenCross: isLowDrivenCross, isEarlyCross: isEarlyCross, passCharge01: 0.55f);
                        return;
                    }
                }
                else if (throughWPressed || passPressed)
                {
                    // FIFA [S] 땅볼 패스 | [Z+S] 강한 땅볼 패스 | [Q+S] 2대1 주고 뛰기 | [W] 스루패스 | [Z+W] 강한 침투 스루패스!
                    bool throughPass = throughWPressed;
                    bool isDriven = zHeld;
                    bool isOneTwo = passPressed && qHeld;
                    if (isDriven) _zUsedAsModifier = true;
                    if (isOneTwo) _qUsedAsModifier = true;

                    if (hasBall || nearPlayableGroundBall)
                    {
                        _isChargingShot = false;
                        _shotCharge01 = 0f;
                        _isChargingPass = true;
                        _passCharge01 = 0.14f;
                        _passChargeAimDir = GetFirstPersonAimDirection();
                        _chargingPassKind = throughPass ? PassChargeKind.ThroughPass : PassChargeKind.GroundPass;
                        _passChargeDriven = isDriven;
                        _passChargeOneTwo = isOneTwo;
                        _passChargeEarlyCross = false;
                    }
                    else if (ball != null && ball.CurrentOwner != null && ball.CurrentOwner != this &&
                             ball.CurrentOwner.attackingGoalSign == attackingGoalSign && ball.CurrentOwner.isAI)
                    {
                        ball.CurrentOwner.ExecuteGroundPass(this, isThroughPass: throughPass, isDriven: isDriven, isOneTwo: false, passCharge01: 0.52f);
                        return;
                    }
                }
            }

            if (shootPressed)
            {
                // 1인칭 시점에서 동료에게 대고 좌클릭 시 패스 (중계 시점에서는 [D] 키가 무조건 슈팅으로 동작!)
                if (!isBroadcastView && CurrentAimTargetType == AimTargetType.Teammate && CurrentAimTargetPlayer != null && _passCooldown <= 0f)
                {
                    SoccerPlayerController mate = CurrentAimTargetPlayer;
                    if (hasBall || nearPlayableGroundBall)
                    {
                        string receiverName = mate.Profile != null ? mate.Profile.playerName : "동료";
                        ExecuteGroundPass(mate, isThroughPass: sprinting);
                        OnShotFeedback?.Invoke($"🎯 [에임 패스] {receiverName} 선수에게 패스! (볼이 닿는 순간 자동 전환)", false);
                        return;
                    }
                    else if (ball != null && ball.CurrentOwner != null && ball.CurrentOwner == mate)
                    {
                        mate.ExecuteGroundPass(this, isThroughPass: sprinting);
                        string passerName = mate.Profile != null ? mate.Profile.playerName : "동료";
                        OnShotFeedback?.Invoke($"📢 [패스 콜] {passerName} 선수가 내게 즉시 패스를 찔러줍니다!", false);
                        return;
                    }
                }

                // [B] 공중볼 찬스: 오버헤드킥 / 시저스 발리 / 점프 헤딩 발동!
                bool wantAcroMod = ReadHoldAcrobaticPosture();
                if (!wantAcroMod && CanDoJumpHeaderNow())
                {
                    ExecuteHeaderShot();
                    return;
                }

                if (CanDoAcrobaticNow)
                {
                    _isChargingShot = false;
                    _shotCharge01 = 0f;
                    _isDraggingCurveShot = false;
                    StartCoroutine(ExecuteAcrobaticKickRoutine(AvailableAcrobaticType, moveInput));
                    return;
                }

                if (CanDoJumpHeaderNow())
                {
                    ExecuteHeaderShot();
                    return;
                }

                if (hasBall || nearPlayableGroundBall)
                {
                    _isChargingShot = true;
                    _shotCharge01 = 0.14f;
                    _finesseShotRequested = zHeld;
                    _chipShotRequested = qHeld && !zHeld;
                    _lowDrivenRequested = false;
                    if (_finesseShotRequested) _zUsedAsModifier = true;
                    if (_chipShotRequested) _qUsedAsModifier = true;
                    BeginExternalCurveDragTracking();
                }
            }

            // 지상 슛 게이지 차징 & 감아차기([Z+D]) / 칩슛([Q+D]) / 드리븐 슛([D+D] 연타) 분기 발사
            if (_isChargingShot)
            {
                UpdateExternalCurveDragTracking(dt);

                // 차징 도중에 공이 떠서 아크로바틱 조건이 되면 즉시 아크로바틱 전환!
                if (CanDoAcrobaticNow)
                {
                    _isChargingShot = false;
                    _chipShotRequested = false;
                    _lowDrivenRequested = false;
                    _finesseShotRequested = false;
                    _pendingDrivenShotTimer = 0f;
                    EndExternalCurveDragTracking();
                    StartCoroutine(ExecuteAcrobaticKickRoutine(AvailableAcrobaticType, moveInput));
                    return;
                }

                if (zHeld && !_chipShotRequested)
                {
                    _finesseShotRequested = true;
                    _zUsedAsModifier = true;
                }
                else if (qHeld && !_finesseShotRequested)
                {
                    _chipShotRequested = true;
                    _qUsedAsModifier = true;
                }

                if (shootHeld)
                {
                    _shotCharge01 = Mathf.Clamp01(_shotCharge01 + dt / 0.56f);
                    if (_shotCharge01 >= 1.0f)
                    {
                        float curveBias = EndExternalCurveDragTracking();
                        bool isBroadcast = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
                        float dragBias = (isBroadcast || _finesseShotRequested || _chipShotRequested) ? 0f : curveBias;
                        if (!_chipShotRequested && (_finesseShotRequested || Mathf.Abs(dragBias) >= 0.70f))
                        {
                            FireDragCurveShot(moveInput, Mathf.Abs(dragBias) >= 0.70f ? dragBias : 0f);
                        }
                        else
                        {
                            FireGroundShot(moveInput);
                        }
                        _finesseShotRequested = false;
                        _chipShotRequested = false;
                        _lowDrivenRequested = false;
                        return;
                    }
                }

                if (shootReleased && _isChargingShot)
                {
                    float curveBias = EndExternalCurveDragTracking();
                    bool isBroadcast = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
                    float dragBias = (isBroadcast || _finesseShotRequested || _chipShotRequested) ? 0f : curveBias;

                    if (_chipShotRequested)
                    {
                        _shotCharge01 = Mathf.Max(_shotCharge01, 0.34f);
                        FireGroundShot(moveInput);
                        _finesseShotRequested = false;
                        _chipShotRequested = false;
                        _lowDrivenRequested = false;
                    }
                    else
                    {
                        // FC 온라인 공식 [D + D] 드리븐 슛 / [Z + D + D] 감기는 드리븐 슛 0.14초 연타 판정 창!
                        _isChargingShot = false;
                        _pendingDrivenShotTimer = 0.14f;
                        _pendingDrivenShotCharge01 = _finesseShotRequested
                            ? Mathf.Max(_shotCharge01, 0.56f)
                            : Mathf.Max(_shotCharge01, 0.42f);
                        _pendingDrivenShotMoveInput = moveInput;
                        _pendingDrivenShotFinesse = _finesseShotRequested;
                        _pendingDrivenShotDragBias = dragBias;
                        _finesseShotRequested = false;
                        _chipShotRequested = false;
                        _lowDrivenRequested = false;
                    }
                }
            }
        }
        /// <summary>
        /// 90도 이상 급격한 방향 전환(Sharp Turn) 감지 & 50% 일시 감속 후 새 방향 재가속 + 볼 키핑 스텝 연계!
        /// </summary>
        private void EvaluateSharpTurnAndMomentum(Vector3 wishDir, ref float targetSpeed, float dt)
        {
            float agilityNorm = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.agility) : 0.65f;

            if (_sharpTurnTimer > 0f)
            {
                _sharpTurnTimer = Mathf.Max(0f, _sharpTurnTimer - dt);
                float totalDur = Mathf.Max(0.05f, _sharpTurnTotalDuration);
                float elapsed01 = 1f - (_sharpTurnTimer / totalDur);
                // 전반부(0~45%): 50% 감속 상태로 무게중심 고정 / 후반부(45~100%): 50% -> 100% 새 방향으로 폭발적 재가속!
                float speedScale = elapsed01 < 0.45f
                    ? sharpTurnSpeedScale
                    : Mathf.Lerp(sharpTurnSpeedScale, 1.0f, (elapsed01 - 0.45f) / 0.55f);
                targetSpeed *= speedScale;

                if (wishDir.sqrMagnitude > 0.04f)
                    _sharpTurnNewDir = wishDir.normalized;
            }

            if (wishDir.sqrMagnitude <= 0.04f || IsShieldingBall)
                return;

            float curSpeed = _planarVelocity.magnitude;
            if (curSpeed < 1.95f)
                return;

            Vector3 curVelDir = _planarVelocity / curSpeed;
            Vector3 inputDir = wishDir.normalized;
            float turnAngle = Vector3.Angle(curVelDir, inputDir);

            // 현재 진행 방향과 입력 방향이 90도 이상 차이 나면 급턴 감속 발동!
            if (turnAngle >= sharpTurnAngleThreshold && _sharpTurnTimer <= 0.05f)
            {
                float brakeDur = sharpTurnBrakeDuration * Mathf.Lerp(1.16f, 0.86f, agilityNorm);
                _sharpTurnTotalDuration = Mathf.Max(0.10f, brakeDur);
                _sharpTurnTimer = _sharpTurnTotalDuration;
                _sharpTurnNewDir = inputDir;
                _sharpTurnBallKept = false;

                // 즉시 방향을 틀지 않고 기존 진행 관성을 50%로 일시 감속!
                _planarVelocity *= sharpTurnSpeedScale;
                targetSpeed *= sharpTurnSpeedScale;

                // 좌/우 회전 방향 판별 후 상체 급턴 뱅킹/감속 기울기 트리거
                float turnCrossY = Vector3.Cross(curVelDir, inputDir).y;
                float turnSign = Mathf.Abs(turnCrossY) > 0.05f ? Mathf.Sign(turnCrossY) : 1f;
                float sharpIntensity = Mathf.Clamp01(Mathf.InverseLerp(sharpTurnAngleThreshold, 170f, turnAngle) * 0.45f + 0.55f);
                if (visualRig != null)
                    visualRig.TriggerSharpTurnLean(turnSign, sharpIntensity);

                // 볼 소유 중이면 급턴 순간 공이 선수를 지나쳐 멀리 튀지 않도록 볼 키핑 스텝 실행!
                if (ball != null && ball.CurrentOwner == this)
                    TryExecuteSharpTurnBallKeepingStep(inputDir, curVelDir);
            }
        }

        private static AudioClip GetOrCreateProceduralTouchSfxClip()
        {
            if (_cachedProceduralTouchClip != null)
                return _cachedProceduralTouchClip;

            // 짧은 가죽 축구공 발끝 터치음(약 68ms: 묵직한 저역 120->58Hz 펀치 + 잔디 마찰 노이즈)
            const int sampleRate = 22050;
            const int sampleCount = 1500; // ~68ms
            float[] data = new float[sampleCount];
            System.Random rng = new System.Random(1337);
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float u = i / (float)sampleCount;
                float env = Mathf.Exp(-t * 48f) * Mathf.Clamp01(u * 26f);
                float freq = Mathf.Lerp(155f, 56f, Mathf.Pow(u, 0.55f));
                phase += (2f * Mathf.PI * freq) / sampleRate;

                float thump = Mathf.Sin(phase) * 0.82f + Mathf.Sin(phase * 2.15f) * 0.22f;
                float grassNoise = ((float)rng.NextDouble() * 2f - 1f) * 0.28f * Mathf.Exp(-t * 90f);
                data[i] = Mathf.Clamp((thump + grassNoise) * env * 0.92f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProceduralDribbleBallTouch", sampleCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            _cachedProceduralTouchClip = clip;
            return _cachedProceduralTouchClip;
        }

        /// <summary>
        /// 드리블 터치 Impulse가 가해지는 정확한 타이밍에 잔디 파편 파티클 + 발 터치 효과음 + 외부 이벤트 훅을 동시 실행!
        /// </summary>
        private void NotifyDribbleTouchFeedback(
            Vector3 contactPos,
            Vector3 kickDir,
            float impulseMag,
            float intensity01,
            bool isSprintKnockOn,
            bool isSharpTurnKeepStep,
            bool usedRightFoot)
        {
            float clampedInt = Mathf.Clamp01(intensity01);

            // 1) 잔디 파편 파티클 (Inspector 커스텀 파티클 우선 -> 없으면 ImpactVfxManager 기본 잔디 스프레이!)
            if (customTurfDebrisParticles != null)
            {
                customTurfDebrisParticles.transform.position = new Vector3(contactPos.x, 0.06f, contactPos.z);
                if (kickDir.sqrMagnitude > 0.001f)
                    customTurfDebrisParticles.transform.rotation = Quaternion.LookRotation((-kickDir.normalized + Vector3.up * 0.8f).normalized, Vector3.up);
                customTurfDebrisParticles.Play();
            }
            else if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.SpawnDribbleTurfSprayVfx(contactPos, kickDir, clampedInt, isSprintKnockOn);
            }

            // 2) 짧은 발 터치 효과음(SFX) 재생 (인간 플레이어 및 근접 AI 터치 사운드)
            if (dribbleTouchSfxVolume > 0.005f)
            {
                AudioClip clip = isSprintKnockOn && sprintKnockOnSfx != null
                    ? sprintKnockOnSfx
                    : (dribbleTouchSfx != null ? dribbleTouchSfx : (enableProceduralFallbackTouchSfx ? GetOrCreateProceduralTouchSfxClip() : null));

                if (clip != null)
                {
                    if (dribbleAudioSource == null)
                    {
                        dribbleAudioSource = gameObject.AddComponent<AudioSource>();
                        dribbleAudioSource.playOnAwake = false;
                        dribbleAudioSource.spatialBlend = 0.65f;
                        dribbleAudioSource.minDistance = 4f;
                        dribbleAudioSource.maxDistance = 36f;
                    }

                    float aiAtten = isAI ? 0.55f : 1.0f;
                    float vol = dribbleTouchSfxVolume * Mathf.Lerp(0.55f, 1.0f, clampedInt) * (isSprintKnockOn ? 1.15f : 1.0f) * aiAtten;
                    dribbleAudioSource.pitch = (isSprintKnockOn ? 0.90f : 1.04f) + UnityEngine.Random.Range(-0.07f, 0.07f);
                    dribbleAudioSource.PlayOneShot(clip, Mathf.Clamp01(vol));
                }
            }

            // 3) 외부 구독용 C# 이벤트 & Inspector UnityEvent 훅 발행
            OnDribbleBallTouched?.Invoke(new DribbleTouchEventArgs
            {
                player = this,
                contactPosition = contactPos,
                kickDirection = kickDir,
                impulseMagnitude = impulseMag,
                intensity01 = clampedInt,
                isSprintKnockOn = isSprintKnockOn,
                isSharpTurnKeepStep = isSharpTurnKeepStep,
                usedRightFoot = usedRightFoot
            });
            onDribbleTouchUnityEvent?.Invoke(contactPos, clampedInt);
        }

        private void SyncVisualRigDribbleBlendState(Vector3 wishDir)
        {
            if (visualRig == null) return;
            bool isDribblingNow = ball != null && ball.CurrentOwner == this && !IsShieldingBall;
            float signedTurnDeg = 0f;
            if (wishDir.sqrMagnitude > 0.04f)
            {
                Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
                if (fwd.sqrMagnitude > 0.001f)
                    signedTurnDeg = Vector3.SignedAngle(fwd.normalized, wishDir.normalized, Vector3.up);
            }
            visualRig.SetDribbleAnimState(isDribblingNow, signedTurnDeg);
        }

        /// <summary>
        /// 볼 키핑 스텝(Ball Keeping Step):
        /// 급턴 순간 공의 기존 관성 속도를 강하게 줄이고, 새로운 진행 방향 발 앞으로 부드럽게 보정해 볼을 지켜냄!
        /// </summary>
        private bool TryExecuteSharpTurnBallKeepingStep(Vector3 newDir, Vector3 oldDir)
        {
            if (ball == null || ball.CurrentOwner != this || ball.Rb == null || IsShieldingBall)
                return false;

            newDir.y = 0f;
            if (newDir.sqrMagnitude < 0.001f) return false;
            newDir.Normalize();

            Vector3 playerPos = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 ballPos = new Vector3(ball.Rb.position.x, 0f, ball.Rb.position.z);
            Vector3 toBall = ballPos - playerPos;
            float distToBall = toBall.magnitude;

            // 공이 발 컨트롤 반경(2.25m) 내에 있을 때 볼 키핑 스텝으로 공을 끌어와 새 방향으로 보정!
            if (distToBall > 2.25f)
                return false;

            Vector3 curBallVel = new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z);
            // 1) 기존 방향의 잔여 속도를 sharpTurnBallDamping(25%) 수준으로 강하게 감쇠해 멀리 튀어나감 방지
            Vector3 dampedOldVel = curBallVel * sharpTurnBallDamping;

            // 2) 새로운 진행 방향 발 앞(sharpTurnBallKeepLead)으로 공을 끌어당기며 방향 전환 보정!
            Vector3 desiredKeepSpot = playerPos + newDir * sharpTurnBallKeepLead;
            Vector3 toKeepSpot = desiredKeepSpot - ballPos;
            toKeepSpot.y = 0f;

            float newCarrySpeed = Mathf.Clamp(_planarVelocity.magnitude * 1.12f + 1.45f, 2.3f, 5.6f);
            Vector3 keepRedirectDir = (newDir * 0.72f + (toKeepSpot.sqrMagnitude > 0.01f ? toKeepSpot.normalized * 0.28f : Vector3.zero)).normalized;
            Vector3 targetKeepVel = dampedOldVel * 0.35f + keepRedirectDir * newCarrySpeed;

            Vector3 keepImpulse = (targetKeepVel - curBallVel) * ball.Rb.mass;
            ball.ApplyDribbleKnockImpulse(keepImpulse, 0.06f * ball.Rb.mass, dribbleRollSpinMultiplier);

            _sharpTurnBallKept = true;
            _dribbleTouchCooldown = Mathf.Max(_dribbleTouchCooldown, 0.24f);

            float crossY = Vector3.Cross(oldDir.sqrMagnitude > 0.01f ? oldDir : transform.forward, newDir).y;
            bool useRightFoot = crossY < 0f;

            // 꺾는 방향에 맞는 발(왼쪽 꺾기=오른발 인사이드, 오른쪽 꺾기=왼발 인사이드)로 터치 모션 + 잔디 파티클/SFX 동시 트리거!
            if (visualRig != null)
                visualRig.TriggerDribbleTouch(useRightFoot, 0.94f);

            NotifyDribbleTouchFeedback(
                ballPos,
                keepRedirectDir,
                keepImpulse.magnitude,
                0.88f,
                isSprintKnockOn: false,
                isSharpTurnKeepStep: true,
                usedRightFoot: useRightFoot);
            return true;
        }

        /// <summary>
        /// 스터드(축구화) 접지력 기반 논-슬립 가감속 + 급턴 관성 감속/재가속:
        /// </summary>
        private void ApplyCrispCleatVelocity(Vector3 wishDir, float targetSpeed, float dt)
        {
            EvaluateSharpTurnAndMomentum(wishDir, ref targetSpeed, dt);

            float agilityNorm = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.agility) : 0.65f;
            float paceNorm = Profile != null ? Mathf.InverseLerp(50f, 99f, Profile.pace) : 0.65f;
            float burstNorm = agilityNorm * 0.65f + paceNorm * 0.35f;
            float accel = Mathf.Lerp(24f, 42f, burstNorm);
            float stopBrake = Mathf.Lerp(40f, 58f, agilityNorm);
            float cutBrake = Mathf.Lerp(48f, 70f, agilityNorm);

            if (wishDir.sqrMagnitude > 0.02f)
            {
                Vector3 dir = wishDir.normalized;
                float forwardComp = Vector3.Dot(_planarVelocity, dir);
                Vector3 sideVel = _planarVelocity - dir * forwardComp;

                // 1) 급턴 중에는 무게중심 이동이 느껴지도록 측면 관성을 살짝 더 자연스럽게 감쇠!
                float sideDragRate = _sharpTurnTimer > 0f ? 14.5f : 21.0f;
                sideVel *= Mathf.Exp(-sideDragRate * dt);

                // 2) 반대 방향 관성이 남아 있으면 풋브레이크, 목표 속도로는 재가속!
                float desiredFwd = targetSpeed * Mathf.Clamp01(wishDir.magnitude);
                float fwdRate = forwardComp < 0f
                    ? cutBrake * (_sharpTurnTimer > 0f ? 0.78f : 1.0f)
                    : (forwardComp < desiredFwd ? accel * (_sharpTurnTimer > 0f ? 0.82f : 1.0f) : stopBrake * 0.85f);
                forwardComp = Mathf.MoveTowards(forwardComp, desiredFwd, fwdRate * dt);

                _planarVelocity = dir * forwardComp + sideVel;
            }
            else
            {
                // 키를 떼면 미끄러지지 않고 잔디에 스터드를 박듯 깔끔하게 즉시 정지!
                _planarVelocity = Vector3.MoveTowards(_planarVelocity, Vector3.zero, stopBrake * dt);
                if (_planarVelocity.sqrMagnitude < 0.09f)
                    _planarVelocity = Vector3.zero;
            }
        }

        private void ApplyThirdPersonBroadcastMovement(Vector2 moveInput, bool sprinting, float dt)
        {
            Vector3 wishDir = new Vector3(moveInput.x, 0f, moveInput.y);
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();

            float topSpeed = Profile != null ? Profile.EffectiveTopSpeed : 8.0f;
            float agilityNorm = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.agility) : 0.65f;
            // 임계 감쇠 스프링(SmoothDampAngle): 급턴 중에는 무게중심 전환 관성이 느껴지도록 살짝 묵직하게 회전!
            float turnSmoothTime = Mathf.Lerp(0.056f, 0.038f, agilityNorm) * (_sharpTurnTimer > 0f ? 1.35f : 1.0f);

            // FIFA [D→S] 슛 페이크 순간 컷 버스트 진행 중!
            if (_fakeShotBurstTimer > 0f)
            {
                _fakeShotBurstTimer -= dt;
                Vector3 burstDir = _fakeShotBurstDir.sqrMagnitude > 0.01f ? _fakeShotBurstDir : transform.forward;
                float burstYaw = Quaternion.LookRotation(burstDir, Vector3.up).eulerAngles.y;
                FirstPersonYaw = Mathf.SmoothDampAngle(FirstPersonYaw, burstYaw, ref _turnYawSmoothVel, 0.036f, 1380f, dt);
                transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
                FirstPersonEulerPitch = 6f;
                IsSprintingNow = true;
                _planarVelocity = burstDir * (topSpeed * 1.12f);
                MovePlanarWithBounds(_planarVelocity * dt);
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(_planarVelocity, true, dt);
                return;
            }

            // FIFA 수비 [D] 홀드 자동 대인 압박 추격 (Contain): 상대 볼 소유자 앞 골문 쪽(1.8m) 길목 자동 추적!
            if (IsContainingOpponent && ball != null && ball.CurrentOwner != null)
            {
                SoccerPlayerController carrier = ball.CurrentOwner;
                Vector3 ourGoal = new Vector3(-attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
                Vector3 toOurGoal = ourGoal - carrier.transform.position;
                toOurGoal.y = 0f;
                if (toOurGoal.sqrMagnitude < 0.01f) toOurGoal = new Vector3(-attackingGoalSign, 0f, 0f);
                toOurGoal.Normalize();

                Vector3 containSpot = carrier.transform.position + toOurGoal * 1.75f + wishDir * 0.65f;
                Vector3 toContain = containSpot - transform.position;
                toContain.y = 0f;
                float distToContain = toContain.magnitude;
                wishDir = distToContain > 0.22f ? (toContain / distToContain) : Vector3.zero;
            }

            // 회전 결정: 자키(C) / 자동압박(D)은 공·상대를 정면 주시, 등지기(C 공격)는 수비를 등지고 공 보호, 일반은 이동 방향!
            if (IsJockeying && ball != null)
            {
                Vector3 toBall = ball.transform.position - transform.position;
                toBall.y = 0f;
                if (toBall.sqrMagnitude > 0.01f)
                {
                    float faceBallYaw = Quaternion.LookRotation(toBall.normalized, Vector3.up).eulerAngles.y;
                    FirstPersonYaw = Mathf.SmoothDampAngle(FirstPersonYaw, faceBallYaw, ref _turnYawSmoothVel, 0.052f, 1140f, dt);
                }
            }
            else if (IsContainingOpponent && ball != null && ball.CurrentOwner != null)
            {
                Vector3 toCarrier = ball.CurrentOwner.transform.position - transform.position;
                toCarrier.y = 0f;
                if (toCarrier.sqrMagnitude > 0.01f)
                {
                    float faceCarrierYaw = Quaternion.LookRotation(toCarrier.normalized, Vector3.up).eulerAngles.y;
                    FirstPersonYaw = Mathf.SmoothDampAngle(FirstPersonYaw, faceCarrierYaw, ref _turnYawSmoothVel, 0.052f, 1140f, dt);
                }
            }
            else if (IsShieldingBall)
            {
                SoccerPlayerController shieldThreat = FindNearestActiveOpponent(5.8f);
                if (shieldThreat != null)
                {
                    // 수비수 반대쪽을 향해 몸으로 공을 감싸는 FIFA 등지기 자동 회전!
                    Vector3 shieldDir = transform.position - shieldThreat.transform.position;
                    shieldDir.y = 0f;
                    if (shieldDir.sqrMagnitude > 0.01f)
                    {
                        float shieldYaw = Quaternion.LookRotation(shieldDir.normalized, Vector3.up).eulerAngles.y;
                        FirstPersonYaw = Mathf.SmoothDampAngle(FirstPersonYaw, shieldYaw, ref _turnYawSmoothVel, 0.052f, 1180f, dt);
                    }
                }
            }
            else if (wishDir.sqrMagnitude > 0.02f)
            {
                float targetYaw = Quaternion.LookRotation(wishDir, Vector3.up).eulerAngles.y;
                FirstPersonYaw = Mathf.SmoothDampAngle(FirstPersonYaw, targetYaw, ref _turnYawSmoothVel, turnSmoothTime, 1280f, dt);
            }
            else
            {
                _turnYawSmoothVel = Mathf.MoveTowards(_turnYawSmoothVel, 0f, 2400f * dt);
            }
            transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
            FirstPersonEulerPitch = 6f;

            bool activeSprint = sprinting && wishDir.sqrMagnitude > 0.04f && !IsShieldingBall;
            IsSprintingNow = activeSprint;

            Vector3 effectiveWishDir = wishDir;
            float speedMult;
            if (IsShieldingBall)
            {
                if (!_hasShieldAnchor)
                {
                    _shieldAnchorPos = transform.position;
                    _hasShieldAnchor = true;
                }

                SoccerPlayerController shieldThreat = FindNearestActiveOpponent(5.2f);
                bool hasManualMove = wishDir.sqrMagnitude >= 0.04f;
                if (hasManualMove)
                {
                    // 방향키를 함께 누르면 천천히 등지며 이동
                    _shieldAnchorPos = transform.position;
                    speedMult = 0.46f;
                }
                else
                {
                    // [C] 등지기 정지 상태: 제자리에 멈춰 서서 공을 지키다가, 상대가 좌/우로 돌아나가면 그 방향으로 즉각 셔플하며 몸으로 차단!
                    effectiveWishDir = Vector3.zero;
                    speedMult = 0.38f;
                    if (shieldThreat != null)
                    {
                        Vector3 oppToMe = transform.position - shieldThreat.transform.position;
                        oppToMe.y = 0f;
                        float oppDist = oppToMe.magnitude;
                        if (oppDist < 1.75f)
                            _shieldPressure01 = Mathf.Max(_shieldPressure01, Mathf.InverseLerp(1.75f, 0.92f, oppDist) * 0.72f);

                        if (oppDist > 0.05f && oppDist < 4.4f)
                        {
                            Vector3 radial = oppToMe / oppDist;
                            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                            Vector3 oppVel = new Vector3(shieldThreat.PlanarVelocity.x, 0f, shieldThreat.PlanarVelocity.z);
                            float oppLatSpeed = Vector3.Dot(oppVel, tangent);

                            Vector3 anchorOffset = transform.position - _shieldAnchorPos;
                            anchorOffset.y = 0f;
                            float latDrift = Vector3.Dot(anchorOffset, tangent);

                            // 상대가 좌/우로 움직이는 방향으로 0.85m 반경 내에서 능동적으로 몸을 옮겨 공 보호!
                            if (Mathf.Abs(oppLatSpeed) > 0.35f)
                            {
                                float moveSign = Mathf.Sign(oppLatSpeed);
                                bool withinMirrorRadius = (latDrift * moveSign) < 0.82f;
                                if (withinMirrorRadius)
                                {
                                    float mirrorMag = Mathf.Clamp(Mathf.Abs(oppLatSpeed) / 3.8f, 0.25f, 1.0f);
                                    effectiveWishDir = tangent * (moveSign * mirrorMag);
                                    speedMult = 0.44f;
                                }
                            }
                            else if (anchorOffset.magnitude > 0.95f)
                            {
                                // 너무 멀리 밀리지 않았을 때만 미세 자세 정렬
                                effectiveWishDir = Vector3.zero;
                            }
                        }
                    }
                }
            }
            else if (IsJockeying)
                speedMult = sprinting ? 0.92f : 0.76f; // 수비 [C] 자키 / [E+C] 스피드 자키
            else if (IsContainingOpponent)
                speedMult = sprinting ? 0.96f : 0.80f; // 수비 [D] 자동 대인 압박 추격
            else
                speedMult = activeSprint ? GetStaminaSprintFactor() : 0.76f;

            // 민첩성이 높을수록 공을 몰고 달릴 때도 감속이 적음 (메시/마라도나/뎀벨레 체감!)
            if (ball != null && ball.CurrentOwner == this && !IsShieldingBall)
                speedMult *= Mathf.Lerp(0.89f, 0.96f, agilityNorm);
            if (_hissatsuBuffTimer > 0f) speedMult *= _hissatsuSpeedMult;

            ApplyCrispCleatVelocity(effectiveWishDir, topSpeed * speedMult, dt);

            MovePlanarWithBounds(_planarVelocity * dt);

            if (visualRig != null)
            {
                SyncVisualRigDribbleBlendState(effectiveWishDir);
                visualRig.SetShieldingStance(IsShieldingBall, _shieldPressure01);
                visualRig.UpdateProceduralAnimation(_planarVelocity, activeSprint, dt);
            }
        }

        private void ApplyFirstPersonMovementAndLook(Vector2 moveInput, bool sprinting, float dt)
        {
            // 1. 마우스 델타 & 우측 스틱 1인칭 프리룩 (감아차기 드래그 중에는 카메라가 돌아가지 않도록 고정!)
            if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null && !_isDraggingCurveShot)
            {
                Vector2 md = Mouse.current.delta.ReadValue();
                if (md.sqrMagnitude > 0.0001f)
                {
                    FirstPersonYaw += md.x * 0.14f;
                    FirstPersonEulerPitch = Mathf.Clamp(FirstPersonEulerPitch - md.y * 0.14f, -48f, 56f);
                }
            }

            Gamepad gp = Gamepad.current;
            if (gp != null && !_isDraggingCurveShot)
            {
                Vector2 rs = gp.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.04f)
                {
                    FirstPersonYaw += rs.x * 145f * dt;
                    FirstPersonEulerPitch = Mathf.Clamp(FirstPersonEulerPitch - rs.y * 105f * dt, -48f, 56f);
                }
            }

            // 2. R키: 공 방향 즉시 바라보기 (볼 포커스 어시스트)
            if (ReadBallFocusHeld() && ball != null)
            {
                Vector3 eye = GetFirstPersonEyePosition();
                Vector3 toBall = ball.transform.position - eye;
                Vector3 flatToBall = new Vector3(toBall.x, 0f, toBall.z);
                if (flatToBall.sqrMagnitude > 0.01f)
                {
                    float wantYaw = Quaternion.LookRotation(flatToBall.normalized, Vector3.up).eulerAngles.y;
                    FirstPersonYaw = Mathf.LerpAngle(FirstPersonYaw, wantYaw, dt * 12f);
                }
                if (toBall.sqrMagnitude > 0.05f)
                {
                    Vector3 n = toBall.normalized;
                    float wantPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(n.y, -0.92f, 0.92f)) * Mathf.Rad2Deg, -42f, 45f);
                    FirstPersonEulerPitch = Mathf.Lerp(FirstPersonEulerPitch, wantPitch, dt * 11f);
                }
            }

            // 3. 1인칭 시점 기준 WASD 이동 (전후진 및 좌우 스트레이프)
            transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
            float fwdMult = moveInput.y < 0f ? 0.76f : 1.0f;
            Vector3 wishDir = transform.forward * (moveInput.y * fwdMult) + transform.right * (moveInput.x * 0.92f);

            if (wishDir.sqrMagnitude > 1f)
                wishDir.Normalize();

            float topSpeed = Profile != null ? Profile.EffectiveTopSpeed : 7.4f;
            float agilityNorm = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.agility) : 0.65f;
            bool activeSprint = sprinting && wishDir.sqrMagnitude > 0.08f && moveInput.y >= -0.15f && !IsShieldingBall;
            IsSprintingNow = activeSprint;

            float speedMult;
            if (IsShieldingBall)
                speedMult = 0.60f;
            else if (IsJockeying)
                speedMult = sprinting ? 0.92f : 0.76f;
            else
                speedMult = activeSprint ? GetStaminaSprintFactor() : 0.76f;
            if (ball != null && ball.CurrentOwner == this && !IsShieldingBall)
                speedMult *= Mathf.Lerp(0.89f, 0.96f, agilityNorm);
            if (_hissatsuBuffTimer > 0f) speedMult *= _hissatsuSpeedMult;

            ApplyCrispCleatVelocity(wishDir, topSpeed * speedMult, dt);

            MovePlanarWithBounds(_planarVelocity * dt);

            if (visualRig != null)
            {
                SyncVisualRigDribbleBlendState(wishDir);
                visualRig.SetShieldingStance(IsShieldingBall, _shieldPressure01);
                visualRig.UpdateProceduralAnimation(_planarVelocity, activeSprint, dt);
            }
        }

        private void ApplyMovementFeel(Vector2 moveInput, bool sprinting, bool holdBackToGoalC, Vector3 goalCenter, float dt)
        {
            Vector3 wishDir = new Vector3(moveInput.x, 0f, moveInput.y);
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();

            float topSpeed = Profile != null ? Profile.EffectiveTopSpeed : 7.4f;
            float agilityNorm = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.agility) : 0.65f;
            float speedMult = sprinting ? 0.99f : 0.75f;
            if (holdBackToGoalC) speedMult = 0.58f;
            if (ball != null && ball.CurrentOwner == this)
                speedMult *= Mathf.Lerp(0.88f, 0.96f, agilityNorm); // 민첩성 기반 드리블 감속 반영

            float aiTargetSpeed = topSpeed * speedMult;
            EvaluateSharpTurnAndMomentum(wishDir, ref aiTargetSpeed, dt);

            Vector3 targetVel = wishDir * aiTargetSpeed;
            float accel = Profile != null ? Profile.EffectiveAcceleration : 20f;
            float decel = accel * 1.18f;

            float rate = wishDir.sqrMagnitude > 0.02f ? accel : decel;
            _planarVelocity = Vector3.MoveTowards(_planarVelocity, targetVel, rate * dt);

            MovePlanarWithBounds(_planarVelocity * dt);

            // 회전 반응성 (민첩성 + 키·몸무게 체감 반영 + SmoothDampAngle로 부드러운 가감속 턴!)
            float turnSpeed = Profile != null ? Profile.EffectiveTurnSpeed : 12f;
            float aiTurnSmoothTime = Mathf.Clamp(0.68f / Mathf.Max(6f, turnSpeed), 0.042f, 0.088f);
            float curYaw = transform.eulerAngles.y;
            if (holdBackToGoalC)
            {
                // C키를 누르면 골문을 등지는 자세(오버헤드킥 준비 자세!)를 자연스럽게 유지
                Vector3 backDir = -(goalCenter - transform.position);
                backDir.y = 0f;
                if (backDir.sqrMagnitude > 0.01f)
                {
                    float targetYaw = Quaternion.LookRotation(backDir.normalized, Vector3.up).eulerAngles.y;
                    float nextYaw = Mathf.SmoothDampAngle(curYaw, targetYaw, ref _turnYawSmoothVel, aiTurnSmoothTime, 1080f, dt);
                    transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);
                }
            }
            else if (wishDir.sqrMagnitude > 0.03f)
            {
                float targetYaw = Quaternion.LookRotation(wishDir.normalized, Vector3.up).eulerAngles.y;
                float nextYaw = Mathf.SmoothDampAngle(curYaw, targetYaw, ref _turnYawSmoothVel, aiTurnSmoothTime, 1080f, dt);
                transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);
            }
            else
            {
                _turnYawSmoothVel = Mathf.MoveTowards(_turnYawSmoothVel, 0f, 2000f * dt);
            }

            if (visualRig != null)
            {
                SyncVisualRigDribbleBlendState(wishDir);
                visualRig.UpdateProceduralAnimation(_planarVelocity, sprinting && wishDir.sqrMagnitude > 0.1f, dt);
            }
        }

        private void FireGroundShot(Vector2 aimInput)
        {
            _isChargingShot = false;
            float charge = Mathf.Clamp(_shotCharge01, 0.20f, 1.0f);
            _shotCharge01 = 0f;
            RecordShotPowerFlash(charge, _chargingFinesse);

            if (ball == null) return;

            float d = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));
            if (ball.CurrentOwner != this && d > 2.2f)
                return;

            // 골문 쪽으로 상체 회전 (1인칭 플레이어는 멀미 방지를 위해 부드럽게 보정만 수행)
            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Vector3 aimDir = (goalCenter - transform.position);
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude > 0.01f)
            {
                if (isAI)
                {
                    transform.rotation = Quaternion.LookRotation(aimDir.normalized);
                }
                else
                {
                    float goalYaw = Quaternion.LookRotation(aimDir.normalized).eulerAngles.y;
                    if (Mathf.Abs(Mathf.DeltaAngle(FirstPersonYaw, goalYaw)) > 55f)
                    {
                        FirstPersonYaw = Mathf.LerpAngle(FirstPersonYaw, goalYaw, 0.45f);
                        transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
                    }
                }
            }

            ShotType sType = _chipShotRequested
                ? ShotType.ChipShot
                : (_lowDrivenRequested
                    ? ShotType.LowDriven
                    : (_chargingFinesse ? ShotType.FinesseCurve : ShotType.Normal));
            _chipShotRequested = false;
            _lowDrivenRequested = false;

            ComputedShotResult result = ShotCalculator.ComputeShot(
                this, ball, targetGoalkeeper, attackingGoalSign, sType, charge, aimInput);

            if (visualRig != null)
                visualRig.TriggerNormalKick(result.metadata.footUsed, _chargingFinesse || sType == ShotType.ChipShot);

            Vector3 footWorld = visualRig != null
                ? visualRig.GetFootWorldPosition(result.metadata.footUsed)
                : ball.transform.position;

            ball.LaunchShot(
                result.metadata,
                result.launchVelocity,
                result.magnusAcceleration,
                result.curveDuration,
                result.spinAngularVelocity);

            if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.TriggerShotImpactVfx(
                    footWorld, ball, result.launchVelocity.normalized, result.metadata.vfxType, isAcrobatic: false);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.28f + charge * 0.16f, 0.22f);

            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(0.95f);

            OnShotFeedback?.Invoke(result.feedbackSummary, result.metadata.usedWeakFoot);
        }

        private void FireDragCurveShot(Vector2 aimInput, float curveBias)
        {
            _isChargingShot = false;
            _isDraggingCurveShot = false;
            float charge = Mathf.Clamp(_shotCharge01, 0.22f, 1.0f);
            _shotCharge01 = 0f;
            RecordShotPowerFlash(charge, isCurve: true);

            if (ball == null) return;

            float d = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));
            if (ball.CurrentOwner != this && d > 2.2f)
                return;

            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Vector3 aimDir = (goalCenter - transform.position);
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude > 0.01f && !isAI)
            {
                float goalYaw = Quaternion.LookRotation(aimDir.normalized).eulerAngles.y;
                if (Mathf.Abs(Mathf.DeltaAngle(FirstPersonYaw, goalYaw)) > 55f)
                {
                    FirstPersonYaw = Mathf.LerpAngle(FirstPersonYaw, goalYaw, 0.45f);
                    transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
                }
            }

            ComputedShotResult result = ShotCalculator.ComputeShot(
                this, ball, targetGoalkeeper, attackingGoalSign, ShotType.FinesseCurve, charge, aimInput, curveBias);

            if (visualRig != null)
                visualRig.TriggerNormalKick(result.metadata.footUsed, finesse: true);

            Vector3 footWorld = visualRig != null
                ? visualRig.GetFootWorldPosition(result.metadata.footUsed)
                : ball.transform.position;

            ball.LaunchShot(
                result.metadata,
                result.launchVelocity,
                result.magnusAcceleration,
                result.curveDuration,
                result.spinAngularVelocity);

            if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.TriggerShotImpactVfx(
                    footWorld, ball, result.launchVelocity.normalized, result.metadata.vfxType, isAcrobatic: false);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.34f + charge * 0.18f, 0.24f);

            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.10f);

            string footCurveLabel = result.metadata.footUsed == PreferredFoot.Right
                ? "오른발 인사이드 감아차기 (우->좌)"
                : "왼발 인사이드 감아차기 (좌->우)";
            string dirStr = Mathf.Abs(curveBias) > 0.01f
                ? (curveBias > 0f ? "우측 감아차기 궤적" : "좌측 감아차기 궤적")
                : footCurveLabel;
            string toast = $"🌀 [감아차기] {dirStr}! {result.feedbackSummary}";
            OnShotFeedback?.Invoke(toast, result.metadata.usedWeakFoot);
        }

        /// <summary>
        /// 오버헤드킥 & 시저스 발리 시네마틱 시퀀스:
        /// 1) 자세 잡을 때 카메라 줌 인 + 화면 부르르 떨림 + 슬로모션 도약!
        /// 2) 발끝이 공에 닿는 정점 순간! 히트스톱 + 불꽃/레이저 랜덤 이펙트 폭발 + 초고속 슈팅 발사!
        /// </summary>
        private IEnumerator ExecuteAcrobaticKickRoutine(ShotType acrobaticType, Vector2 aimInput)
        {
            if (ball == null) yield break;

            _isInAcrobaticRoutine = true;
            _planarVelocity = Vector3.zero;
            ball.SetOwner(null);

            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            PreferredFoot strikeFoot = ShotCalculator.DetermineStrikingFoot(this, ball.transform.position, goalCenter, acrobaticType, aimInput);

            // AI는 3인칭 전신 백플립 각도 정렬, 1인칭 플레이어는 정면 공중의 공과 치솟는 축구화를 직관적으로 응시!
            Vector3 toGoal = (goalCenter - transform.position);
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f) toGoal = Vector3.right * attackingGoalSign;
            toGoal.Normalize();

            float startYaw = FirstPersonYaw;
            float goalYaw = Quaternion.LookRotation(toGoal, Vector3.up).eulerAngles.y;

            if (isAI)
            {
                if (acrobaticType == ShotType.OverheadKick)
                    transform.rotation = Quaternion.LookRotation(-toGoal, Vector3.up);
                else
                    transform.rotation = Quaternion.LookRotation(toGoal, Vector3.up);
            }

            // 공 타격 정점 위치 계산 (선수 앞쪽 상단 1.60~2.15m 지점)
            Vector3 startPlayerPos = transform.position;
            Vector3 ballStartPos = ball.transform.position;
            Vector3 strikeApexBallPos = isAI
                ? new Vector3(
                    Mathf.Lerp(startPlayerPos.x, ballStartPos.x, 0.65f),
                    Mathf.Clamp(ballStartPos.y, 1.55f, 2.25f),
                    Mathf.Lerp(startPlayerPos.z, ballStartPos.z, 0.65f))
                : new Vector3(
                    startPlayerPos.x + toGoal.x * 0.88f,
                    Mathf.Clamp(ballStartPos.y, 1.65f, 2.20f),
                    startPlayerPos.z + toGoal.z * 0.88f);

            Vector3 targetPlayerGroundPos = isAI
                ? (new Vector3(strikeApexBallPos.x, 0f, strikeApexBallPos.z) - (-toGoal * 0.25f))
                : startPlayerPos;

            // 카메라 줌인 + 화면 떨림 시작! (1인칭 도약 줌인 + 텐션 진동!)
            if (!isAI && DynamicSoccerCamera.Instance != null)
            {
                DynamicSoccerCamera.Instance.BeginAcrobaticWindupZoom(transform, 0.065f);
            }

            if (visualRig != null)
            {
                if (acrobaticType == ShotType.OverheadKick)
                    visualRig.TriggerOverheadKick(strikeFoot, 0.76f);
                else
                    visualRig.TriggerScissorsVolley(strikeFoot, 0.68f);
            }

            // 슬로모션 자세 잡기 구간 (실제 시간 약 0.34초 동안 극적인 공중 도약!)
            Time.timeScale = !isAI ? 0.32f : 1.0f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            ball.Rb.linearVelocity = Vector3.zero;
            ball.Rb.angularVelocity = Vector3.zero;

            float windupRealtime = 0.34f;
            float elapsed = 0f;
            while (elapsed < windupRealtime)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / windupRealtime);
                transform.position = Vector3.Lerp(startPlayerPos, targetPlayerGroundPos, t);
                ball.transform.position = Vector3.Lerp(ballStartPos, strikeApexBallPos, t);

                if (!isAI)
                {
                    FirstPersonYaw = Mathf.LerpAngle(startYaw, goalYaw, t);
                    FirstPersonEulerPitch = Mathf.Lerp(FirstPersonEulerPitch, -20f, Time.unscaledDeltaTime * 12f);
                    transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
                }

                yield return null;
            }

            // === 발이 공에 닿는 정점 임팩트 프레임!! ===
            Time.timeScale = !isAI ? 0.05f : 1.0f; // 짜릿한 0.045초 히트스톱!
            if (DynamicSoccerCamera.Instance != null)
            {
                DynamicSoccerCamera.Instance.EndAcrobaticWindupZoom();
                DynamicSoccerCamera.Instance.TriggerImpactShake(isAI ? 0.14f : 0.22f, 0.30f);
            }
            if (GoalCelebrationManager.Instance != null)
            {
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.65f);
            }

            ComputedShotResult shotResult = ShotCalculator.ComputeShot(
                this, ball, targetGoalkeeper, attackingGoalSign, acrobaticType, 0.84f, aimInput);

            Vector3 footContactPos = visualRig != null
                ? visualRig.GetFootWorldPosition(strikeFoot)
                : strikeApexBallPos;

            if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.TriggerShotImpactVfx(
                    footContactPos,
                    ball,
                    shotResult.launchVelocity.normalized,
                    shotResult.metadata.vfxType,
                    isAcrobatic: true);
            }

            yield return new WaitForSecondsRealtime(0.048f);

            // 정상 속도로 복귀하며 대포알 아크로바틱 슛 발사!!
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = 0.02f;

            if (!isAI)
            {
                // 발사 직후 골문으로 날아가는 불꽃/레이저 궤적을 1인칭 정면 시야로 감상!
                FirstPersonEulerPitch = 6.0f;
            }

            ball.LaunchShot(
                shotResult.metadata,
                shotResult.launchVelocity,
                shotResult.magnusAcceleration,
                shotResult.curveDuration,
                shotResult.spinAngularVelocity);
            RecordShotPowerFlash(0.86f, isCurve: false);

            OnShotFeedback?.Invoke("🌟 " + shotResult.feedbackSummary, shotResult.metadata.usedWeakFoot);

            // 착지 후 모션 마무리 대기
            yield return new WaitForSeconds(0.36f);
            _isInAcrobaticRoutine = false;
        }

        private void ResetCloneComboState()
        {
            _cloneComboStage = 0;
            _cloneComboTimer = 0f;
            _clonePendingFirstDShot = false;
            _cloneFirstDHeldTime = 0f;
            _clonePendingCharge01 = 0f;
        }

        private void CleanupActiveCloneShotObjects()
        {
            for (int i = 0; i < _activeCloneObjects.Count; i++)
            {
                if (_activeCloneObjects[i] != null)
                {
                    if (Application.isPlaying) Destroy(_activeCloneObjects[i]);
                    else DestroyImmediate(_activeCloneObjects[i]);
                }
            }
            _activeCloneObjects.Clear();

            if (visualRig != null)
            {
                visualRig.SetIndicatorsSuppressed(false);
                visualRig.SetChargingFootAura(false, PreferredFoot.Right);
                if (_isInCloneShotRoutine)
                    visualRig.SetFirstPersonViewMode(_cloneSavedFirstPersonMode);
            }

            if (ball != null)
                ball.IsLockedForCinematic = false;

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.EndCloneShotFocus();

            _isInCloneShotRoutine = false;
        }

        /// <summary>
        /// ↓ × 2 -> D -> D 커맨드 인식기.
        /// ↓↓ 상태에서 첫 D를 짧게 눌렀을 때는 두 번째 D 입력을 0.42초 대기한 뒤,
        /// 두 번째 D가 들어오면 분신 슛 발동 / 안 들어오면 일반 슛을 자연스럽게 발사합니다.
        /// </summary>
        private bool HandleCloneShotComboInput(
            Keyboard kb,
            Vector2 moveInput,
            bool hasBall,
            bool nearPlayableGroundBall,
            out bool suppressNormalShootThisFrame)
        {
            suppressNormalShootThisFrame = false;
            bool canCloneBall = hasBall || nearPlayableGroundBall;

            if (_cloneComboStage > 0)
            {
                _cloneComboTimer -= Time.unscaledDeltaTime;
                if (_cloneComboTimer <= 0f)
                {
                    bool firePending = _cloneComboStage == 3 && _clonePendingFirstDShot && !_isChargingShot && canCloneBall;
                    Vector2 pendingAim = _clonePendingAimInput;
                    float pendingCharge = _clonePendingCharge01;
                    ResetCloneComboState();
                    if (firePending)
                    {
                        _shotCharge01 = Mathf.Max(pendingCharge, 0.42f);
                        FireGroundShot(pendingAim);
                        return true;
                    }
                }
            }

            if (kb == null)
                return false;

            if (_cloneComboStage == 3 && kb.dKey.isPressed)
            {
                _cloneFirstDHeldTime += Time.unscaledDeltaTime;
                if (_cloneFirstDHeldTime >= 0.16f)
                {
                    // D를 길게 누르고 있으면 일반 차징 슛 의도로 판단해 콤보 대기 즉시 해제 (입력 지연 ZERO!)
                    ResetCloneComboState();
                }
            }

            // 다른 액션 키 입력 시 커맨드 초기화
            if (kb.sKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame ||
                kb.aKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame)
            {
                ResetCloneComboState();
            }

            // 의도적인 빠른 밑에 화살표(↓) 2연타(0.28초 이내)만 감지 -> 일반 하향 드리블 시 슛 지연 방지!
            if (kb.downArrowKey.wasPressedThisFrame)
            {
                if (_cloneComboStage == 0)
                {
                    _cloneComboStage = 1;
                    _cloneComboTimer = 0.28f;
                }
                else if (_cloneComboStage == 1)
                {
                    _cloneComboStage = 2;
                    _cloneComboTimer = 0.55f;
                }
                else if (_cloneComboStage == 2)
                {
                    _cloneComboTimer = 0.55f;
                }
                else if (_cloneComboStage == 3)
                {
                    _cloneComboStage = 1;
                    _cloneComboTimer = 0.28f;
                    _clonePendingFirstDShot = false;
                }
            }

            // D -> D 입력 감지
            if (kb.dKey.wasPressedThisFrame)
            {
                if (_cloneComboStage == 3 && _cloneShotCooldown <= 0f)
                {
                    float ballDist = ball != null
                        ? Vector2.Distance(
                            new Vector2(transform.position.x, transform.position.z),
                            new Vector2(ball.transform.position.x, ball.transform.position.z))
                        : 999f;
                    bool ballReady = canCloneBall || (ball != null && (ball.CurrentOwner == null || ball.CurrentOwner == this) && ballDist <= 2.65f);

                    if (ballReady)
                    {
                        ResetCloneComboState();
                        _isChargingShot = false;
                        _shotCharge01 = 0f;
                        _isDraggingCurveShot = false;
                        _finesseShotRequested = false;
                        StartCoroutine(ExecuteCloneShotRoutine(moveInput));
                        return true;
                    }

                    ResetCloneComboState();
                }
                else if (_cloneComboStage == 2 && canCloneBall && _cloneShotCooldown <= 0f)
                {
                    _cloneComboStage = 3;
                    _cloneComboTimer = 0.18f;
                    _clonePendingFirstDShot = true;
                    _cloneFirstDHeldTime = 0f;
                    _clonePendingCharge01 = 0.42f;
                    _clonePendingAimInput = moveInput;

                    _isChargingShot = true;
                    _shotCharge01 = 0.14f;
                    _finesseShotRequested = ReadHoldZ();
                    BeginExternalCurveDragTracking();
                    suppressNormalShootThisFrame = true;
                    return false;
                }
            }

            // ↓↓ 상태에서 첫 D를 짧게 떼면 0.18초만 두 번째 D 대기 후 즉각 일반 슛 발사
            if (kb.dKey.wasReleasedThisFrame && _cloneComboStage == 3 && _clonePendingFirstDShot && _cloneFirstDHeldTime < 0.16f)
            {
                _clonePendingCharge01 = Mathf.Max(_shotCharge01, 0.42f);
                _clonePendingAimInput = moveInput;
                _cloneComboTimer = Mathf.Max(_cloneComboTimer, 0.18f);
                _isChargingShot = false;
                EndExternalCurveDragTracking();
                _finesseShotRequested = false;
                suppressNormalShootThisFrame = true;
                return false;
            }

            return false;
        }

        /// <summary>
        /// 분신 슛 (↓ × 2 -> D -> D) 시퀀스:
        /// 공 1개를 가운데에 두고, 슛 쏘는 선수와 100% 똑같이 생긴 3명(본체 1 + 분신 2)이
        /// 좌/중/우 3방향 부채꼴로 전개해 동시에 중앙의 공을 향해 쇄도하며 랜덤 1명이 차는 필살 슛!
        /// </summary>
        private IEnumerator ExecuteCloneShotRoutine(Vector2 aimInput)
        {
            if (ball == null) yield break;

            _isInCloneShotRoutine = true;
            _cloneShotCooldown = 0.85f;
            _planarVelocity = Vector3.zero;

            ball.SetOwner(null);
            ball.IsLockedForCinematic = true;
            ball.Rb.linearVelocity = Vector3.zero;
            ball.Rb.angularVelocity = Vector3.zero;

            if (_groundBallArrowRoot != null)
                _groundBallArrowRoot.gameObject.SetActive(false);

            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Vector3 originPos = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 originBallPos = new Vector3(ball.transform.position.x, SoccerBall.BallRadius, ball.transform.position.z);

            // 공 1개를 가운데 기준점으로 고정 (경기장 경계 안쪽 여유 확보)
            Vector3 centerBallGround = new Vector3(
                Mathf.Clamp(originBallPos.x, -ShotCalculator.PitchHalfLength + 2.8f, ShotCalculator.PitchHalfLength - 2.8f),
                0f,
                Mathf.Clamp(originBallPos.z, -ShotCalculator.PitchHalfWidth + 2.8f, ShotCalculator.PitchHalfWidth - 2.8f));
            Vector3 centerBallPos = new Vector3(centerBallGround.x, SoccerBall.BallRadius, centerBallGround.z);

            Vector3 toGoal = goalCenter - centerBallGround;
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f) toGoal = Vector3.right * attackingGoalSign;
            toGoal.Normalize();
            Quaternion faceGoalRot = Quaternion.LookRotation(toGoal, Vector3.up);

            // 3명 중 랜덤 1명 선정 (0: 왼쪽 분신, 1: 중앙 분신, 2: 오른쪽 분신)
            int chosenSlot = UnityEngine.Random.Range(0, 3);
            PreferredFoot strikeFoot = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;

            // 본체 마커/1인칭 숨김 해제 -> 3명이 겉보기에 완전히 동일하게 보이도록 설정!
            _cloneSavedFirstPersonMode = visualRig != null && visualRig.IsFirstPersonMode;
            if (visualRig != null)
            {
                visualRig.SetFirstPersonViewMode(false);
                visualRig.SetIndicatorsSuppressed(true);
            }

            PlayerVisualRig[] rigs = new PlayerVisualRig[3];
            Transform[] actors = new Transform[3];
            List<GameObject> decoyClones = new List<GameObject>(2);

            for (int i = 0; i < 3; i++)
            {
                if (i == chosenSlot)
                {
                    rigs[i] = visualRig;
                    actors[i] = transform;
                }
                else
                {
                    GameObject cloneGo = new GameObject($"CloneShooter_{i}");
                    cloneGo.transform.position = originPos;
                    cloneGo.transform.rotation = faceGoalRot;
                    PlayerVisualRig cloneRig = cloneGo.AddComponent<PlayerVisualRig>();
                    cloneRig.BuildFromProfile(Profile, isGoalkeeper: false);
                    cloneRig.SetFirstPersonViewMode(false);
                    cloneRig.SetIndicatorsSuppressed(true);

                    rigs[i] = cloneRig;
                    actors[i] = cloneGo.transform;

                    _activeCloneObjects.Add(cloneGo);
                    decoyClones.Add(cloneGo);
                }
            }

            // 가운데 공을 중심으로 좌(-56°) / 중(0°) / 우(+56°) 3방향에서 3명이 또렷하게 펼쳐지며 동시에 쇄도!
            float[] approachAnglesDeg = { -56f, 0f, 56f };
            Vector3[] approachDirs = new Vector3[3];
            Quaternion[] faceBallRots = new Quaternion[3];
            Vector3[] standPos = new Vector3[3];
            Vector3[] strikePos = new Vector3[3];

            for (int i = 0; i < 3; i++)
            {
                approachDirs[i] = (Quaternion.Euler(0f, approachAnglesDeg[i], 0f) * toGoal).normalized;
                faceBallRots[i] = Quaternion.LookRotation(approachDirs[i], Vector3.up);
                standPos[i] = centerBallGround - approachDirs[i] * 2.75f;
                standPos[i].y = 0f;
                float strikeDist = (i == chosenSlot) ? 0.74f : 1.05f;
                strikePos[i] = centerBallGround - approachDirs[i] * strikeDist;
                strikePos[i].y = 0f;
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.BeginCloneShotFocus(centerBallGround, toGoal);

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.TriggerCloneMirageBurstVfx(originPos, isVanish: false);

            OnShotFeedback?.Invoke("👥 [분신 슛 발동!!] 가운데 공을 향해 3명의 분신 전개 — 누가 찰지 모른다!!", false);

            // 1단계: 공 1개를 가운데에 두고 3명의 동일한 분신이 3방향 부채꼴로 전개 (슬로모션 연출)
            Time.timeScale = 0.34f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            float splitDur = 0.44f;
            float elapsed = 0f;
            while (elapsed < splitDur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / splitDur);
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                ball.transform.position = Vector3.Lerp(originBallPos, centerBallPos, ease);

                for (int i = 0; i < 3; i++)
                {
                    if (actors[i] != null)
                    {
                        actors[i].position = Vector3.Lerp(originPos, standPos[i], ease);
                        actors[i].rotation = Quaternion.Slerp(actors[i].rotation, faceBallRots[i], 1f - Mathf.Exp(-18f * udt));
                    }
                    if (rigs[i] != null)
                        rigs[i].UpdateProceduralAnimation(approachDirs[i] * 7.2f, true, udt);
                }
                yield return null;
            }

            ball.transform.position = centerBallPos;

            // 각 분신 전개 지점 잔상 플래시 + 발끝 차징 오라 점등!
            for (int i = 0; i < 3; i++)
            {
                if (rigs[i] != null)
                    rigs[i].SetChargingFootAura(true, strikeFoot);
                if (i != 1 && ImpactVfxManager.Instance != null)
                    ImpactVfxManager.Instance.TriggerCloneMirageBurstVfx(standPos[i], isVanish: false);
            }

            // 2단계: 3명의 분신이 동시에 중앙의 공을 향해 쇄도하며 슈팅 강타 모션!!
            float runupDur = 0.54f;
            elapsed = 0f;
            bool kickAnimTriggered = false;
            while (elapsed < runupDur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / runupDur);

                if (!kickAnimTriggered && t >= 0.14f)
                {
                    kickAnimTriggered = true;
                    for (int i = 0; i < 3; i++)
                    {
                        if (rigs[i] != null)
                        {
                            float laneSign = i == 0 ? -1f : (i == 2 ? 1f : 1f);
                            rigs[i].TriggerCloneStrike(strikeFoot, 0.58f, laneSign);
                        }
                    }
                }

                ball.transform.position = centerBallPos;

                for (int i = 0; i < 3; i++)
                {
                    if (actors[i] != null)
                    {
                        actors[i].position = Vector3.Lerp(standPos[i], strikePos[i], t);
                        actors[i].rotation = faceBallRots[i];
                    }
                    if (rigs[i] != null)
                        rigs[i].UpdateProceduralAnimation(approachDirs[i] * 6.2f, true, udt);
                }
                yield return null;
            }

            // 3단계: 임팩트 순간 3명이 동시에 차는 장면을 0.12초간 또렷하게 보여준 뒤, 가짜 분신 2명 소멸!
            Time.timeScale = 0.05f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            float impactHold = 0.12f;
            float holdElapsed = 0f;
            while (holdElapsed < impactHold)
            {
                float udt = Time.unscaledDeltaTime;
                holdElapsed += udt;
                for (int i = 0; i < 3; i++)
                {
                    if (rigs[i] != null)
                        rigs[i].UpdateProceduralAnimation(Vector3.zero, false, udt);
                }
                yield return null;
            }

            for (int i = 0; i < 3; i++)
            {
                if (i != chosenSlot && ImpactVfxManager.Instance != null)
                    ImpactVfxManager.Instance.TriggerCloneMirageBurstVfx(strikePos[i], isVanish: true);
            }

            for (int i = 0; i < decoyClones.Count; i++)
            {
                if (decoyClones[i] != null)
                    Destroy(decoyClones[i]);
            }
            _activeCloneObjects.Clear();

            // 실제 키커(랜덤으로 선택된 분신)가 가운데 공을 강타!
            transform.position = strikePos[chosenSlot];
            transform.rotation = faceBallRots[chosenSlot];
            FirstPersonYaw = faceGoalRot.eulerAngles.y;
            FirstPersonEulerPitch = 6.0f;
            ball.transform.position = centerBallPos;

            float laneCurveBias = chosenSlot == 0 ? 0.92f : (chosenSlot == 2 ? -0.92f : 0f);
            ComputedShotResult shotResult = ShotCalculator.ComputeShot(
                this, ball, targetGoalkeeper, attackingGoalSign, ShotType.CloneShot, 0.90f, aimInput, laneCurveBias);

            Vector3 footContactPos = visualRig != null
                ? visualRig.GetFootWorldPosition(shotResult.metadata.footUsed)
                : centerBallPos;

            if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.TriggerShotImpactVfx(
                    footContactPos,
                    ball,
                    shotResult.launchVelocity.normalized,
                    shotResult.metadata.vfxType,
                    isAcrobatic: true);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.36f, 0.28f);

            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.55f);

            yield return new WaitForSecondsRealtime(0.048f);

            // 정상 속도 복귀 & 분신 슛 발사!
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = 0.02f;

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.EndCloneShotFocus();

            ball.LaunchShot(
                shotResult.metadata,
                shotResult.launchVelocity,
                shotResult.magnusAcceleration,
                shotResult.curveDuration,
                shotResult.spinAngularVelocity);
            RecordShotPowerFlash(0.92f, isCurve: chosenSlot != 1);

            string slotName = chosenSlot == 0 ? "왼쪽 분신" : (chosenSlot == 1 ? "중앙 분신" : "오른쪽 분신");
            OnShotFeedback?.Invoke($"👥 [분신 슛!!] 3명 중 【{slotName}】이 슈팅! {shotResult.feedbackSummary}", shotResult.metadata.usedWeakFoot);

            // 4단계: 실제 키커 팔로우스루 마무리
            float followDur = 0.22f;
            elapsed = 0f;
            while (elapsed < followDur)
            {
                elapsed += Time.deltaTime;
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, Time.deltaTime);
                yield return null;
            }

            if (visualRig != null)
            {
                visualRig.SetChargingFootAura(false, strikeFoot);
                visualRig.SetIndicatorsSuppressed(false);
                visualRig.SetFirstPersonViewMode(_cloneSavedFirstPersonMode);
            }
            _isInCloneShotRoutine = false;
        }

        private void ResetFireTornadoComboState()
        {
            _fireTornadoComboWaitingSecondZD = false;
            _fireTornadoComboTimer = 0f;
            _fireTornadoFirstDHeldTime = 0f;
            _fireTornadoPendingCharge01 = 0f;
        }

        private void CleanupActiveFireTornado()
        {
            if (_activeFireTornadoVfx != null)
            {
                if (Application.isPlaying) Destroy(_activeFireTornadoVfx);
                else DestroyImmediate(_activeFireTornadoVfx);
                _activeFireTornadoVfx = null;
            }

            if (visualRig != null)
            {
                visualRig.SetChargingFootAura(false, PreferredFoot.Right);
                if (_isInFireTornadoRoutine)
                    visualRig.SetFirstPersonViewMode(_fireTornadoSavedFirstPersonMode);
            }

            if (ball != null)
                ball.IsLockedForCinematic = false;

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.EndFireTornadoFocus();

            _isInFireTornadoRoutine = false;
        }

        /// <summary>
        /// Z+D × 2 (Z를 누른 채 D 두 번 / Z+D 연타 / Z→D→Z→D 빠른 연타 모두 지원) 커맨드 인식기.
        /// 첫 Z+D를 짧게 뗐을 때 0.42초 동안 두 번째 Z+D를 대기하며, 입력이 없으면 일반 감아차기(Z+D)로 발사됩니다.
        /// </summary>
        private bool HandleFireTornadoComboInput(
            Keyboard kb,
            Vector2 moveInput,
            bool hasBall,
            bool nearPlayableGroundBall,
            out bool suppressNormalShootThisFrame)
        {
            suppressNormalShootThisFrame = false;
            bool canStrikeBall = hasBall || nearPlayableGroundBall;

            if (kb != null && (kb.zKey.isPressed || kb.zKey.wasPressedThisFrame))
                _lastZActiveUnscaledTime = Time.unscaledTime;

            bool zComboActive = ReadHoldZ() || (Time.unscaledTime - _lastZActiveUnscaledTime <= 0.10f);

            if (_fireTornadoComboWaitingSecondZD)
            {
                _fireTornadoComboTimer -= Time.unscaledDeltaTime;
                if (_fireTornadoComboTimer <= 0f)
                {
                    bool firePendingFinesse = !_isChargingShot && canStrikeBall;
                    Vector2 pendingAim = _fireTornadoPendingAimInput;
                    float pendingCharge = _fireTornadoPendingCharge01;
                    ResetFireTornadoComboState();
                    if (firePendingFinesse)
                    {
                        _shotCharge01 = Mathf.Max(pendingCharge, 0.58f);
                        FireDragCurveShot(pendingAim, 0f);
                        return true;
                    }
                }
            }

            if (kb == null)
                return false;

            if (_fireTornadoComboWaitingSecondZD && kb.dKey.isPressed && _isChargingShot)
            {
                _fireTornadoFirstDHeldTime += Time.unscaledDeltaTime;
                if (_fireTornadoFirstDHeldTime >= 0.16f)
                {
                    // Z+D를 차징 중이면 2연타 대기 즉시 해제 -> 떼는 순간 0ms 지연으로 감아차기 발사!
                    ResetFireTornadoComboState();
                }
            }

            if (kb.sKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame ||
                kb.aKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame)
            {
                ResetFireTornadoComboState();
            }

            if (kb.dKey.wasPressedThisFrame && zComboActive && _fireTornadoCooldown <= 0f)
            {
                if (_fireTornadoComboWaitingSecondZD)
                {
                    float ballDist = ball != null
                        ? Vector2.Distance(
                            new Vector2(transform.position.x, transform.position.z),
                            new Vector2(ball.transform.position.x, ball.transform.position.z))
                        : 999f;
                    bool ballReady = canStrikeBall || (ball != null && (ball.CurrentOwner == null || ball.CurrentOwner == this) && ballDist <= 2.75f);

                    if (ballReady)
                    {
                        ResetFireTornadoComboState();
                        ResetCloneComboState();
                        _isChargingShot = false;
                        _shotCharge01 = 0f;
                        _isDraggingCurveShot = false;
                        _finesseShotRequested = false;
                        StartCoroutine(ExecuteFireTornadoRoutine(moveInput));
                        return true;
                    }

                    ResetFireTornadoComboState();
                }
                else if (canStrikeBall)
                {
                    _fireTornadoComboWaitingSecondZD = true;
                    _fireTornadoComboTimer = 0.19f;
                    _fireTornadoFirstDHeldTime = 0f;
                    _fireTornadoPendingCharge01 = 0.58f;
                    _fireTornadoPendingAimInput = moveInput;

                    _isChargingShot = true;
                    _shotCharge01 = 0.14f;
                    _finesseShotRequested = true;
                    BeginExternalCurveDragTracking();
                    suppressNormalShootThisFrame = true;
                    return false;
                }
            }

            if (kb.dKey.wasReleasedThisFrame && _fireTornadoComboWaitingSecondZD && _fireTornadoFirstDHeldTime < 0.16f)
            {
                _fireTornadoPendingCharge01 = Mathf.Max(_shotCharge01, 0.58f);
                _fireTornadoPendingAimInput = moveInput;
                _fireTornadoComboTimer = Mathf.Max(_fireTornadoComboTimer, 0.18f);
                _isChargingShot = false;
                EndExternalCurveDragTracking();
                _finesseShotRequested = false;
                suppressNormalShootThisFrame = true;
                return false;
            }

            return false;
        }

        /// <summary>
        /// 썬더일레븐 고엔지 시그니처 필살기 '파이어 토네이도' (Z+D × 2):
        /// 1) 공을 하늘로 띄우며 화염 회오리 기둥 전개
        /// 2) 공중 2.2m 높이에서 불길에 휩싸여 초고속 3회전(1080°) 토네이도 스핀
        /// 3) 정점 아크로바틱 화염 오버헤드/시저스 강타 + 히트스톱 + 불꽃 유성 슈팅 발사!!
        /// </summary>
        private IEnumerator ExecuteFireTornadoRoutine(Vector2 aimInput)
        {
            if (ball == null) yield break;

            _isInFireTornadoRoutine = true;
            _fireTornadoCooldown = 1.0f;
            _planarVelocity = Vector3.zero;

            ball.SetOwner(null);
            ball.IsLockedForCinematic = true;
            ball.Rb.linearVelocity = Vector3.zero;
            ball.Rb.angularVelocity = Vector3.zero;

            if (_groundBallArrowRoot != null)
                _groundBallArrowRoot.gameObject.SetActive(false);

            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Vector3 originPos = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 toGoal = goalCenter - originPos;
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f) toGoal = Vector3.right * attackingGoalSign;
            toGoal.Normalize();
            Quaternion faceGoalRot = Quaternion.LookRotation(toGoal, Vector3.up);

            transform.rotation = faceGoalRot;
            FirstPersonYaw = faceGoalRot.eulerAngles.y;

            PreferredFoot strikeFoot = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;
            float hScale = Profile != null ? Profile.HeightScale : 1f;

            // 1인칭 시점이었다면 잠시 3인칭 전신으로 전환해 공중 화염 회오리 스핀을 완벽히 감상!
            _fireTornadoSavedFirstPersonMode = visualRig != null && visualRig.IsFirstPersonMode;
            if (visualRig != null)
            {
                visualRig.SetFirstPersonViewMode(false);
                visualRig.TriggerFireTornado(strikeFoot, 1.48f);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.BeginFireTornadoFocus(transform, toGoal);

            if (ImpactVfxManager.Instance != null)
                _activeFireTornadoVfx = ImpactVfxManager.Instance.SpawnFireTornadoVortex(transform, durationRealtime: 1.44f);

            OnShotFeedback?.Invoke("🔥 [파이어 토네이도!!] 공중 4회전 화염 토네이도 스핀 전개!!", false);

            Vector3 ballStartPos = ball.transform.position;
            Vector3 ballApexPos = originPos + toGoal * 0.72f + Vector3.up * (2.92f * hScale);

            // 1단계 + 2단계: 화염 점화 -> 초고공 4회전 토네이도 스핀 -> 타격 직전 정점까지 (총 1.12초 리얼타임)
            Time.timeScale = 0.28f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            float spinAndStrikeRealtime = 1.12f;
            float elapsed = 0f;
            while (elapsed < spinAndStrikeRealtime)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / spinAndStrikeRealtime);

                // 공이 화염 회오리를 타고 정점으로 솟구쳐 살짝 공전하며 대기!
                float riseT = Mathf.Clamp01(t / 0.36f);
                float riseEase = 1f - Mathf.Pow(1f - riseT, 3f);
                Vector3 baseBall = Vector3.Lerp(ballStartPos, ballApexPos, riseEase);
                float orbitAmt = Mathf.Sin(t * Mathf.PI) * 0.18f;
                float orbitAng = elapsed * 16f;
                ball.transform.position = baseBall + new Vector3(Mathf.Cos(orbitAng) * orbitAmt, Mathf.Sin(elapsed * 10f) * 0.06f, Mathf.Sin(orbitAng) * orbitAmt);
                ball.transform.Rotate(Vector3.up * (860f * udt) + Vector3.right * (520f * udt), Space.World);

                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, udt);

                yield return null;
            }

            // === 3단계: 정점 화염 아크로바틱 강타 임팩트!! (0.085초 짜릿한 히트스톱!) ===
            ball.transform.position = ballApexPos;
            Time.timeScale = 0.04f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            ComputedShotResult shotResult = ShotCalculator.ComputeShot(
                this, ball, targetGoalkeeper, attackingGoalSign, ShotType.FireTornado, 0.96f, aimInput);

            Vector3 footContactPos = visualRig != null
                ? visualRig.GetFootWorldPosition(shotResult.metadata.footUsed)
                : ballApexPos;

            if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.TriggerFireTornadoImpactVfx(
                    footContactPos,
                    ball,
                    shotResult.launchVelocity.normalized);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.45f, 0.34f);

            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.90f);

            yield return new WaitForSecondsRealtime(0.085f);

            // 정상 속도 복귀 & 파이어 토네이도 유성 슛 발사!!
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = 0.02f;

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.EndFireTornadoFocus();

            FirstPersonEulerPitch = 6.0f;
            ball.LaunchShot(
                shotResult.metadata,
                shotResult.launchVelocity,
                shotResult.magnusAcceleration,
                shotResult.curveDuration,
                shotResult.spinAngularVelocity);
            RecordShotPowerFlash(1.0f, isCurve: false);

            OnShotFeedback?.Invoke("🔥 [파이어 토네이도!!] " + shotResult.feedbackSummary, false);

            // 4단계: 착지 팔로우스루 (남은 애니메이션 0.34초)
            float landingDur = 0.34f;
            elapsed = 0f;
            while (elapsed < landingDur)
            {
                float dtStep = Time.unscaledDeltaTime;
                elapsed += dtStep;
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, dtStep);
                yield return null;
            }

            if (visualRig != null)
            {
                visualRig.SetChargingFootAura(false, strikeFoot);
                visualRig.SetFirstPersonViewMode(_fireTornadoSavedFirstPersonMode);
            }
            _activeFireTornadoVfx = null;
            _isInFireTornadoRoutine = false;
        }

        private void PerformTackle(bool isSlide, SoccerPlayerController explicitTarget = null)
        {
            _tackleCooldown = isSlide ? 1.32f : 0.54f;
            if (visualRig != null)
                visualRig.TriggerTackle(isSlide);

            SoccerPlayerController victimCandidate = explicitTarget != null ? explicitTarget : opponent;

            Vector3 lungeDir = transform.forward;
            Vector3 desiredTargetPos = Vector3.zero;
            bool hasLungeTarget = false;

            if (explicitTarget != null)
            {
                desiredTargetPos = explicitTarget.transform.position;
                hasLungeTarget = true;
            }
            else if (ball != null)
            {
                desiredTargetPos = ball.transform.position;
                hasLungeTarget = true;
            }

            if (hasLungeTarget)
            {
                Vector3 toTarget = desiredTargetPos - transform.position;
                toTarget.y = 0f;
                float lockRange = isSlide ? 7.2f : 4.2f;
                if (toTarget.sqrMagnitude > 0.005f && toTarget.magnitude <= lockRange)
                {
                    lungeDir = toTarget.normalized;
                    if (isAI)
                    {
                        transform.rotation = Quaternion.LookRotation(lungeDir);
                    }
                    else
                    {
                        float lungeYaw = Quaternion.LookRotation(lungeDir).eulerAngles.y;
                        FirstPersonYaw = Mathf.LerpAngle(FirstPersonYaw, lungeYaw, 0.70f);
                        transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
                    }
                }
            }

            // 0초 순간이동·원거리 즉석 넘어짐 제거!
            // [A] 슬라이딩 태클 = 빠르고 긴 잔디 슬라이드(11.6 m/s, 0.56s) / [Space·D] 스탠딩 태클 = 짧고 민첩한 스텝 포크(6.4 m/s, 0.24s)
            _planarVelocity = lungeDir * (isSlide ? 11.6f : 6.4f);
            _activeTackleTimer = isSlide ? 0.56f : 0.24f;
            _activeTackleIsSlide = isSlide;
            _activeTackleDir = lungeDir;
            _activeTackleTarget = victimCandidate;
            _activeTackleResolvedBall = false;
            _activeTackleResolvedContact = false;
            _activeTackleJumpEvadeNotified = false;
        }

        private void EvaluateActiveTackleLegAndBallContact()
        {
            if (ball == null || visualRig == null) return;
            if (ball.IsHeldByGoalkeeper || ball.IsLockedForCinematic) return;

            visualRig.GetLegWorldSegments(out Vector3 myRK, out Vector3 myRF, out Vector3 myLK, out Vector3 myLF);

            // 1. 발끝/정강이 -> 공 접촉 먼저 검사 (공을 깔끔하게 먼저 건드리면 정상 태클 탈취!)
            if (!_activeTackleResolvedBall && !ball.IsAirborne)
            {
                Vector3 bp = ball.transform.position;
                float distRightFootBall = Vector3.Distance(myRF, bp);
                float distLeftFootBall = Vector3.Distance(myLF, bp);
                float minFootBallDist = Mathf.Min(distRightFootBall, distLeftFootBall);
                float ballReach = _activeTackleIsSlide ? 0.70f : 0.56f;

                if (minFootBallDist <= ballReach)
                {
                    SoccerPlayerController prevOwner = ball.CurrentOwner;
                    if (prevOwner != null && prevOwner != this)
                    {
                        if (prevOwner.JumpHeightOffset < 0.30f && !prevOwner.IsHissatsuDribbleActive && !prevOwner.IsPerformingAcrobatic)
                        {
                            // 몸통 관통 태클 탈취 원천 차단!
                            // 스탠딩 태클이 상대 몸통 너머(등 뒤/반대편)에 숨겨진 공을 뚫고 뺏으려 하면
                            // 즉석 탈취 대신 실제 피지컬 몸싸움 경합으로 전환!
                            Vector3 toCarrier = prevOwner.transform.position - transform.position;
                            toCarrier.y = 0f;
                            Vector3 toBall = bp - transform.position;
                            toBall.y = 0f;
                            float distCarrier = toCarrier.magnitude;
                            float distBall = toBall.magnitude;
                            bool blockedByCarrierBody = !_activeTackleIsSlide
                                && distCarrier > 0.05f
                                && distBall > 0.05f
                                && distCarrier + 0.16f < distBall
                                && Vector3.Dot(toCarrier / distCarrier, toBall / distBall) > 0.62f;

                            if (blockedByCarrierBody)
                            {
                                _activeTackleResolvedBall = true;
                                _activeTackleTimer = 0f;
                                Vector3 pushDir = toCarrier / distCarrier;
                                float bargeSide = Vector3.Dot(pushDir, transform.right) >= 0f ? 1f : -1f;
                                if (visualRig != null)
                                    visualRig.TriggerShoulderBarge(bargeSide, 0.38f);
                                prevOwner.ReceivePhysicalBodyContest(this, pushDir, bargePower01: 0.78f, allowSteal: true);
                            }
                            else
                            {
                                float myDefPower = Profile != null ? (Profile.defense * 0.65f + Profile.physical * 0.35f) : 75f;
                                float oppDribbleHold = prevOwner.Profile != null ? (prevOwner.Profile.agility * 0.55f + prevOwner.Profile.physical * 0.45f) : 75f;
                                float evasiveBonus = prevOwner.IsPerformingEvasiveDribble ? 0.24f : 0f;
                                float shieldBonus = prevOwner.IsShieldingBall ? 0.28f : 0f;
                                float slideWinBonus = _activeTackleIsSlide ? 0.08f : 0f;
                                float winProb = Mathf.Clamp(0.72f + slideWinBonus + (myDefPower - oppDribbleHold) * 0.0085f - evasiveBonus - shieldBonus, 0.26f, 0.96f);

                                _activeTackleResolvedBall = true;
                                if (UnityEngine.Random.value <= winProb)
                                {
                                    ball.ReleaseFromOwner(prevOwner, 0.50f);
                                    ball.SetOwner(this);
                                    if (!isAI)
                                        OnShotFeedback?.Invoke(_activeTackleIsSlide ? "💥 과감한 슬라이딩 태클 성공! 볼 탈취!" : "⚡ 깔끔한 스탠딩 태클 성공! 볼 탈취!", false);
                                }
                            }
                        }
                    }
                    else if (prevOwner == null)
                    {
                        _activeTackleResolvedBall = true;
                        ball.SetOwner(this);
                    }
                }
            }

            // 2. 실제 3D 다리 vs 상대 다리 물리 접촉 검사 (다리가 실제로 닿지 않으면 절대 넘어지지 않음!)
            if (_activeTackleResolvedContact) return;

            SoccerPlayerController hitOpp = null;
            float bestLegDist = float.MaxValue;
            Vector3 hitContactPos = Vector3.zero;
            float legTouchThreshold = _activeTackleIsSlide ? 0.42f : 0.30f;

            // 우선 지정 타깃 + 근접 상대 전원 중 실제로 내 다리가 닿은 상대를 정확히 탐색
            int oppCount = opponents != null ? opponents.Count : 0;
            for (int i = -1; i < oppCount; i++)
            {
                SoccerPlayerController cand = i == -1 ? _activeTackleTarget : opponents[i];
                if (cand == null || cand == this || cand.IsSentOff || cand.visualRig == null) continue;
                if (i >= 0 && cand == _activeTackleTarget) continue;

                float centerDist = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(cand.transform.position.x, cand.transform.position.z));
                if (centerDist > (_activeTackleIsSlide ? 1.78f : 1.22f)) continue;

                // 상대가 Space 점프로 공중에 떠 있으면 낮은 태클을 멋지게 뛰어넘어 회피!
                if (cand.JumpHeightOffset >= 0.30f)
                {
                    if (!_activeTackleJumpEvadeNotified && !cand.isAI && centerDist <= 1.20f)
                    {
                        _activeTackleJumpEvadeNotified = true;
                        cand.OnShotFeedback?.Invoke("🦘 점프로 상대의 태클을 가볍게 뛰어넘었습니다!!", false);
                    }
                    continue;
                }

                // 상대가 내 태클 진행 방향 전방 쪽에 실제로 걸려 있는지 확인
                Vector3 toCand = cand.transform.position - transform.position;
                toCand.y = 0f;
                if (toCand.sqrMagnitude > 0.04f && Vector3.Dot(_activeTackleDir, toCand.normalized) < 0.20f)
                    continue;

                float legDist = visualRig.ComputeMinimumLegDistanceTo(cand.visualRig, out Vector3 contactPt);
                if (legDist <= legTouchThreshold && legDist < bestLegDist)
                {
                    bestLegDist = legDist;
                    hitOpp = cand;
                    hitContactPos = contactPt;
                }
            }

            if (hitOpp == null)
                return;

            // 실제로 다리가 닿았음!
            _activeTackleResolvedContact = true;

            Vector3 oppToTackler = transform.position - hitOpp.transform.position;
            oppToTackler.y = 0f;
            float approachDot = oppToTackler.sqrMagnitude > 0.001f
                ? Vector3.Dot(hitOpp.transform.forward, oppToTackler.normalized)
                : 1f;
            bool isBackTackle = approachDot < -0.34f;

            float distToBallAtContact = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));
            float oppDistBall = Vector2.Distance(
                new Vector2(hitOpp.transform.position.x, hitOpp.transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));

            // FIFA 제12조 과도한 힘(Excessive Force / Serious Foul Play):
            // [A] 슬라이딩 태클은 고속 백태클·원거리 무리한 슬라이딩·공 없이 고속 다리 직격 시 다이렉트 레드 대상!
            // [Space/D] 스탠딩 태클은 과도한 힘(즉시 레드)이 발생하지 않는 가벼운 견제 태클로 명확히 구분!
            bool excessiveForce = _activeTackleIsSlide && (
                   (isBackTackle && _planarVelocity.magnitude >= 4.6f)
                || (!_activeTackleResolvedBall && distToBallAtContact > 1.75f)
                || (!_activeTackleResolvedBall && _planarVelocity.magnitude >= 7.8f));
            bool playedBallAttempt = !isBackTackle && (_activeTackleResolvedBall || distToBallAtContact <= (_activeTackleIsSlide ? 1.55f : 1.95f));

            // FIFA 제12조: 공을 먼저 정당하게 터치했다면 반칙이 아님!
            // (유일한 예외: 공을 스쳤더라도 과도한 힘의 고속 슬라이딩 백태클로 상대 안전을 위협한 Serious Foul Play)
            if (_activeTackleResolvedBall && !excessiveForce)
            {
                hitOpp.ApplyBriefStumble(_activeTackleDir * (_activeTackleIsSlide ? 3.2f : 1.9f), _activeTackleIsSlide ? 0.42f : 0.28f);
                return;
            }

            // FIFA 제5조 3항 어드밴티지(Advantage): 이미 골문을 향해 날아가는 슛이거나 공격팀 다른 동료가 공을 소유해 공격을 이어가면 휘슬 보류!
            bool advantageApplies = false;
            if (ball.CurrentOwner != null && ball.CurrentOwner != hitOpp && ball.CurrentOwner.attackingGoalSign == hitOpp.attackingGoalSign)
            {
                advantageApplies = true;
            }
            else if (ball.CurrentOwner == null)
            {
                Vector3 bp = ball.transform.position;
                Vector3 bv = ball.Rb != null ? ball.Rb.linearVelocity : Vector3.zero;
                bool nearOrInsideGoal = Mathf.Abs(bp.z) <= (ShotCalculator.GoalHalfWidth + 0.25f)
                                     && bp.y <= (ShotCalculator.GoalHeight + 0.25f)
                                     && Mathf.Abs(bp.x) >= (ShotCalculator.PitchHalfLength - 1.5f);
                bool shotFlyingToGoal = (ball.IsSuperShotActive || bv.sqrMagnitude > 36f)
                                     && (bv.x * hitOpp.attackingGoalSign > 4.0f);
                if (nearOrInsideGoal || shotFlyingToGoal)
                    advantageApplies = true;
            }

            // FIFA 제12조 반칙 확률 차등:
            // [A] 슬라이딩 태클은 공 없이 걸리면 거의 확정 반칙(92~100%), [Space/D] 스탠딩 태클은 정면 경합 시 가벼운 비틀거림 허용(42~66%)
            float foulChance = excessiveForce
                ? 1.0f
                : (_activeTackleIsSlide ? (isBackTackle ? 0.98f : 0.92f) : (isBackTackle ? 0.66f : 0.42f));

            if (!advantageApplies && UnityEngine.Random.value < foulChance)
            {
                if (ball.CurrentOwner == hitOpp)
                {
                    ball.ReleaseFromOwner(hitOpp, 0.5f);
                    ball.Rb.linearVelocity = _activeTackleDir * (_activeTackleIsSlide ? 3.6f : 2.0f) + Vector3.up * (_activeTackleIsSlide ? 1.15f : 0.55f);
                }
                else if (oppDistBall <= 1.8f && !ball.IsSuperShotActive)
                {
                    ball.Rb.linearVelocity = _activeTackleDir * (_activeTackleIsSlide ? 3.4f : 1.9f) + Vector3.up * (_activeTackleIsSlide ? 1.05f : 0.50f);
                }

                // 정확히 다리가 닿은 바로 이 프레임에 상대 선수가 넘어짐! (슬라이딩은 훨씬 강한 충격과 흔들림!)
                hitOpp.PlayFoulFall(_activeTackleDir * (_activeTackleIsSlide ? 5.2f : 2.5f));
                _activeTackleTimer = 0f;
                if (DynamicSoccerCamera.Instance != null)
                {
                    if (_activeTackleIsSlide)
                        DynamicSoccerCamera.Instance.TriggerImpactShake(0.64f, 0.36f);
                    else
                        DynamicSoccerCamera.Instance.TriggerImpactShake(0.26f, 0.18f);
                }

                float approachSpeed01 = Mathf.Clamp01(_planarVelocity.magnitude / 10.5f);
                float severity;
                if (_activeTackleIsSlide)
                {
                    // [A] 슬라이딩 태클 반칙 강도: 0.62 ~ 1.00 (기본 옐로, 뒤태클·과도한 힘은 다이렉트 레드!)
                    severity = 0.54f
                        + (isBackTackle ? 0.26f : 0.0f)
                        + (excessiveForce ? 0.22f : 0.0f)
                        + (!_activeTackleResolvedBall ? 0.10f : 0.0f)
                        + approachSpeed01 * 0.12f
                        + UnityEngine.Random.Range(-0.03f, 0.05f);
                }
                else
                {
                    // [Space/D] 스탠딩 태클 반칙 강도: 정면 0.22~0.38 (구두 주의), 후방 0.44~0.58 (옐로 가능)
                    severity = 0.16f
                        + (isBackTackle ? 0.28f : 0.0f)
                        + (!_activeTackleResolvedBall ? 0.08f : 0.0f)
                        + approachSpeed01 * 0.06f
                        + UnityEngine.Random.Range(-0.03f, 0.04f);
                }
                severity = Mathf.Clamp01(severity);
                bool borderlineTackle = (!_activeTackleIsSlide && !isBackTackle)
                    || (!isBackTackle && !excessiveForce && playedBallAttempt)
                    || (severity < 0.54f && !isBackTackle);

                OnFoulCommitted?.Invoke(new FoulEventArgs
                {
                    offender = this,
                    victim = hitOpp,
                    foulSpot = hitContactPos.sqrMagnitude > 0.01f ? new Vector3(hitContactPos.x, 0f, hitContactPos.z) : hitOpp.transform.position,
                    isSlideTackle = _activeTackleIsSlide,
                    isFromBehind = isBackTackle,
                    tackleSeverity = severity,
                    isHandball = false,
                    isBorderlineCall = borderlineTackle,
                    playedBallAttempt = playedBallAttempt,
                    isExcessiveForce = excessiveForce,
                    isDeliberateHandball = false,
                    isShotOnGoalBlocked = false
                });
            }
            else
            {
                // 경미한 발 접촉(휘슬 미선언 / 어드밴티지 적용) -> 넘어지지 않고 살짝 비틀거림만
                hitOpp.ApplyBriefStumble(_activeTackleDir * 2.6f, 0.35f);
            }
        }

        private void CheckWallDeflection()
        {
            if (ball == null || ball.CurrentOwner != null) return;
            if (ball.Rb.linearVelocity.sqrMagnitude < 36f) return;

            float planarDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));

            float maxBlockHeight = (IsJumpingInWall ? 2.48f : 1.72f) * (Profile != null ? Profile.HeightScale : 1f);
            if (planarDist <= 0.62f && ball.transform.position.y <= maxBlockHeight)
            {
                _wallBlockWindowTimer = 0f;
                Vector3 rebound = new Vector3(
                    attackingGoalSign * UnityEngine.Random.Range(5.5f, 9.5f),
                    UnityEngine.Random.Range(6.8f, 9.5f),
                    UnityEngine.Random.Range(-4.5f, 4.5f)
                );
                ball.NotifyExternalTeamTouch(attackingGoalSign);
                ball.Rb.linearVelocity = rebound;
                ball.Rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 20f;

                if (DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.35f, 0.22f);

                if (!isAI)
                    OnShotFeedback?.Invoke("🧱 수비벽 점프 블로킹 성공!! 세컨볼 찬스!", false);
                else if (opponent != null)
                    opponent.OnShotFeedback?.Invoke("🧱 프리킥이 수비벽에 맞고 튀어 올랐습니다! 공중에서 [D] 오버헤드킥 찬스!!", false);
            }
        }

        private void SyncOwnedBallPosition(float dt, bool snapImmediate)
        {
            if (ball == null || ball.CurrentOwner != this || ball.Rb == null)
            {
                _dribbleBallInitialized = false;
                _dribbleTouchCooldown = 0f;
                _dribbleWasSprinting = false;
                return;
            }

            float agilityNorm = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.agility) : 0.6f;
            float topRefSpeed = Profile != null ? Profile.EffectiveTopSpeed : 6.6f;
            float speed = _planarVelocity.magnitude;
            float speedT = Mathf.Clamp01(Mathf.InverseLerp(0.45f, topRefSpeed, speed));
            bool sprintDribble = !IsShieldingBall && IsSprintingNow && speed > 2.4f;
            bool preferRightFoot = Profile == null || Profile.preferredFoot == PreferredFoot.Right;

            // 1) 선수가 공을 보내고자 하는 목표 드리블 방향
            Vector3 desiredForward = transform.forward;
            desiredForward.y = 0f;
            if (desiredForward.sqrMagnitude < 0.001f)
                desiredForward = Vector3.right * attackingGoalSign;
            desiredForward.Normalize();

            bool isBroadcastView = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
            if ((isAI || isBroadcastView) && _planarVelocity.sqrMagnitude > 0.25f)
            {
                Vector3 velDir = new Vector3(_planarVelocity.x, 0f, _planarVelocity.z).normalized;
                desiredForward = Vector3.Slerp(desiredForward, velDir, 0.80f).normalized;
            }

            if (snapImmediate || dt <= 0f || _smoothedDribbleDir.sqrMagnitude < 0.01f)
            {
                _smoothedDribbleDir = desiredForward;
            }
            else
            {
                _smoothedDribbleDir = Vector3.Slerp(_smoothedDribbleDir, desiredForward, 1f - Mathf.Exp(-18f * dt)).normalized;
            }

            Vector3 playerPos = new Vector3(transform.position.x, 0f, transform.position.z);

            // 2) 킥오프·세트피스·즉시 탈취 등 명시적 스냅 초기화
            if (snapImmediate)
            {
                Vector3 snapPos = playerPos + _smoothedDribbleDir * 0.54f;
                snapPos.y = SoccerBall.BallRadius;
                ball.Rb.isKinematic = false;
                ball.Rb.interpolation = RigidbodyInterpolation.Interpolate;
                ball.Rb.position = snapPos;
                ball.transform.position = snapPos;
                ball.Rb.linearVelocity = Vector3.zero;
                ball.Rb.angularVelocity = Vector3.zero;
                _dribbleBallInitialized = true;
                _dribbleTouchCooldown = 0f;
                _dribbleNextRightFoot = preferRightFoot;
                _dribbleWasSprinting = false;
                return;
            }

            if (dt <= 0f)
                return;

            if (!_dribbleBallInitialized)
            {
                _dribbleBallInitialized = true;
                _dribbleTouchCooldown = 0.08f;
                _dribbleNextRightFoot = preferRightFoot;
                _dribbleWasSprinting = sprintDribble;
            }

            // 3) 진짜 Rigidbody 물리 기반 터치 & 치달(Knock-on) 드리블!
            //    공이 발에 자석처럼 고정되지 않고, 이동 속도에 비례한 주기(0.35~0.50초)마다
            //    전방 Impulse(ForceMode.Impulse)로 톡톡 쳐내며 잔디 위를 실제 구름 회전(Angular Velocity)으로 전진!
            if (_dribbleTouchCooldown > 0f)
                _dribbleTouchCooldown = Mathf.Max(0f, _dribbleTouchCooldown - dt);

            Vector3 curBallPos = ball.Rb.position;
            Vector3 ballPosXZ = new Vector3(curBallPos.x, 0f, curBallPos.z);
            Vector3 curBallVel = ball.Rb.linearVelocity;
            Vector3 curBallPlanarVel = new Vector3(curBallVel.x, 0f, curBallVel.z);
            float ballSpeed = curBallPlanarVel.magnitude;

            Vector3 toBall = ballPosXZ - playerPos;
            toBall.y = 0f;
            float distToBall = toBall.magnitude;
            Vector3 toBallDir = distToBall > 0.001f ? (toBall / distToBall) : _smoothedDribbleDir;
            float forwardDot = Vector3.Dot(toBallDir, _smoothedDribbleDir);
            float forwardLeadDist = Vector3.Dot(toBall, _smoothedDribbleDir);

            bool justStartedSprint = sprintDribble && !_dribbleWasSprinting;
            _dribbleWasSprinting = sprintDribble;

            // 급턴(90도 이상) 진행 중 아직 볼 키핑 스텝이 완료되지 않았다면 우선적으로 공의 기존 속도를 감쇠하고 새 방향으로 보정!
            if (_sharpTurnTimer > 0f && !_sharpTurnBallKept && !IsShieldingBall)
            {
                Vector3 keepTargetDir = _sharpTurnNewDir.sqrMagnitude > 0.01f ? _sharpTurnNewDir : _smoothedDribbleDir;
                if (TryExecuteSharpTurnBallKeepingStep(keepTargetDir, curBallPlanarVel.sqrMagnitude > 0.04f ? curBallPlanarVel.normalized : transform.forward))
                    return;
            }

            bool sharpCutNeeded = speed > 1.25f && (
                (ballSpeed > 0.85f && Vector3.Angle(curBallPlanarVel, _smoothedDribbleDir) > 32f) ||
                (distToBall > 0.36f && forwardDot < 0.25f));

            float normalReach = IsShieldingBall ? 0.72f : dribbleFootTouchReach;
            float cutReach = IsShieldingBall ? 0.90f : Mathf.Max(dribbleFootTouchReach + 0.28f, 1.30f);

            if (speed > 0.35f)
            {
                // 주기(0.35~0.50s)가 도래하고 발이 공에 실제로 닿는 거리일 때 전방 Impulse 터치!
                // 스프린트 진입 직후 공이 발 근처에 있으면 즉시 길게 치고 나가는 '치달(Knock-on)' 허용!
                bool canRhythmicTouch = _dribbleTouchCooldown <= 0f && distToBall <= normalReach;
                bool canSprintKnockOnStart = justStartedSprint && distToBall <= (normalReach + 0.32f);
                bool canCutTouch = _dribbleTouchCooldown <= 0.10f && sharpCutNeeded && distToBall <= cutReach;

                if (canRhythmicTouch || canSprintKnockOnStart || canCutTouch)
                {
                    bool rightFootTouch;
                    if (canCutTouch)
                    {
                        Vector3 cross = Vector3.Cross(toBallDir, _smoothedDribbleDir);
                        rightFootTouch = cross.y < 0f;
                    }
                    else if (sprintDribble && UnityEngine.Random.value < 0.72f)
                    {
                        rightFootTouch = preferRightFoot;
                    }
                    else
                    {
                        rightFootTouch = _dribbleNextRightFoot;
                        _dribbleNextRightFoot = !_dribbleNextRightFoot;
                    }

                    // 발로 찰 때 미세한 좌우 아웃프런트/인사이드 각도 편차(±4~7°)로 자연스러운 드리블 리듬 부여
                    float footSideSign = rightFootTouch ? 1f : -1f;
                    float microAngleDeg = canCutTouch
                        ? 0f
                        : footSideSign * (IsShieldingBall ? 3.5f : (sprintDribble ? 4.5f : 6.5f));
                    Vector3 touchDir = (Quaternion.Euler(0f, microAngleDeg, 0f) * _smoothedDribbleDir).normalized;

                    // 목표 전방 치고 나가기 거리: 일반 드리블(0.8~1.2m) vs 스프린트 치달(2.0~3.0m)
                    float minNormal = Mathf.Min(normalDribbleMinDistance, normalDribbleMaxDistance);
                    float maxNormal = Mathf.Max(normalDribbleMinDistance, normalDribbleMaxDistance);
                    float minSprint = Mathf.Min(sprintKnockOnMinDistance, sprintKnockOnMaxDistance);
                    float maxSprint = Mathf.Max(sprintKnockOnMinDistance, sprintKnockOnMaxDistance);

                    float targetLeadDist;
                    float impulseMult;
                    float hopScale;
                    float rigIntensity;
                    float nextInterval;

                    if (IsShieldingBall)
                    {
                        targetLeadDist = 0.60f;
                        impulseMult = 0.85f * normalDribbleImpulseMultiplier;
                        hopScale = 0.25f;
                        rigIntensity = 0.55f;
                        nextInterval = 0.26f;
                    }
                    else if (sprintDribble)
                    {
                        // 스프린트 치달(Knock-on): 2.0m ~ 3.0m 앞 공간으로 시원하게 길게 차고 추격!
                        targetLeadDist = Mathf.Lerp(minSprint, maxSprint, Mathf.Clamp01(0.35f + speedT * 0.65f));
                        impulseMult = sprintKnockOnImpulseMultiplier;
                        hopScale = 1.35f;
                        rigIntensity = 1.0f;
                        nextInterval = Mathf.Lerp(sprintKnockOnInterval + 0.05f, sprintKnockOnInterval - 0.05f, agilityNorm);
                    }
                    else
                    {
                        // 일반 드리블: 0.8m ~ 1.2m 앞 공간으로 짧게 톡톡!
                        targetLeadDist = Mathf.Lerp(minNormal, maxNormal, speedT);
                        impulseMult = normalDribbleImpulseMultiplier;
                        hopScale = canCutTouch ? 0.95f : 0.70f;
                        rigIntensity = Mathf.Lerp(0.62f, 0.90f, speedT);
                        // 선수의 이동 속도에 비례해 0.50초(저속) ~ 0.35초(고속) 터치 주기 자동 조절
                        nextInterval = Mathf.Lerp(dribbleTouchIntervalSlow, dribbleTouchIntervalFast, speedT);
                        if (canCutTouch)
                            nextInterval *= 0.82f;
                    }

                    // 잔디 마찰(drag)을 고려해 공이 실제로 targetLeadDist(0.8~1.2m / 2.0~3.0m)만큼
                    // 선수 앞으로 굴러 나갔다가 다시 발에 따라잡히도록 물리 기반 목표 속도 역산!
                    float grassDrag = Mathf.Max(0.4f, ball.GetActiveDribbleGrassDrag());
                    float startLead = Mathf.Clamp(forwardLeadDist, 0.35f, targetLeadDist * 0.62f);
                    float extraLead = Mathf.Max(sprintDribble ? 1.15f : 0.32f, targetLeadDist - startLead);
                    float quadB = 1.10f * grassDrag * extraLead;
                    float quadC = 2.0f * grassDrag * extraLead * Mathf.Max(speed, 1.35f);
                    float deltaV = 0.5f * (quadB + Mathf.Sqrt(quadB * quadB + 4f * quadC));
                    float targetBallSpeed = (speed + deltaV) * impulseMult;
                    targetBallSpeed = Mathf.Clamp(targetBallSpeed, 2.8f, sprintDribble ? 18.5f : 11.5f);

                    // 공이 선수 몸 뒤쪽에 끼어 있었다면 발 앞 안전 위치로 부드럽게 꺼내며 터치
                    if (forwardDot < 0.10f && distToBall < 0.58f)
                    {
                        Vector3 clearPos = playerPos + touchDir * (dribbleMinBodyClearance + 0.10f);
                        clearPos.y = Mathf.Max(curBallPos.y, SoccerBall.BallRadius);
                        ball.Rb.position = Vector3.Lerp(curBallPos, clearPos, 0.55f);
                    }

                    Vector3 desiredPlanarVel = touchDir * targetBallSpeed;
                    Vector3 planarImpulse = (desiredPlanarVel - curBallPlanarVel) * ball.Rb.mass;
                    float hopImpulse = dribbleTouchHopImpulse * hopScale * ball.Rb.mass;

                    ball.ApplyDribbleKnockImpulse(planarImpulse, hopImpulse, dribbleRollSpinMultiplier);
                    _dribbleTouchCooldown = Mathf.Max(0.18f, nextInterval);

                    if (visualRig != null)
                        visualRig.TriggerDribbleTouch(rightFootTouch, rigIntensity);

                    // 공에 드리블 터치 Impulse가 가해지는 정확한 타이밍에 잔디 파편 파티클 + 발 터치 SFX + 이벤트 훅 발동!
                    NotifyDribbleTouchFeedback(
                        ballPosXZ,
                        touchDir,
                        planarImpulse.magnitude,
                        rigIntensity,
                        isSprintKnockOn: sprintDribble,
                        isSharpTurnKeepStep: canCutTouch,
                        usedRightFoot: rightFootTouch);
                }
            }
            else if (IsShieldingBall)
            {
                // [C] 등지기 정지/셔플 상태: 공이 내 몸 앞 안전 지점(0.56m)에 머물도록 부드러운 물리 힘으로 유지
                Vector3 shieldSpot = playerPos + transform.forward * 0.56f;
                Vector3 pull = shieldSpot - ballPosXZ;
                pull.y = 0f;
                float pullDist = pull.magnitude;
                if (pullDist > 0.08f)
                {
                    Vector3 desiredVel = (pull / pullDist) * Mathf.Min(pullDist * 5.2f, 3.4f);
                    Vector3 steerImpulse = (desiredVel - curBallPlanarVel) * ball.Rb.mass * Mathf.Clamp01(dt * 12f);
                    ball.Rb.AddForce(steerImpulse, ForceMode.Impulse);
                }
                else if (ballSpeed > 0.08f)
                {
                    ball.Rb.AddForce(-curBallPlanarVel * ball.Rb.mass * Mathf.Clamp01(dt * 10f), ForceMode.Impulse);
                }
            }
            else
            {
                // 정지 상태: 발 근처에 공이 있으면 발바닥으로 자연스럽게 멈추고, 멀리 굴러갔다면 천천히 감속 정지
                if (distToBall <= 1.25f && ballSpeed > 0.12f)
                {
                    Vector3 brakeImpulse = -curBallPlanarVel * ball.Rb.mass * Mathf.Clamp01(dt * 9.0f);
                    ball.Rb.AddForce(brakeImpulse, ForceMode.Impulse);
                }
            }

            // 4) 몸통/정강이 관통 방지(최소 이격 거리) & 과도한 이탈(급유턴 등) 물리적 안전망
            Vector3 postBallPos = ball.Rb.position;
            Vector3 postToBall = new Vector3(postBallPos.x - playerPos.x, 0f, postBallPos.z - playerPos.z);
            float postDist = postToBall.magnitude;

            if (postDist < dribbleMinBodyClearance)
            {
                Vector3 pushOutDir = postDist > 0.01f ? (postToBall / postDist) : _smoothedDribbleDir;
                if (postDist < dribbleMinBodyClearance * 0.72f)
                {
                    Vector3 safePos = playerPos + pushOutDir * dribbleMinBodyClearance;
                    safePos.y = Mathf.Max(postBallPos.y, SoccerBall.BallRadius);
                    ball.Rb.position = safePos;
                }
                Vector3 nowVel = new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z);
                float minOutSpd = Mathf.Max(speed * 1.15f, 2.2f);
                if (Vector3.Dot(nowVel, pushOutDir) < minOutSpd)
                {
                    Vector3 nudgeImpulse = (pushOutDir * minOutSpd - nowVel) * ball.Rb.mass;
                    ball.ApplyDribbleKnockImpulse(nudgeImpulse, 0f, dribbleRollSpinMultiplier);
                }
                postDist = dribbleMinBodyClearance;
            }

            // 스프린트 치달(2.0~3.0m) 중에는 공을 뒤로 끌어당기지 않고 자유롭게 굴러가게 두며,
            // 허용 한계(최대 치달 거리 + 여유 마진)를 크게 넘어 선수가 반대 방향으로 완전히 도망간 경우에만 소유권 해제!
            float maxAllowedRange = IsShieldingBall
                ? 1.15f
                : ((sprintDribble ? sprintKnockOnMaxDistance : normalDribbleMaxDistance) + dribbleLooseRecoveryMargin);

            if (postDist > maxAllowedRange + 0.65f && Vector3.Dot(postToBall / postDist, _smoothedDribbleDir) < 0.25f)
            {
                // 공을 등지고 반대편으로 크게 멀어진 경우 깔끔하게 루즈볼 전환
                ball.ReleaseFromOwner(this, 0.14f);
            }
            else if (postDist > maxAllowedRange)
            {
                // 극단적으로 멀어졌을 때만 텔레포트 없이 완만한 물리 제동(잔디 저항 강화)
                Vector3 curV = new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z);
                float excess = postDist - maxAllowedRange;
                ball.Rb.AddForce(-curV * (ball.Rb.mass * Mathf.Clamp01(excess * 4.5f * dt)), ForceMode.Impulse);
            }
        }

        private float _handballCheckCooldown;

        /// <summary>
        /// FIFA 경기규칙 제12조(핸들링) 판정:
        /// - 티셔츠 소매 경계선(겨드랑이 하단, 신장 1.38배 이상 어깨 부위)은 합법(노 핸들)!
        /// - 공중볼/강한 패스·슛이 선수의 부자연스럽게 벌어진 팔·전완·손(높이 0.74~1.36, 측면 0.27~0.74m)에 닿으면 핸들 반칙!
        /// - 소매 경계 부근이나 근접 접촉은 애매한 판정(isBorderlineCall=true)으로 기록되어 항의·VAR 번복 드라마로 이어진다.
        /// </summary>
        private bool TryDetectFifaHandballFoul(float ballSpeed)
        {
            if (_handballCheckCooldown > 0f || ball == null || ball.CurrentOwner != null
                || ball.IsHeldByGoalkeeper || ball.IsLockedForCinematic || IsSentOff || _stunTimer > 0f)
                return false;

            // 본인 방금 터치한 공의 즉각 근접 리바운드(자책성 근접 반사) 및 골라인 바로 안쪽 제외
            if (ball.LastTouchPlayer == this)
                return false;
            if (Mathf.Abs(ball.transform.position.x) >= ShotCalculator.PitchHalfLength - 1.0f)
                return false;
            if (ballSpeed < 5.2f || ball.HeightAboveGround < 0.65f)
                return false;

            float hScale = Profile != null ? Profile.HeightScale : 1.0f;
            Vector3 localBall = transform.InverseTransformPoint(ball.transform.position);
            float absX = Mathf.Abs(localBall.x);
            float absZ = Mathf.Abs(localBall.z);

            // FIFA 소매 경계선 규정 (Law 12.1): 겨드랑이 하단(티셔츠 소매선 아래) 팔·손 영역(0.74 ~ 1.32 * hScale) + 몸통 밖 측면 돌출(0.28 ~ 0.74m)
            bool inArmHeightZone = localBall.y >= (0.74f * hScale) && localBall.y <= (1.32f * hScale);
            bool inExtendedArmSide = absX >= 0.28f && absX <= 0.74f && absZ <= 0.48f;
            if (!inArmHeightZone || !inExtendedArmSide)
                return false;

            _handballCheckCooldown = 1.6f;

            // 부자연스럽게 크게 팔을 벌렸거나(점프·수비벽 포함) 명확한 팔뚝 접촉 vs 소매 경계 애매한 스침 판별
            bool clearlyUnnaturalArm = absX >= 0.44f || IsJumping || IsJumpingInWall;
            bool sleeveBorderline = localBall.y >= (1.20f * hScale) || absX < 0.40f;

            // 과도하게 자주 터지지 않고 실제 축구처럼 간간이 리얼하게 발생하도록 확률 조율
            float handballProb = clearlyUnnaturalArm ? 0.34f : 0.14f;
            if (UnityEngine.Random.value > handballProb)
                return false;

            // FIFA 제12조 DOGSO 핸들링 판별: 자기 골문 안으로 향하던 유효 슈팅을 팔·손으로 차단했는지 궤적 검사!
            bool blockingShotOnGoal = false;
            if (ball.Rb != null)
            {
                Vector3 bv = ball.Rb.linearVelocity;
                float ownGoalX = -attackingGoalSign * ShotCalculator.PitchHalfLength;
                float towardOwnGoalSpeed = bv.x * (-attackingGoalSign);
                if (towardOwnGoalSpeed >= 9.5f)
                {
                    float distToOwnGoalX = Mathf.Abs(ownGoalX - ball.transform.position.x);
                    if (distToOwnGoalX <= 24.0f)
                    {
                        float tGoal = distToOwnGoalX / towardOwnGoalSpeed;
                        float predZ = ball.transform.position.z + bv.z * tGoal;
                        float predY = ball.transform.position.y + bv.y * tGoal - 0.5f * 9.81f * tGoal * tGoal;
                        if (Mathf.Abs(predZ) <= ShotCalculator.GoalHalfWidth + 0.55f && predY >= -0.3f && predY <= ShotCalculator.GoalHeight + 0.45f)
                            blockingShotOnGoal = true;
                    }
                }
            }

            // 팔에 맞고 튕겨 나가는 물리 굴절 연출
            Vector3 bounceSide = (transform.right * Mathf.Sign(localBall.x) * 3.2f) + Vector3.up * 1.4f;
            if (ball.Rb != null && !ball.Rb.isKinematic)
                ball.Rb.linearVelocity = ball.Rb.linearVelocity * 0.28f + bounceSide;

            ApplyBriefStumble(-transform.forward * 1.2f, 0.40f);
            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.26f, 0.20f);

            // 공격 측(상대 팀) 가장 가까운 선수를 피해자 참조로 전달
            SoccerPlayerController oppRef = null;
            if (opponents != null && opponents.Count > 0)
            {
                float bestD = float.MaxValue;
                for (int i = 0; i < opponents.Count; i++)
                {
                    if (opponents[i] == null || opponents[i].IsSentOff) continue;
                    float d = (opponents[i].transform.position - transform.position).sqrMagnitude;
                    if (d < bestD) { bestD = d; oppRef = opponents[i]; }
                }
            }

            bool blockingFastShot = ballSpeed >= 15.0f || ball.IsSuperShotActive || blockingShotOnGoal;
            float severity = blockingShotOnGoal ? 0.88f : ((clearlyUnnaturalArm && blockingFastShot) ? 0.66f : (sleeveBorderline ? 0.36f : 0.48f));

            OnFoulCommitted?.Invoke(new FoulEventArgs
            {
                offender = this,
                victim = oppRef,
                foulSpot = transform.position,
                isSlideTackle = false,
                isFromBehind = false,
                tackleSeverity = severity,
                isHandball = true,
                isBorderlineCall = !blockingShotOnGoal && (sleeveBorderline || !clearlyUnnaturalArm),
                playedBallAttempt = false,
                isExcessiveForce = false,
                isDeliberateHandball = clearlyUnnaturalArm && !sleeveBorderline,
                isShotOnGoalBlocked = blockingShotOnGoal
            });
            return true;
        }

        private void UpdateBallPossessionAndDribble(float dt)
        {
            if (_handballCheckCooldown > 0f) _handballCheckCooldown -= dt;
            if (ball == null || _isInAcrobaticRoutine || _isInCloneShotRoutine || _isInFireTornadoRoutine || _isPerformingHissatsuRoutine) return;

            if (ball.CurrentOwner == this)
            {
                SyncOwnedBallPosition(dt, snapImmediate: false);
                return;
            }

            // 치달(Knock-on)로 공이 상대 발에서 멀리(1.5m 이상) 떨어져 굴러가는 순간,
            // 수비수가 먼저 공에 도달(0.82m 이내)하면 깔끔하게 물리 가로채기 가능!
            if (ball.CurrentOwner != null && ball.CurrentOwner.attackingGoalSign != attackingGoalSign
                && _stunTimer <= 0f && !IsSentOff && ball.HeightAboveGround <= 0.55f
                && !ball.CurrentOwner.IsHissatsuDribbleActive && !ball.CurrentOwner.IsPerformingAcrobatic
                && ball.CanBeClaimedBy(this))
            {
                SoccerPlayerController carrier = ball.CurrentOwner;
                float myDistBall = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(ball.transform.position.x, ball.transform.position.z));
                float carrierDistBall = Vector2.Distance(
                    new Vector2(carrier.transform.position.x, carrier.transform.position.z),
                    new Vector2(ball.transform.position.x, ball.transform.position.z));

                if (myDistBall <= 0.82f && carrierDistBall >= 1.50f && myDistBall + 0.45f < carrierDistBall)
                {
                    ball.ReleaseFromOwner(carrier, 0.36f);
                    ball.SetOwner(this);
                    _dribbleBallInitialized = true;
                    _dribbleTouchCooldown = 0.16f;
                    Vector3 interceptDir = _planarVelocity.sqrMagnitude > 0.25f
                        ? new Vector3(_planarVelocity.x, 0f, _planarVelocity.z).normalized
                        : transform.forward;
                    bool interceptRightFoot = Profile == null || Profile.preferredFoot == PreferredFoot.Right;
                    float interceptImpulseMag = 0f;
                    if (ball.Rb != null)
                    {
                        Vector3 curV = new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z);
                        Vector3 desiredV = interceptDir * Mathf.Clamp(_planarVelocity.magnitude * 1.15f + 1.4f, 2.2f, 7.5f);
                        Vector3 imp = (desiredV - curV) * ball.Rb.mass;
                        interceptImpulseMag = imp.magnitude;
                        ball.ApplyDribbleKnockImpulse(imp, 0f, dribbleRollSpinMultiplier);
                    }
                    if (visualRig != null)
                        visualRig.TriggerDribbleTouch(interceptRightFoot, 0.78f);
                    NotifyDribbleTouchFeedback(
                        ball.transform.position,
                        interceptDir,
                        interceptImpulseMag,
                        0.78f,
                        isSprintKnockOn: false,
                        isSharpTurnKeepStep: false,
                        usedRightFoot: interceptRightFoot);
                    if (!isAI)
                        OnShotFeedback?.Invoke("⚡ 상대 치달 볼을 먼저 도달해 깔끔하게 가로챘습니다!", false);
                    return;
                }
            }

            // FIFA 규정 제12조 핸들링(팔·손 접촉) 실시간 체크!
            if (ball.CurrentOwner == null && ball.Rb != null && TryDetectFifaHandballFoul(ball.Rb.linearVelocity.magnitude))
                return;

            // 패스 공중/지면 자석 호밍 완전 제거: 공이 발을 떠난 뒤에는 100% 순수 물리 궤적으로만 이동!
            // 루즈볼 / 낙하볼 / 공중볼 신체 접촉 트래핑 체크 (공이 뜬 상태로 몸에 닿으면 트래핑 모션과 함께 소유권 획득!)
            if (ball.CurrentOwner == null && ball.CanBeClaimedBy(this))
            {
                float speed = ball.Rb.linearVelocity.magnitude;
                float maxTrapSpeed = ball.IsSuperShotActive
                    ? (IsJockeying ? 22.5f : 16.5f)
                    : (_incomingPassAssistTimer > 0f ? 29.5f : (IsJockeying ? 31.0f : 26.5f));
                if (speed < maxTrapSpeed)
                {
                    float dist = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(ball.transform.position.x, ball.transform.position.z));
                    float claimRadius = _incomingPassAssistTimer > 0f
                        ? 1.32f
                        : (isAI ? 0.98f : (IsJockeying ? 1.46f : 1.18f));

                    float h = ball.HeightAboveGround;
                    float bodyTopHeight = (Profile != null ? Profile.HeightScale : 1.0f) * 1.92f;
                    float bodyTouchRadius = isAI ? 0.88f : 1.02f;

                    bool canTrapGround = h <= 0.52f && dist <= claimRadius;
                    bool canTrapDropping = h <= 1.52f && ball.Rb.linearVelocity.y <= 2.2f && dist <= (claimRadius + 0.18f);
                    bool canTrapAirborneBody = !IsHeadering && !_isChargingShot && _stunTimer <= 0f &&
                        h > 0.45f && h <= bodyTopHeight && dist <= bodyTouchRadius;

                    if (_dummyLetBallRunTimer <= 0f && (canTrapGround || canTrapDropping || canTrapAirborneBody))
                    {
                        float trappedHeight = h;
                        SoccerPlayerController prevLastTouch = ball.LastTouchPlayer;
                        bool wasDroppingOrFast = trappedHeight > 0.22f || speed > 2.8f;
                        bool shouldSwitchOnTouch = isAI && (
                            _autoSwitchToMeOnTouch ||
                            (prevLastTouch != null && !prevLastTouch.isAI && prevLastTouch != this && prevLastTouch.attackingGoalSign == attackingGoalSign));

                        Vector3 incomingPlanarVel = ball.Rb != null
                            ? new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z)
                            : Vector3.zero;
                        Vector3 rawBallXZ = new Vector3(ball.transform.position.x, 0f, ball.transform.position.z);
                        Vector3 playerXZ = new Vector3(transform.position.x, 0f, transform.position.z);
                        Vector3 relTrap = rawBallXZ - playerXZ;
                        float relTrapDist = relTrap.magnitude;
                        if (relTrapDist > 0.88f)
                            rawBallXZ = playerXZ + (relTrap / relTrapDist) * 0.88f;
                        else if (relTrapDist < 0.38f)
                            rawBallXZ = playerXZ + transform.forward * 0.46f;

                        _incomingPassAssistTimer = 0f;
                        _incomingPassSender = null;
                        _autoSwitchToMeOnTouch = false;
                        _incomingPassIsThrough = false;
                        ball.SetOwner(this);
                        _aiBallHoldTimer = 0f;

                        // 리얼 퍼스트 터치 쿠셔닝: 공을 발끝에 순간 고정하지 않고 진행 방향으로 살짝 굴려 내며 자연스럽게 이어받기!
                        Vector3 trapForward = _planarVelocity.sqrMagnitude > 0.35f
                            ? new Vector3(_planarVelocity.x, 0f, _planarVelocity.z).normalized
                            : transform.forward;
                        trapForward.y = 0f;
                        if (trapForward.sqrMagnitude < 0.001f) trapForward = Vector3.right * attackingGoalSign;
                        trapForward.Normalize();

                        Vector3 trapPos = new Vector3(
                            Mathf.Clamp(rawBallXZ.x, -ShotCalculator.PitchHalfLength + SoccerBall.BallRadius, ShotCalculator.PitchHalfLength - SoccerBall.BallRadius),
                            trappedHeight >= 0.48f ? Mathf.Lerp(ball.transform.position.y, SoccerBall.BallRadius + 0.08f, 0.50f) : SoccerBall.BallRadius,
                            Mathf.Clamp(rawBallXZ.z, -ShotCalculator.PitchHalfWidth + SoccerBall.BallRadius, ShotCalculator.PitchHalfWidth - SoccerBall.BallRadius));
                        float trapCarrySpd = Mathf.Clamp(_planarVelocity.magnitude * 1.12f + 1.05f, 1.2f, 8.8f);
                        Vector3 trapTargetVel = Vector3.ClampMagnitude(incomingPlanarVel * 0.14f + trapForward * trapCarrySpd, 9.6f);

                        _dribbleBallInitialized = true;
                        _dribbleTouchCooldown = 0.24f;
                        _dribbleWasSprinting = IsSprintingNow;

                        ball.transform.position = trapPos;
                        float trapImpulseMag = 0f;
                        if (ball.Rb != null && !ball.Rb.isKinematic)
                        {
                            ball.Rb.position = trapPos;
                            Vector3 curV = new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z);
                            ball.Rb.linearVelocity = new Vector3(curV.x, 0f, curV.z);
                            float trapHop = (trappedHeight >= 0.48f ? 0.35f : 0.10f) * ball.Rb.mass;
                            Vector3 trapImp = (trapTargetVel - curV) * ball.Rb.mass;
                            trapImpulseMag = trapImp.magnitude;
                            ball.ApplyDribbleKnockImpulse(trapImp, trapHop, dribbleRollSpinMultiplier);
                        }

                        PreferredFoot foot = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;
                        if (visualRig != null)
                        {
                            float trapDur = trappedHeight >= 0.48f ? 0.46f : 0.38f;
                            visualRig.TriggerTrapping(foot, trapDur, trappedHeight);
                        }

                        if (trappedHeight < 0.48f)
                        {
                            NotifyDribbleTouchFeedback(
                                trapPos,
                                trapForward,
                                trapImpulseMag,
                                Mathf.Clamp01(0.50f + speed * 0.03f),
                                isSprintKnockOn: false,
                                isSharpTurnKeepStep: false,
                                usedRightFoot: foot == PreferredFoot.Right);
                        }

                        // 공이 패스 받는 선수의 몸/발에 닿아 트래핑된 바로 이 순간에 조작 & 카메라 전환!
                        if (shouldSwitchOnTouch)
                        {
                            OnHumanPassExecuted?.Invoke(this);
                            string myName = Profile != null ? Profile.playerName : "동료 선수";
                            OnShotFeedback?.Invoke($"⚽ [패스 연결 완료!] {myName} 선수가 볼을 트래핑해 조작 전환!", false);
                        }
                        else if (!isAI && wasDroppingOrFast)
                        {
                            string trapLabel = trappedHeight >= 0.92f
                                ? "⚽ 가슴 트래핑! 공중볼을 안정적으로 컨트롤"
                                : (trappedHeight >= 0.48f ? "⚽ 허벅지 트래핑! 공중볼 컨트롤 완료" : "⚽ 퍼스트 터치 트래핑! 안정적으로 볼 컨트롤 완료");
                            OnShotFeedback?.Invoke(trapLabel, false);
                        }
                    }
                }
            }
        }

        private void RefreshNearestOpponent()
        {
            if (opponents == null || opponents.Count == 0)
                return;

            SoccerPlayerController best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController cand = opponents[i];
                if (cand == null) continue;
                float sqr = (cand.transform.position - transform.position).sqrMagnitude;
                // 상대 볼 소유자가 근처에 있으면 우선 타겟팅
                if (ball != null && ball.CurrentOwner == cand)
                    sqr *= 0.65f;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = cand;
                }
            }

            if (best != null)
                opponent = best;
        }

        public void UpdateAimTarget()
        {
            CurrentAimTargetType = AimTargetType.None;
            CurrentAimTargetPlayer = null;
            BlitzDashCandidateTarget = null;

            if (isAI) return;

            Vector3 eye = GetFirstPersonEyePosition();
            Vector3 aimDir = GetFirstPersonAimDirection();
            bool iHaveBall = ball != null && ball.CurrentOwner == this;

            SoccerPlayerController bestTarget = null;
            AimTargetType bestType = AimTargetType.None;
            float bestScore = -999f;

            SoccerPlayerController bestDashOpp = null;
            float bestDashScore = -999f;

            // 1. 상대 선수들 체크:
            // - 근거리(<= 5.6m) & 수비 상황일 때만 좌클릭 태클 락온! (원거리 상대 때문에 슛/오버헤드킥이 태클로 씹히는 버그 완벽 차단!)
            // - 중거리(~15.5m) 상대 볼 소유자는 Space×2 순간 돌진 탈취 후보로 표시!
            if (opponents != null && !iHaveBall && !CanDoAcrobaticNow)
            {
                for (int i = 0; i < opponents.Count; i++)
                {
                    SoccerPlayerController opp = opponents[i];
                    if (opp == null) continue;

                    Vector3 toOpp = (opp.transform.position + Vector3.up * 0.95f) - eye;
                    float dist = toOpp.magnitude;
                    if (dist < 0.05f || dist > 16.0f) continue;

                    float angle = Vector3.Angle(aimDir, toOpp);
                    bool oppNearOrHasBall = ball != null && (ball.CurrentOwner == opp || Vector3.Distance(opp.transform.position, ball.transform.position) <= 3.5f);

                    if (dist <= 8.2f && angle < 32f && oppNearOrHasBall)
                    {
                        float dScore = (34f - angle) * 2.2f - dist * 0.7f + (ball != null && ball.CurrentOwner == opp ? 18f : 0f);
                        if (dScore > bestDashScore)
                        {
                            bestDashScore = dScore;
                            bestDashOpp = opp;
                        }
                    }

                    // 좌클릭 태클 조준은 실제 태클 대시 타격 사거리(<= 5.6m) 이내일 때만 활성화!
                    if (dist <= 5.6f && angle < 25f)
                    {
                        float proj = Mathf.Max(0.1f, Vector3.Dot(toOpp, aimDir));
                        Vector3 perp = toOpp - aimDir * proj;
                        if (perp.magnitude <= 1.85f)
                        {
                            float score = (27f - angle) * 3.2f - dist * 1.4f + (oppNearOrHasBall ? 14f : 0f);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestTarget = opp;
                                bestType = AimTargetType.Opponent;
                            }
                        }
                    }
                }
            }

            // 2. 동료 선수들 체크 (조준 시 좌클릭 = 패스 / 패스 요청 대상)
            if (teammates != null && !_isDraggingCurveShot)
            {
                for (int i = 0; i < teammates.Count; i++)
                {
                    SoccerPlayerController mate = teammates[i];
                    if (mate == null || mate == this) continue;

                    Vector3 toMate = (mate.transform.position + Vector3.up * 0.95f) - eye;
                    float dist = toMate.magnitude;
                    if (dist < 0.8f || dist > 65f) continue;

                    float proj = Vector3.Dot(toMate, aimDir);
                    if (proj <= 0.2f) continue;

                    Vector3 perp = toMate - aimDir * proj;
                    float perpDist = perp.magnitude;
                    float maxAllowedPerp = Mathf.Clamp(1.30f + proj * 0.058f, 1.30f, 3.8f);

                    if (perpDist <= maxAllowedPerp)
                    {
                        float angle = Vector3.Angle(aimDir, toMate);
                        if (angle < 21f)
                        {
                            // 골문을 정면 조준해 슈팅하려는데 동료가 골문 근처 선상에 살짝 겹친 경우 슛 방해 최소화 (각도 11도 이내 정밀 조준 요구)
                            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 1.2f, 0f);
                            float angleToGoal = Vector3.Angle(aimDir, goalCenter - eye);
                            if (iHaveBall && angleToGoal < 10f && angle > 9.5f)
                                continue;

                            float score = (26f - angle) * 3.2f - dist * 0.32f;
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestTarget = mate;
                                bestType = AimTargetType.Teammate;
                            }
                        }
                    }
                }
            }

            CurrentAimTargetPlayer = bestTarget;
            CurrentAimTargetType = bestType;
            BlitzDashCandidateTarget = bestDashOpp;
        }

        private void UpdateGroundBallArrowVisual()
        {
            if (isAI || _groundBallArrowRoot == null)
                return;

            bool isBroadcast = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
            bool suppressed = visualRig != null && visualRig.IsIndicatorsSuppressed;
            bool shouldShow = !suppressed && !isBroadcast && _controlsEnabled && ball != null && ball.CurrentOwner != this && !_isInAcrobaticRoutine && !_isInCloneShotRoutine && !_isInFireTornadoRoutine;
            if (_groundBallArrowRoot.gameObject.activeSelf != shouldShow)
                _groundBallArrowRoot.gameObject.SetActive(shouldShow);

            if (!shouldShow)
                return;

            Vector3 myPos = transform.position;
            Vector3 toBall = ball.transform.position - myPos;
            toBall.y = 0f;
            float planarDist = toBall.magnitude;

            Vector3 dir = planarDist > 0.05f ? (toBall / planarDist) : transform.forward;
            float orbitRadius = Mathf.Clamp(planarDist * 0.45f, 0.95f, 1.52f);
            float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * 8.0f) * 0.08f;

            _groundBallArrowRoot.position = new Vector3(
                myPos.x + dir.x * orbitRadius,
                0.07f,
                myPos.z + dir.z * orbitRadius);
            _groundBallArrowRoot.rotation = Quaternion.LookRotation(dir, Vector3.up);

            float distScale = Mathf.Lerp(0.92f, 1.35f, Mathf.InverseLerp(4f, 45f, planarDist)) * pulse;
            _groundBallArrowRoot.localScale = new Vector3(distScale, 1f, distScale);

            if (_groundBallArrowMat != null)
            {
                Color arrowTint;
                if (ball.CurrentOwner != null && ball.CurrentOwner.attackingGoalSign == attackingGoalSign)
                    arrowTint = new Color(0.18f, 1.0f, 0.68f); // 우리 팀 동료 소유: 에메랄드 시안
                else if (ball.CurrentOwner != null)
                    arrowTint = new Color(1.0f, 0.34f, 0.16f); // 상대 팀 소유: 경고 레드-오렌지
                else
                    arrowTint = new Color(1.0f, 0.88f, 0.18f); // 루즈볼: 하이비저빌리티 골드

                Color hdr = arrowTint * 2.4f;
                hdr.a = 1f;
                if (_groundBallArrowMat.HasProperty("_BaseColor")) _groundBallArrowMat.SetColor("_BaseColor", hdr);
                if (_groundBallArrowMat.HasProperty("_Color")) _groundBallArrowMat.SetColor("_Color", hdr);
            }
        }

        public SoccerPlayerController FindBestPassTarget(
            Vector3 lookDirPlanar,
            bool preferForward,
            float powerCharge01 = -1f,
            bool isThroughPass = false)
        {
            if (teammates == null || teammates.Count == 0)
                return null;

            lookDirPlanar.y = 0f;
            if (lookDirPlanar.sqrMagnitude < 0.001f)
                lookDirPlanar = Vector3.right * attackingGoalSign;
            lookDirPlanar.Normalize();

            bool usePowerDistance = powerCharge01 >= 0f;
            float clampedPower = usePowerDistance ? Mathf.Clamp01(powerCharge01) : 0.45f;
            // 짧게 누르면 가까운 동료(~9.5m), 길게 누를수록 멀리 있는 동료(~46m)를 우선 선택!
            float desiredDist = Mathf.Lerp(9.5f, 46.0f, clampedPower);

            SoccerPlayerController best = null;
            float bestScore = -999f;

            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this || mate.IsSentOff) continue;

                Vector3 diff = mate.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist < 2.2f || dist > 68f) continue;

                Vector3 dir = diff / dist;
                float alignDot = Vector3.Dot(lookDirPlanar, dir);
                float forwardProgress = dir.x * attackingGoalSign;
                float aimForwardness = lookDirPlanar.x * attackingGoalSign;

                if (!isAI && usePowerDistance)
                {
                    // FC 온라인 세미-어시스트 패스 보정 (8방향 키보드 입력 특성을 고려해 적정 각도 내 동료는 정밀하게 포착):
                    // 1) 각도 제한: 근거리(<=20m) ±53°(dot>=0.60), 중·장거리 ±48°(dot>=0.66)
                    float minAlignDot = dist <= 20.0f ? 0.60f : 0.66f;
                    if (alignDot < minAlignDot)
                        continue;

                    // 2) 조준선 수직 이탈 거리(횡오차) 제한
                    float sinAngle = Mathf.Sqrt(Mathf.Max(0f, 1f - alignDot * alignDot));
                    float lateralMissDist = dist * sinAngle;
                    float maxLateralMiss = isThroughPass ? 13.2f : 11.8f;
                    if (lateralMissDist > maxLateralMiss)
                        continue;

                    // 3) 게이지 거리 오차 제한
                    float distDiff = Mathf.Abs(dist - desiredDist);
                    float maxDistTol = Mathf.Lerp(24.0f, 34.0f, clampedPower);
                    if (distDiff > maxDistTol)
                        continue;

                    // 입력 방향 일치도(70%) + 파워 거리 일치도(30%) + 열린 패스 길목/온사이드 우선 가산
                    float dirWeight01 = Mathf.InverseLerp(minAlignDot, 1.0f, alignDot);
                    float distWeight01 = 1.0f - Mathf.Clamp01(distDiff / maxDistTol);
                    float score = dirWeight01 * 7.2f + distWeight01 * 3.0f;
                    if (!IsDirectGroundPassLaneCrowded(mate))
                        score += 0.55f;
                    if (IsTeammateCurrentlyOffside(mate))
                        score -= 1.25f;
                    if (preferForward && aimForwardness > 0.30f)
                        score += forwardProgress * (isThroughPass ? 0.30f : 0.14f);
                    if (isThroughPass)
                    {
                        float roomAhead = (ShotCalculator.PitchHalfLength - 4.0f) - mate.transform.position.x * attackingGoalSign;
                        if (roomAhead > 5.0f) score += 0.22f;
                        if (mate._qInfiltrateRunTimer > 0f) score += 1.05f;
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = mate;
                    }
                    continue;
                }

                float aiDistScore = usePowerDistance
                    ? (-Mathf.Abs(dist - desiredDist) * 0.068f + (clampedPower > 0.55f ? dist * 0.012f : 0f))
                    : (-dist * 0.018f);

                float aiScore = alignDot * (usePowerDistance ? 4.85f : 3.20f) + aiDistScore;
                if (preferForward && aimForwardness > 0.25f)
                    aiScore += forwardProgress * (isThroughPass ? 0.42f : 0.22f);
                if (isThroughPass)
                {
                    float roomAhead = (ShotCalculator.PitchHalfLength - 4.0f) - mate.transform.position.x * attackingGoalSign;
                    if (roomAhead > 5.0f) aiScore += 0.28f;
                    string posCode = mate.Profile != null ? mate.Profile.positionCode : string.Empty;
                    if (mate.tacticalRole == TacticalRole.Striker || mate.AssignedSlot.line == PositionLine.Midfielder
                        || posCode == "LW" || posCode == "RW" || posCode == "ST" || posCode == "CF" || posCode == "CAM"
                        || posCode == "LM" || posCode == "RM" || posCode == "LCM" || posCode == "RCM")
                        aiScore += 0.24f;
                    if (mate._qInfiltrateRunTimer > 0f)
                        aiScore += 0.85f;
                }
                if (!mate.isAI)
                    aiScore += 0.85f; // 블루 AI가 패스할 때 인간 플레이어(스트라이커) 최우선 선호!

                if (aiScore > bestScore)
                {
                    bestScore = aiScore;
                    best = mate;
                }
            }

            return best;
        }

        public void CommandInfiltrateRun(Vector3 targetSpot, float duration = 3.4f)
        {
            _callShortTimer = 0f;
            _callShortCaller = null;
            _qInfiltrateRunTimer = duration;
            _qInfiltrateTarget = targetSpot;
            _aiEvasiveDribbleTimer = 0f;
        }

        public void CommandCallShort(SoccerPlayerController caller, float duration = 3.2f)
        {
            if (caller == null || caller == this) return;
            _qInfiltrateRunTimer = 0f;
            _callShortCaller = caller;
            _callShortTimer = duration;
            _aiEvasiveDribbleTimer = 0f;
        }

        public void CommandOffsideTrap(float duration = 2.8f)
        {
            _offsideTrapTimer = Mathf.Max(_offsideTrapTimer, duration);
        }

        public void CommandTeamPress(float duration = 7.5f)
        {
            _teamPressTimer = duration <= 0f ? 0f : Mathf.Max(_teamPressTimer, duration);
        }

        private void TriggerTeammateInfiltrationRun(Vector2 moveInput)
        {
            if (teammates == null || teammates.Count == 0) return;

            bool isBroadcastView = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
            Vector3 aimDir;
            if (isBroadcastView)
            {
                if (moveInput.sqrMagnitude > 0.04f)
                    aimDir = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
                else if (Time.time - _lastBroadcastAimTime <= 0.35f && _lastBroadcastAimDir.sqrMagnitude > 0.04f)
                    aimDir = _lastBroadcastAimDir.normalized;
                else
                    aimDir = transform.forward;
            }
            else
            {
                aimDir = GetFirstPersonAimDirection();
            }
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.01f) aimDir = new Vector3(attackingGoalSign, 0f, 0f);
            aimDir.Normalize();

            SoccerPlayerController bestMate = null;
            float bestScore = -9999f;

            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this || mate.IsSentOff) continue;

                Vector3 diff = mate.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist < 1.8f || dist > 50.0f) continue;

                float dirDot = Vector3.Dot(diff / dist, aimDir);
                float forwardProgress = (mate.transform.position.x - transform.position.x) * attackingGoalSign;

                PositionLine mateLine = mate.Profile != null ? mate.Profile.positionLine : mate.AssignedSlot.line;
                float roleBonus = 0f;
                if (mateLine == PositionLine.Forward || mate.tacticalRole == TacticalRole.Striker)
                    roleBonus = 1.25f;
                else if (mateLine == PositionLine.Midfielder || mate.AssignedSlot.line == PositionLine.Midfielder)
                    roleBonus = 1.15f;

                // 이미 침투 중인 동료는 큰 감점을 주어 [Q] 연타 시 미드필더 등 2선 동료도 연달아 침투!
                float alreadyRunningPenalty = mate._qInfiltrateRunTimer > 0.35f ? -6.5f : 0f;
                float score = dirDot * 5.6f
                            + Mathf.Clamp(forwardProgress * 0.04f, -0.45f, 0.90f)
                            - dist * 0.045f
                            + roleBonus
                            + alreadyRunningPenalty;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMate = mate;
                }
            }

            if (bestMate == null) return;

            PositionLine chosenLine = bestMate.Profile != null ? bestMate.Profile.positionLine : bestMate.AssignedSlot.line;
            float runAdvance = chosenLine == PositionLine.Midfielder ? 22.0f : 18.0f;
            float runDuration = chosenLine == PositionLine.Midfielder ? 4.4f : 3.8f;

            float targetX = Mathf.Clamp(
                Mathf.Max(bestMate.transform.position.x * attackingGoalSign + runAdvance, transform.position.x * attackingGoalSign + 16.0f),
                -ShotCalculator.PitchHalfLength + 12f,
                ShotCalculator.PitchHalfLength - 3.2f) * attackingGoalSign;
            float targetZ = Mathf.Clamp(bestMate.transform.position.z * 0.85f, -ShotCalculator.PitchHalfWidth + 4.5f, ShotCalculator.PitchHalfWidth - 4.5f);

            bestMate.CommandInfiltrateRun(new Vector3(targetX, 0f, targetZ), runDuration);
            string mateName = bestMate.Profile != null ? bestMate.Profile.playerName : "동료 선수";
            RaiseFifaQuickCallout($"[Q 침투] {mateName} 전방 침투!", new Color(1.0f, 0.84f, 0.22f));
            OnShotFeedback?.Invoke($"🏃 [Q 침투!] {mateName} 선수가 전방 빈 공간으로 침투합니다!", false);
        }

        /// <summary>
        /// FIFA 공격 시 [Z] 단타: 동료 가까이 부르기 (Call Teammate Short) — 가까운 공격/미드필드 동료가 패스 받으러 다가옴!
        /// </summary>
        private void TriggerCallTeammateShort(Vector2 moveInput)
        {
            if (teammates == null || teammates.Count == 0) return;

            Vector3 aimDir = moveInput.sqrMagnitude > 0.04f
                ? new Vector3(moveInput.x, 0f, moveInput.y).normalized
                : transform.forward;

            SoccerPlayerController bestMate = null;
            float bestScore = -9999f;

            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this || mate.IsSentOff) continue;

                Vector3 diff = mate.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist < 4.0f || dist > 44.0f) continue;

                float dirDot = Vector3.Dot(diff / dist, aimDir);
                float score = dirDot * 2.6f - dist * 0.11f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMate = mate;
                }
            }

            if (bestMate == null) return;

            bestMate.CommandCallShort(this, 3.4f);
            string mateName = bestMate.Profile != null ? bestMate.Profile.playerName : "동료 선수";
            RaiseFifaQuickCallout($"[Z 선수 부르기] {mateName} 가까이 접근!", new Color(0.24f, 0.92f, 1.0f));
            OnShotFeedback?.Invoke($"📣 [Z 동료 부르기!] {mateName} 선수가 패스를 받기 위해 가까이 다가옵니다!", false);
        }

        /// <summary>
        /// FIFA [D → S] 슛 페이크 / 슛 캔슬: 차징 중인 슛을 즉시 취소하고 방향키 쪽으로 순간 컷 돌파 + 주변 수비수 역동작 경직!
        /// </summary>
        private void PerformFakeShotCancel(Vector2 moveInput)
        {
            ResetCloneComboState();
            ResetFireTornadoComboState();
            _isChargingShot = false;
            _shotCharge01 = 0f;
            _chargingFinesse = false;
            _finesseShotRequested = false;
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            EndExternalCurveDragTracking();
            _passCooldown = 0.24f;

            Vector3 cutDir;
            bool isBroadcastView = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
            if (moveInput.sqrMagnitude > 0.04f)
            {
                cutDir = isBroadcastView
                    ? new Vector3(moveInput.x, 0f, moveInput.y).normalized
                    : (transform.forward * moveInput.y + transform.right * moveInput.x).normalized;
            }
            else
            {
                // 방향키 미입력 시 현재 진행 방향에서 안쪽 대각선 48도로 날카롭게 꺾음!
                float sideSign = transform.position.z >= 0f ? -1f : 1f;
                cutDir = (Quaternion.Euler(0f, sideSign * 48f, 0f) * transform.forward).normalized;
            }
            if (cutDir.sqrMagnitude < 0.01f) cutDir = transform.forward;

            _fakeShotBurstDir = cutDir;
            _fakeShotBurstTimer = 0.24f;
            float topSpeed = Profile != null ? Profile.EffectiveTopSpeed : 8.0f;
            _planarVelocity = cutDir * (topSpeed * 1.12f);

            // 주변 4.4m 이내 상대 수비수들을 슛 페이크 역동작으로 0.45초간 경직!
            if (opponents != null)
            {
                for (int i = 0; i < opponents.Count; i++)
                {
                    SoccerPlayerController opp = opponents[i];
                    if (opp == null) continue;
                    float dist = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(opp.transform.position.x, opp.transform.position.z));
                    if (dist <= 4.4f)
                        opp.ApplyFakeShotFreeze(0.45f);
                }
            }

            if (visualRig != null)
                visualRig.TriggerNormalKick(Profile != null ? Profile.preferredFoot : PreferredFoot.Right, finesse: true);

            OnShotFeedback?.Invoke("⚡ [슛 페이크 / 캔슬!] 수비수를 역동작으로 속이고 날카롭게 꺾어 돌파!", false);
        }

        #region 22-Player Inazuma Eleven Signature Hissatsu System (Player Team Only — AI Disabled)

        /// <summary>
        /// 우리 팀 플레이어 전용 [X] 키 고유 썬더일레븐 필살기 발동! (AI는 절대 호출/발동 불가)
        /// </summary>
        public bool TryActivateSignatureSkill(Vector2 moveInput)
        {
            if (isAI || !_controlsEnabled || Profile == null || ball == null)
                return false;
            if (Profile.signatureSkill == PlayerHissatsuType.None)
                return false;
            if (_hissatsuCooldownTimer > 0f || _isPerformingHissatsuRoutine || IsPerformingAcrobatic)
                return false;

            PlayerHissatsuType skill = Profile.signatureSkill;
            bool hasBall = ball.CurrentOwner == this;
            float distToBall = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));
            bool nearLooseBall = ball.CurrentOwner == null && !ball.IsHeldByGoalkeeper && distToBall <= 2.65f;
            bool canPlayBall = hasBall || nearLooseBall;

            switch (Profile.skillCategory)
            {
                case HissatsuCategory.Shot:
                    if (!canPlayBall) return false;
                    StartHissatsuCooldown();
                    StartCoroutine(ExecuteHissatsuShotRoutine(skill, moveInput));
                    return true;

                case HissatsuCategory.Dribble:
                    // 누누 멘데스 '질풍 대시'는 공이 없을 때도(역습 추격/오버래핑) 발동 가능!
                    if (skill != PlayerHissatsuType.ShippuuDash && !canPlayBall)
                        return false;
                    StartHissatsuCooldown();
                    ExecuteHissatsuDribbleSkill(skill, moveInput);
                    return true;

                case HissatsuCategory.Defense:
                    if (hasBall || ball.IsHeldByGoalkeeper)
                        return false;
                    StartHissatsuCooldown();
                    ExecuteHissatsuDefenseSkill(skill);
                    return true;

                default:
                    return false;
            }
        }

        private void StartHissatsuCooldown()
        {
            _hissatsuCooldownTimer = Profile != null && Profile.skillCooldownSeconds > 1f
                ? Profile.skillCooldownSeconds
                : 12f;
        }

        private bool _hissatsuSlowMoOwned;
        private Coroutine _hissatsuSlowMoCoroutine;

        private void RestoreHissatsuTimeScaleAndZoom()
        {
            if (_hissatsuSlowMoCoroutine != null)
            {
                StopCoroutine(_hissatsuSlowMoCoroutine);
                _hissatsuSlowMoCoroutine = null;
            }
            if (_hissatsuSlowMoOwned)
            {
                _hissatsuSlowMoOwned = false;
                Time.timeScale = 1.0f;
                Time.fixedDeltaTime = 0.02f;
            }
            if (_isPerformingHissatsuRoutine)
            {
                _isPerformingHissatsuRoutine = false;
                if (ball != null) ball.IsLockedForCinematic = false;
                _jumpHeightOffset = 0f;
                if (visualRig != null) visualRig.SetJumpHeightOffset(0f);
            }
            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.EndHissatsuSkillZoom();
        }

        private void TriggerHissatsuBriefSlowMoAndZoom(Vector3 forwardDir, float slowScale = 0.28f, float slowMoDurRealtime = 0.56f, float zoomDurRealtime = 0.92f)
        {
            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.BeginHissatsuSkillZoom(transform, forwardDir, zoomDurRealtime);

            if (_hissatsuSlowMoCoroutine != null)
                StopCoroutine(_hissatsuSlowMoCoroutine);
            _hissatsuSlowMoCoroutine = StartCoroutine(HissatsuBriefSlowMoRoutine(slowScale, slowMoDurRealtime));
        }

        private IEnumerator HissatsuBriefSlowMoRoutine(float slowScale, float durRealtime)
        {
            _hissatsuSlowMoOwned = true;
            Time.timeScale = slowScale;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            float elapsed = 0f;
            while (elapsed < durRealtime)
            {
                elapsed += Time.unscaledDeltaTime;
                // 후반부(75%~100%)는 부드럽게 정상 속도로 램프업!
                if (elapsed > durRealtime * 0.72f)
                {
                    float rampT = Mathf.Clamp01((elapsed - durRealtime * 0.72f) / (durRealtime * 0.28f));
                    Time.timeScale = Mathf.Lerp(slowScale, 1.0f, rampT);
                    Time.fixedDeltaTime = 0.02f * Time.timeScale;
                }
                yield return null;
            }

            if (_hissatsuSlowMoOwned)
            {
                _hissatsuSlowMoOwned = false;
                Time.timeScale = 1.0f;
                Time.fixedDeltaTime = 0.02f;
            }
            _hissatsuSlowMoCoroutine = null;
        }

        private IEnumerator ExecuteHissatsuShotRoutine(PlayerHissatsuType skill, Vector2 aimInput)
        {
            if (ball == null || Profile == null) yield break;

            _isPerformingHissatsuRoutine = true;
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            EndExternalCurveDragTracking();

            Vector3 goalCenter = new Vector3(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Vector3 toGoal = goalCenter - transform.position;
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f) toGoal = Vector3.right * attackingGoalSign;
            toGoal.Normalize();

            FirstPersonYaw = Quaternion.LookRotation(toGoal, Vector3.up).eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);

            Color themeCol = Profile.skillThemeColor;
            bool isAerialSkill = skill == PlayerHissatsuType.FireTornado
                              || skill == PlayerHissatsuType.GodKnows
                              || skill == PlayerHissatsuType.TenkuuOtoshi;
            bool isWolfDash = skill == PlayerHissatsuType.WolfLegend;

            // 필살 슈팅 발동: 히어로 클로즈업 줌 + 드라마틱 슬로우모션으로 모션·초대형 3D 이펙트 선명하게 감상!
            _hissatsuSlowMoOwned = true;
            Time.timeScale = 0.24f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.BeginHissatsuSkillZoom(transform, toGoal, isAerialSkill ? 1.24f : 1.08f);

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.SpawnHissatsuSkillVfx(
                    skill, transform, ball, toGoal, themeCol,
                    skill == PlayerHissatsuType.FireTornado ? 1.65f : (isAerialSkill ? 1.45f : 1.35f));

            if (isWolfDash)
            {
                // 음바페 '울프 레전드': 초음속 늑대 돌진 돌파(주변 수비수 7.5m 넉백!) -> 공중 쌍발톱 360° 회전 강타!
                FreezeNearbyOpponents(7.5f, 1.15f, pushOutSpeed: 7.2f);
                float dashDur = 0.42f;
                float elapsed = 0f;
                while (elapsed < dashDur)
                {
                    float udt = Time.unscaledDeltaTime;
                    elapsed += udt;
                    _planarVelocity = toGoal * 10.5f;
                    MovePlanarWithBounds(_planarVelocity * udt);
                    if (visualRig != null)
                        visualRig.UpdateProceduralAnimation(toGoal * 12.5f, true, udt * 0.65f);
                    Vector3 bPos = transform.position + toGoal * 0.56f + Vector3.up * SoccerBall.BallRadius;
                    ball.transform.position = bPos;
                    if (ball.Rb != null && !ball.Rb.isKinematic) ball.Rb.linearVelocity = Vector3.zero;
                    yield return null;
                }
                if (visualRig != null)
                    visualRig.TriggerHissatsuSkillMotion(skill, Profile.preferredFoot, 0.58f);
                float slashDur = 0.42f;
                elapsed = 0f;
                while (elapsed < slashDur)
                {
                    float udt = Time.unscaledDeltaTime;
                    elapsed += udt;
                    if (visualRig != null)
                        visualRig.UpdateProceduralAnimation(Vector3.zero, false, udt);
                    Vector3 bPos = transform.position + toGoal * 0.72f + Vector3.up * (SoccerBall.BallRadius + Mathf.Sin((elapsed / slashDur) * Mathf.PI) * 0.85f);
                    ball.transform.position = bPos;
                    yield return null;
                }
            }
            else if (isAerialSkill)
            {
                // 호날두(파이어 토네이도) · 메시(갓 노우즈) · 펠레(천공 떨어뜨리기):
                // 각 선수 전용 초대형 공중 시그니처 모션(1080° 회오리 / 천사 부양 회전 / 360° 우주 백플립)!
                bool isFireTornado = skill == PlayerHissatsuType.FireTornado;
                FreezeNearbyOpponents(7.2f, 1.10f, pushOutSpeed: 6.4f);
                ball.SetOwner(null);
                ball.IsLockedForCinematic = true;
                if (ball.Rb != null)
                {
                    ball.Rb.linearVelocity = Vector3.zero;
                    ball.Rb.angularVelocity = Vector3.zero;
                }
                Vector3 startBall = ball.transform.position;
                Vector3 apexBall = transform.position + toGoal * 0.92f + Vector3.up * (skill == PlayerHissatsuType.TenkuuOtoshi ? 2.25f : 2.05f);

                if (visualRig != null)
                {
                    // 각 공중 필살기 모션 자체가 _bodyRoot 높이를 제어하므로 _jumpHeightOffset 이중 합산 방지!
                    _jumpHeightOffset = 0f;
                    visualRig.SetJumpHeightOffset(0f);
                    visualRig.TriggerHissatsuSkillMotion(skill, Profile.preferredFoot, 0.98f);
                }

                float riseDur = isFireTornado ? 0.78f : 0.76f;
                float elapsed = 0f;
                while (elapsed < riseDur)
                {
                    float udt = Time.unscaledDeltaTime;
                    elapsed += udt;
                    float t = Mathf.Clamp01(elapsed / riseDur);
                    if (visualRig != null)
                        visualRig.UpdateProceduralAnimation(Vector3.zero, false, udt);
                    ball.transform.position = Vector3.Lerp(startBall, apexBall, t);
                    yield return null;
                }
                ball.IsLockedForCinematic = false;
            }
            else
            {
                // 바나나 슛 · 황제 펭귄 2호 · 이터널 블리자드 · 폭열 스톰 · 타이거 드라이브:
                // 일반 킥 대신 선수별 다단계 필살기 전용 회전·도약 시그니처 모션 + 6.5m 수비수 넉백!
                FreezeNearbyOpponents(6.5f, 1.05f, pushOutSpeed: 6.0f);
                if (visualRig != null)
                {
                    _jumpHeightOffset = 0f;
                    visualRig.SetJumpHeightOffset(0f);
                    visualRig.TriggerHissatsuSkillMotion(skill, Profile.preferredFoot, 0.88f);
                }

                float windup = 0.68f;
                float elapsed = 0f;
                while (elapsed < windup)
                {
                    float udt = Time.unscaledDeltaTime;
                    elapsed += udt;
                    float t = Mathf.Clamp01(elapsed / windup);
                    if (visualRig != null)
                        visualRig.UpdateProceduralAnimation(Vector3.zero, false, udt);
                    float ballLift = (skill == PlayerHissatsuType.BananaShot) ? 0.22f : Mathf.Sin(t * Mathf.PI * 0.85f) * 0.88f;
                    Vector3 bPos = transform.position + toGoal * 0.65f + Vector3.up * (SoccerBall.BallRadius + ballLift);
                    ball.transform.position = bPos;
                    yield return null;
                }
            }

            // === 임팩트 순간! 짜릿한 0.09초 히트스톱 후 정상 속도 복귀 & 초대형 혜성 필살 슈팅 발사 ===
            Time.timeScale = 0.05f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            ComputedShotResult result = ShotCalculator.ComputeHissatsuShot(
                this, ball, targetGoalkeeper, attackingGoalSign, skill, aimInput);

            Vector3 footWorld = visualRig != null
                ? visualRig.GetFootWorldPosition(result.metadata.footUsed)
                : ball.transform.position;

            if (ImpactVfxManager.Instance != null)
            {
                if (skill == PlayerHissatsuType.FireTornado)
                    ImpactVfxManager.Instance.TriggerFireTornadoImpactVfx(footWorld, ball, result.launchVelocity.normalized);
                else
                    ImpactVfxManager.Instance.TriggerShotImpactVfx(footWorld, ball, result.launchVelocity.normalized, result.metadata.vfxType, isAcrobatic: true);

                // 모든 필살기 슛에 공을 감싸는 초대형 혜성·소용돌이·충격파 비행 오라 부착!
                ImpactVfxManager.Instance.SpawnHissatsuBallFlightAura(ball, result.launchVelocity.normalized, themeCol, 1.45f);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.48f, 0.30f);
            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.85f);

            yield return new WaitForSecondsRealtime(0.09f);

            // 정상 속도 복귀 + 줌 해제 -> 공이 골문으로 꽂히는 궤적을 깔끔하게 감상!
            _hissatsuSlowMoOwned = false;
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = 0.02f;
            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.EndHissatsuSkillZoom();

            ball.LaunchShot(
                result.metadata,
                result.launchVelocity,
                result.magnusAcceleration,
                result.curveDuration,
                result.spinAngularVelocity);
            RecordShotPowerFlash(1.0f, isCurve: skill == PlayerHissatsuType.BananaShot || skill == PlayerHissatsuType.GodKnows);

            OnShotFeedback?.Invoke(result.feedbackSummary, false);

            // 공중 착지 마무리
            if (_jumpHeightOffset > 0.05f)
            {
                float landElapsed = 0f;
                float startH = _jumpHeightOffset;
                while (landElapsed < 0.20f)
                {
                    landElapsed += Time.deltaTime;
                    _jumpHeightOffset = Mathf.Lerp(startH, 0f, landElapsed / 0.20f);
                    if (visualRig != null)
                        visualRig.SetJumpHeightOffset(_jumpHeightOffset);
                    yield return null;
                }
                _jumpHeightOffset = 0f;
                if (visualRig != null)
                    visualRig.SetJumpHeightOffset(0f);
            }

            _isPerformingHissatsuRoutine = false;
        }

        private void ExecuteHissatsuDribbleSkill(PlayerHissatsuType skill, Vector2 moveInput)
        {
            Vector3 burstDir = moveInput.sqrMagnitude > 0.04f
                ? new Vector3(moveInput.x, 0f, moveInput.y).normalized
                : transform.forward;
            if (burstDir.sqrMagnitude < 0.01f) burstDir = Vector3.right * attackingGoalSign;

            float dur = 2.0f;
            float speedMult = 1.30f;

            switch (skill)
            {
                case PlayerHissatsuType.IllusionBall: // 뎀벨레: 일루전 볼 (광역 환상 교란!)
                    dur = 2.6f;
                    speedMult = 1.35f;
                    FreezeNearbyOpponents(7.8f, 1.45f, pushOutSpeed: 8.5f, HissatsuHitReactionType.CycloneBlown);
                    break;

                case PlayerHissatsuType.HeavensTime: // 페드리: 헤븐즈 타임 (11m 초대형 광역 시간 정지!)
                    dur = 2.8f;
                    speedMult = 1.32f;
                    FreezeNearbyOpponents(11.0f, 2.25f, pushOutSpeed: 0.6f, HissatsuHitReactionType.TimeFreezePause);
                    break;

                case PlayerHissatsuType.WindGodsDance: // 비티냐: 풍신의 춤 (9.5m 태풍 넉백!)
                    dur = 2.5f;
                    speedMult = 1.34f;
                    FreezeNearbyOpponents(9.5f, 1.65f, pushOutSpeed: 15.5f, HissatsuHitReactionType.CycloneBlown);
                    break;

                case PlayerHissatsuType.ShippuuDash: // 누누 멘데스: 질풍 대시 (초음속 돌풍 질주!)
                    dur = 3.0f;
                    speedMult = 1.46f;
                    FreezeNearbyOpponents(6.5f, 1.15f, pushOutSpeed: 11.5f, HissatsuHitReactionType.CycloneBlown);
                    break;

                case PlayerHissatsuType.BunshinFeint: // 마라도나: 분신 페이크 (잔상 무적 돌파!)
                    dur = 2.8f;
                    speedMult = 1.38f;
                    FreezeNearbyOpponents(8.2f, 1.55f, pushOutSpeed: 9.5f, HissatsuHitReactionType.WallSlamKnockdown);
                    break;

                case PlayerHissatsuType.LightningAccel: // 사비: 라이트닝 액셀 (초광속 번개 드리블 돌파!)
                    dur = 2.9f;
                    speedMult = 1.44f;
                    FreezeNearbyOpponents(7.5f, 1.55f, pushOutSpeed: 11.5f, HissatsuHitReactionType.ElectroShock);
                    break;
            }

            _hissatsuBuffTimer = dur;
            _hissatsuSpeedMult = speedMult;
            float topSpeed = Profile != null ? Profile.EffectiveTopSpeed : 8.2f;
            _planarVelocity = burstDir * (topSpeed * speedMult);

            if (visualRig != null)
                visualRig.TriggerHissatsuSkillMotion(skill, Profile != null ? Profile.preferredFoot : PreferredFoot.Right, 0.72f);

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.SpawnHissatsuSkillVfx(skill, transform, ball, burstDir, Profile.skillThemeColor, dur);
            TriggerHissatsuBriefSlowMoAndZoom(burstDir, slowScale: 0.26f, slowMoDurRealtime: 0.56f, zoomDurRealtime: 0.92f);
            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.30f, 0.22f);

            OnShotFeedback?.Invoke($"✨ [{Profile.skillNameKor}!!] 압도적인 힘으로 수비진을 돌파합니다!", false);
        }

        private void ExecuteHissatsuPassSkill(PlayerHissatsuType skill)
        {
            // 사비 '루트 오브 스카이': 인터셉트 불가 초정밀 마법 킬패스!
            SoccerPlayerController target = null;
            float bestScore = -9999f;
            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this) continue;
                float fwdGain = (mate.transform.position.x - transform.position.x) * attackingGoalSign;
                float dist = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(mate.transform.position.x, mate.transform.position.z));
                if (dist < 4.0f || dist > 68.0f) continue;
                float roleBonus = mate.AssignedSlot.line == PositionLine.Forward ? 12.0f : 0f;
                float score = fwdGain * 1.4f + roleBonus - Mathf.Abs(dist - 24f) * 0.25f;
                if (score > bestScore)
                {
                    bestScore = score;
                    target = mate;
                }
            }

            if (target == null)
                target = FindBestPassTarget(transform.forward, preferForward: true);
            if (target == null) return;

            FreezeNearbyOpponents(6.5f, 1.25f, pushOutSpeed: 9.5f, HissatsuHitReactionType.CycloneBlown);

            Vector3 startPos = new Vector3(ball.transform.position.x, Mathf.Max(ball.transform.position.y, SoccerBall.BallRadius), ball.transform.position.z);
            float roomToGoal = Mathf.Max(0f, (ShotCalculator.PitchHalfLength - 5.0f) - target.transform.position.x * attackingGoalSign);
            float lead = Mathf.Min(7.5f, Mathf.Max(2.5f, roomToGoal));
            Vector3 dropSpot = target.transform.position + new Vector3(attackingGoalSign * lead, 0f, 0f);
            dropSpot.x = Mathf.Clamp(dropSpot.x, -ShotCalculator.PitchHalfLength + 4f, ShotCalculator.PitchHalfLength - 4f);
            dropSpot.z = Mathf.Clamp(dropSpot.z, -ShotCalculator.PitchHalfWidth + 3f, ShotCalculator.PitchHalfWidth - 3f);
            dropSpot.y = 0.35f;

            // 천공 항로 경로 상의 상대 수비수들을 좌우로 갈라 밀어내어 100% 인터셉트 불가 마법 패스 보장!
            PartOpponentsAlongPassCorridor(startPos, dropSpot, corridorHalfWidth: 5.5f);

            float distToDrop = Vector2.Distance(new Vector2(startPos.x, startPos.z), new Vector2(dropSpot.x, dropSpot.z));
            float flightTime = Mathf.Clamp(distToDrop / 18.5f, 0.78f, 1.30f);
            Vector3 launchVel = ShotCalculator.ComputeDampedBallisticVelocity(ball, startPos, dropSpot, flightTime);

            Vector3 passDir = new Vector3(dropSpot.x - startPos.x, 0f, dropSpot.z - startPos.z).normalized;
            FirstPersonYaw = Quaternion.LookRotation(passDir, Vector3.up).eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
            if (visualRig != null)
                visualRig.TriggerHissatsuSkillMotion(skill, Profile.preferredFoot, 0.88f);

            ball.ReleaseFromOwner(this, 0.35f);
            ball.Rb.linearVelocity = launchVel;
            ball.Rb.angularVelocity = -Vector3.Cross(Vector3.up, passDir) * 24f;

            LastIntendedReceiver = target;
            LastPassOrCrossTime = Time.time;
            target.NotifyIncomingGroundPass(
                this,
                flightTime + 1.45f,
                autoSwitchOnTouch: true,
                isThroughPass: true,
                throughTargetSpot: new Vector3(dropSpot.x, 0f, dropSpot.z));
            target.GrantSkyPassReceiverBoost(1.85f, 1.26f);

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.SpawnRouteOfSkyPassVfx(startPos, dropSpot, ball, Profile.skillThemeColor, flightTime);
            TriggerHissatsuBriefSlowMoAndZoom(passDir, slowScale: 0.25f, slowMoDurRealtime: 0.56f, zoomDurRealtime: 0.96f);
            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.36f, 0.26f);
            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.60f);

            string recName = target.Profile != null ? target.Profile.playerName : "동료";
            OnShotFeedback?.Invoke($"🌌 [{Profile.skillNameKor}!!] 하늘길이 열리며 {recName}에게 마법 킬패스가 배달됩니다!", false);
        }

        private void PartOpponentsAlongPassCorridor(Vector3 startPos, Vector3 endPos, float corridorHalfWidth)
        {
            if (opponents == null) return;
            Vector2 a = new Vector2(startPos.x, startPos.z);
            Vector2 b = new Vector2(endPos.x, endPos.z);
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.1f) return;
            Color col = Profile != null ? Profile.skillThemeColor : new Color(0.35f, 0.88f, 1f);

            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null || opp._stunTimer > 0.35f) continue;
                Vector2 p = new Vector2(opp.transform.position.x, opp.transform.position.z);
                float proj = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                Vector2 closest = a + ab * proj;
                Vector2 diff = p - closest;
                if (diff.magnitude <= corridorHalfWidth)
                {
                    Vector2 side2D = diff.sqrMagnitude > 0.01f ? diff.normalized : new Vector2(-ab.y, ab.x).normalized;
                    Vector3 pushDir = new Vector3(side2D.x, 0f, side2D.y);
                    opp.ApplyHissatsuHitReaction(pushDir * 13.5f, 1.45f, HissatsuHitReactionType.CycloneBlown, col);
                }
            }
        }

        private void ExecuteHissatsuDefenseSkill(PlayerHissatsuType skill)
        {
            Vector3 toBall = ball.transform.position - transform.position;
            toBall.y = 0f;
            float distToBall = toBall.magnitude;
            Vector3 dir = distToBall > 0.05f ? (toBall / distToBall) : transform.forward;

            FirstPersonYaw = Quaternion.LookRotation(dir, Vector3.up).eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.SpawnHissatsuSkillVfx(skill, transform, ball, dir, Profile.skillThemeColor, 3.0f);
            TriggerHissatsuBriefSlowMoAndZoom(dir, slowScale: 0.24f, slowMoDurRealtime: 0.62f, zoomDurRealtime: 1.08f);
            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.75f);

            if (skill == PlayerHissatsuType.KillerSlide)
            {
                // 하키미 '킬러 슬라이드': 초음속 번개 어뢰 슬라이딩 — 실제로 몸이 공·상대에게 닿았을 때만 감전 및 탈취!
                _hissatsuKillerSlideDir = dir;
                _hissatsuKillerSlideTimer = 0.48f;
                _hissatsuKillerSlideTarget = (ball.CurrentOwner != null && ball.CurrentOwner.attackingGoalSign != attackingGoalSign)
                    ? ball.CurrentOwner
                    : null;
                FreezeNearbyOpponents(2.6f, 1.40f, pushOutSpeed: 9.0f, HissatsuHitReactionType.ElectroShock);
                if (visualRig != null)
                    visualRig.TriggerHissatsuSkillMotion(skill, Profile.preferredFoot, 0.62f);
                if (DynamicSoccerCamera.Instance != null)
                {
                    DynamicSoccerCamera.Instance.TriggerBlitzDashFov(0.42f);
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.38f, 0.24f);
                }
                OnShotFeedback?.Invoke($"⚡ [{Profile.skillNameKor}!!] 초음속 낙뢰 어뢰로 볼을 향해 돌진합니다!", false);
                return;
            }

            if (skill == PlayerHissatsuType.TheWall || skill == PlayerHissatsuType.IronWall)
            {
                // 반 다이크 '더 월' / 베켄바우어 '아이언 월':
                // 전방 2.15m에 거대 방벽 소환!
                // - 즉시 탈취는 공이 실제로 방벽 솟아오름 범위(전방 3.6m, 높이 4.5m 이내)에 있을 때만 발동!
                // - 그 외에는 3.15초간 서 있는 실제 방벽 판(폭 10m × 두께 3.5m)에 공이 부딪혔을 때만 차단!
                if (visualRig != null)
                    visualRig.TriggerHissatsuSkillMotion(skill, Profile.preferredFoot, 0.96f);

                _hissatsuWallBarrierTimer = 3.15f;
                _hissatsuWallCenter = transform.position + dir * 2.15f;
                _hissatsuWallForward = dir;
                int hitCount = FreezeNearbyOpponents(5.2f, 1.75f, pushOutSpeed: 15.0f, HissatsuHitReactionType.WallSlamKnockdown);

                bool disrupted = false;
                if (distToBall <= 3.6f && ball.HeightAboveGround <= 4.5f)
                {
                    // 공을 무조건 우리 팀 발로 순간이동시키지 않고 방벽에 부딪혀 물리적으로 튕겨냄!
                    // (우리 팀 선수가 실제로 공에 닿았을 때만 소유권 획득)
                    disrupted = DisruptBallFromHissatsuDefense(dir, HissatsuHitReactionType.WallSlamKnockdown, dir * 7.2f + Vector3.up * 1.6f);
                    if (skill == PlayerHissatsuType.IronWall)
                    {
                        _hissatsuBuffTimer = 2.6f;
                        _hissatsuSpeedMult = 1.32f;
                    }
                    else
                    {
                        _hissatsuBuffTimer = 1.5f;
                        _hissatsuSpeedMult = 1.16f;
                    }
                }
                if (DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.46f, 0.30f);
                if (!disrupted)
                {
                    OnShotFeedback?.Invoke(hitCount > 0
                        ? $"🛡️ [{Profile.skillNameKor}!!] 상대 {hitCount}명을 거대 방벽으로 밀쳐내고 진로를 봉쇄했습니다!"
                        : $"🛡️ [{Profile.skillNameKor}!!] 거대 방벽 전개! 벽에 부딪히는 상대의 돌파·슛을 차단합니다!", false);
                }
                return;
            }

            if (skill == PlayerHissatsuType.SnowAngel)
            {
                // 말디니 '스노우 엔젤':
                // - 얼음 성당 반경(6.5m) 안의 상대는 거대 얼음 블록 속에 동결!
                // - 공은 무조건 우리 팀에게 주지 않고 얼어붙은 상대 발끝에서 루즈볼로 떨어뜨림 -> 우리 팀이 직접 공에 닿았을 때만 소유!
                if (visualRig != null)
                    visualRig.TriggerHissatsuSkillMotion(skill, Profile.preferredFoot, 0.92f);

                int frozenCount = FreezeNearbyOpponents(6.5f, 2.30f, pushOutSpeed: 0.35f, HissatsuHitReactionType.IceFrozenStatue);
                bool disrupted = false;
                if (distToBall <= 6.5f && ball.HeightAboveGround <= 1.85f)
                {
                    disrupted = DisruptBallFromHissatsuDefense(dir, HissatsuHitReactionType.IceFrozenStatue, -dir * 1.4f);
                }
                _hissatsuBuffTimer = 2.0f;
                _hissatsuSpeedMult = 1.26f;
                if (DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.38f, 0.26f);
                if (!disrupted)
                {
                    OnShotFeedback?.Invoke(frozenCount > 0
                        ? $"❄️ [{Profile.skillNameKor}!!] 상대 {frozenCount}명을 얼음 감옥에 가뒀습니다! 다가가 볼을 회수하세요!"
                        : $"❄️ [{Profile.skillNameKor}!!] 절대영도의 얼음 성당을 전개했습니다!", false);
                }
                return;
            }

            if (skill == PlayerHissatsuType.IgniteSteal)
            {
                // 카푸 '이그나이트 스틸':
                // - 화염 폭발 반경(5.4m) 안의 상대를 날려버리고 공을 루즈볼로 튕겨냄!
                // - 무조건 우리 팀 소유가 아니라 폭주 가속으로 달려가 공에 직접 닿았을 때만 우리 팀이 소유!
                if (visualRig != null)
                    visualRig.TriggerHissatsuSkillMotion(skill, Profile.preferredFoot, 0.88f);

                int blastedCount = FreezeNearbyOpponents(5.4f, 1.70f, pushOutSpeed: 14.5f, HissatsuHitReactionType.FlameBlast);
                bool disrupted = false;
                if (distToBall <= 5.4f && ball.HeightAboveGround <= 2.0f)
                {
                    disrupted = DisruptBallFromHissatsuDefense(dir, HissatsuHitReactionType.FlameBlast, -dir * 2.4f + Vector3.up * 1.1f);
                }
                _hissatsuBuffTimer = 3.0f;
                _hissatsuSpeedMult = 1.44f;
                _planarVelocity = dir * ((Profile != null ? Profile.EffectiveTopSpeed : 8.2f) * 1.44f);
                if (DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.44f, 0.28f);
                if (!disrupted)
                {
                    OnShotFeedback?.Invoke(blastedCount > 0
                        ? $"🔥 [{Profile.skillNameKor}!!] 화산 폭발로 상대 {blastedCount}명을 날려버렸습니다! 폭주 가속으로 볼을 낚아채세요!"
                        : $"🔥 [{Profile.skillNameKor}!!] 화염 폭주 가속이 점화되었습니다!", false);
                }
            }
        }

        /// <summary>
        /// 수비 필살기 차단 처리:
        /// 상대 발에서 공을 물리적으로 떼어내거나 튕겨내되, 공을 무조건 우리 팀에게 순간이동시켜 주지 않는다!
        /// 오직 내가 지금 실제 공에 물리적으로 닿아 있을 때(<= 1.05m)만 소유하며, 그 외에는 루즈볼로 굴러가 우리 팀이 직접 닿았을 때 소유!
        /// </summary>
        private bool DisruptBallFromHissatsuDefense(
            Vector3 dir,
            HissatsuHitReactionType reaction,
            Vector3 looseBounceVel)
        {
            if (ball == null || ball.IsHeldByGoalkeeper || ball.IsLockedForCinematic) return false;
            SoccerPlayerController prevOwner = ball.CurrentOwner;
            if (prevOwner != null && prevOwner.attackingGoalSign == attackingGoalSign) return false;

            bool hadOpponentOwner = prevOwner != null;
            Vector3 stealFromPos = hadOpponentOwner ? prevOwner.transform.position : ball.transform.position;
            Color themeCol = Profile != null ? Profile.skillThemeColor : new Color(1f, 0.85f, 0.25f);
            string victimName = (hadOpponentOwner && prevOwner.Profile != null) ? prevOwner.Profile.playerName : null;

            if (hadOpponentOwner)
            {
                Vector3 blowDir = prevOwner.transform.position - transform.position;
                blowDir.y = 0f;
                blowDir = blowDir.sqrMagnitude > 0.04f ? blowDir.normalized : -dir;
                float pushSpd = reaction == HissatsuHitReactionType.IceFrozenStatue ? 0.35f : 15.0f;
                float stunDur = reaction == HissatsuHitReactionType.IceFrozenStatue ? 2.30f : 1.75f;
                if (prevOwner._stunTimer < 0.35f)
                    prevOwner.ApplyHissatsuHitReaction(blowDir * pushSpd, stunDur, reaction, themeCol);
                ball.ReleaseFromOwner(prevOwner, 1.25f);
            }

            float myPlanarDistToBall = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));
            bool physicallyTouchingBallNow = myPlanarDistToBall <= 1.05f && ball.HeightAboveGround <= 1.15f;

            if (physicallyTouchingBallNow)
            {
                // 실제로 내 발이 공에 닿아 있는 초근접 상태에서만 소유권 획득!
                ball.SetOwner(this);
                SyncOwnedBallPosition(0f, snapImmediate: true);
            }
            else
            {
                // 아직 공에 닿지 않았으면 절대 강제 소유하지 않고 물리적 루즈볼로 튕겨냄!
                ball.NotifyExternalTeamTouch(attackingGoalSign);
                if (ball.Rb != null && !ball.Rb.isKinematic)
                    ball.Rb.linearVelocity = looseBounceVel;
            }

            if (ImpactVfxManager.Instance != null)
                ImpactVfxManager.Instance.SpawnBallStealImpactVfx(stealFromPos, ball.transform.position, themeCol);
            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.44f, 0.26f);
            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.65f);

            string skillName = Profile != null ? Profile.skillNameKor : "필살 수비";
            if (physicallyTouchingBallNow)
            {
                if (!string.IsNullOrEmpty(victimName))
                    OnShotFeedback?.Invoke($"💥 [{skillName} 완벽 탈취!!] {victimName}을(를) 제압하고 공을 직접 빼앗았습니다!", false);
                else
                    OnShotFeedback?.Invoke($"💥 [{skillName} 차단 성공!!] 공을 직접 가로챘습니다!", false);
            }
            else
            {
                if (!string.IsNullOrEmpty(victimName))
                    OnShotFeedback?.Invoke($"💥 [{skillName} 돌파 차단!!] {victimName}의 공을 튕겨냈습니다! 루즈볼을 잡으세요!", false);
                else
                    OnShotFeedback?.Invoke($"💥 [{skillName} 철벽 반사!!] 공이 튕겨 나갔습니다! 달려가 볼을 회수하세요!", false);
            }
            return true;
        }

        private void CheckActiveHissatsuWallBarrier()
        {
            if (ball == null || ball.IsHeldByGoalkeeper || ball.IsLockedForCinematic) return;
            if (ball.CurrentOwner != null && ball.CurrentOwner.attackingGoalSign == attackingGoalSign) return;

            // 실제 3D 거대 방벽의 방향성 박스(두께 ±1.75m × 좌우 반폭 5.0m × 높이 5.5m)에 공이 진짜 부딪혔을 때만 차단!
            Vector3 wallFwd = _hissatsuWallForward.sqrMagnitude > 0.01f ? _hissatsuWallForward.normalized : Vector3.right;
            Vector3 wallRight = Vector3.Cross(Vector3.up, wallFwd).normalized;
            Vector3 rel = ball.transform.position - _hissatsuWallCenter;
            rel.y = 0f;
            float depthDist = Mathf.Abs(Vector3.Dot(rel, wallFwd));
            float lateralDist = Mathf.Abs(Vector3.Dot(rel, wallRight));

            if (depthDist <= 1.75f && lateralDist <= 5.0f && ball.HeightAboveGround <= 5.5f)
            {
                _hissatsuWallBarrierTimer = 0f;
                Vector3 clearDir = wallFwd;
                Color themeCol = Profile != null ? Profile.skillThemeColor : new Color(1f, 0.85f, 0.25f);

                // 방벽 바로 앞(4.5m 이내)의 공격수들만 벽 충돌 넉다운!
                if (opponents != null)
                {
                    for (int i = 0; i < opponents.Count; i++)
                    {
                        SoccerPlayerController opp = opponents[i];
                        if (opp == null || opp._stunTimer > 0.35f) continue;
                        Vector3 dVec = opp.transform.position - _hissatsuWallCenter;
                        dVec.y = 0f;
                        if (dVec.magnitude <= 4.5f)
                            opp.ApplyHissatsuHitReaction(wallFwd * 15.5f, 1.75f, HissatsuHitReactionType.WallSlamKnockdown, themeCol);
                    }
                }

                // 방벽에 맞은 공은 무조건 우리 팀에게 가지 않고 앞쪽으로 물리적으로 튕겨남! (우리 팀이 직접 닿았을 때만 소유)
                DisruptBallFromHissatsuDefense(clearDir, HissatsuHitReactionType.WallSlamKnockdown, wallFwd * 9.5f + Vector3.up * 2.2f);

                if (ImpactVfxManager.Instance != null && Profile != null)
                    ImpactVfxManager.Instance.TriggerShotImpactVfx(_hissatsuWallCenter + Vector3.up * 1.5f, ball, clearDir, ImpactVfxType.GoldenLightning, isAcrobatic: true);
                if (DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.46f, 0.28f);
            }
        }

        private void UpdateActiveKillerSlide(float dt)
        {
            _hissatsuKillerSlideTimer -= dt;

            if (ball != null)
            {
                Vector3 targetPt = (_hissatsuKillerSlideTarget != null && ball.CurrentOwner == _hissatsuKillerSlideTarget)
                    ? _hissatsuKillerSlideTarget.transform.position
                    : ball.transform.position;
                Vector3 toTarget = targetPt - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.04f)
                {
                    _hissatsuKillerSlideDir = Vector3.Slerp(_hissatsuKillerSlideDir, toTarget.normalized, dt * 14f).normalized;
                    FirstPersonYaw = Quaternion.LookRotation(_hissatsuKillerSlideDir, Vector3.up).eulerAngles.y;
                    transform.rotation = Quaternion.Euler(0f, FirstPersonYaw, 0f);
                }
            }

            _planarVelocity = _hissatsuKillerSlideDir * 24.5f;
            MovePlanarWithBounds(_planarVelocity * dt);
            // 슬라이딩 몸통이 실제로 스쳐 지나가는 근접 상대(2.35m 이내)만 감전!
            FreezeNearbyOpponents(2.35f, 1.45f, pushOutSpeed: 9.5f, HissatsuHitReactionType.ElectroShock);
            if (visualRig != null)
                visualRig.UpdateProceduralAnimation(_planarVelocity, true, dt);

            if (ball != null && !ball.IsHeldByGoalkeeper && !ball.IsLockedForCinematic)
            {
                float d = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(ball.transform.position.x, ball.transform.position.z));
                // 슬라이딩으로 실제로 내 몸/발이 공에 물리적으로 닿았을 때(1.05m 이내, 높이 1.15m 이하)만 탈취!
                if (d <= 1.05f && ball.HeightAboveGround <= 1.15f)
                {
                    DisruptBallFromHissatsuDefense(_hissatsuKillerSlideDir, HissatsuHitReactionType.ElectroShock, _hissatsuKillerSlideDir * 4.5f);
                    _hissatsuKillerSlideTimer = 0f;
                    _hissatsuBuffTimer = 1.6f;
                    _hissatsuSpeedMult = 1.32f;
                }
            }
        }

        private int FreezeNearbyOpponents(
            float radius,
            float freezeDuration,
            float pushOutSpeed,
            HissatsuHitReactionType reaction = HissatsuHitReactionType.WallSlamKnockdown)
        {
            if (opponents == null) return 0;
            int hitCount = 0;
            Color themeCol = Profile != null ? Profile.skillThemeColor : new Color(1f, 0.85f, 0.25f);
            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null || opp._stunTimer > 0.35f) continue;
                Vector3 diff = opp.transform.position - transform.position;
                diff.y = 0f;
                float d = diff.magnitude;
                if (d <= radius)
                {
                    Vector3 outDir = d > 0.05f ? (diff / d) : transform.forward;
                    opp.ApplyHissatsuHitReaction(outDir * pushOutSpeed, freezeDuration, reaction, themeCol);
                    hitCount++;
                }
            }
            return hitCount;
        }

        #endregion

        public void NotifyIncomingGroundPass(
            SoccerPlayerController sender,
            float assistDuration,
            bool autoSwitchOnTouch = false,
            bool isThroughPass = false,
            Vector3 throughTargetSpot = default)
        {
            _incomingPassSender = sender;
            _incomingPassAssistTimer = Mathf.Clamp(assistDuration, 0.35f, 2.65f);
            _autoSwitchToMeOnTouch = autoSwitchOnTouch;
            _incomingPassIsThrough = isThroughPass;
            _incomingThroughTargetSpot = throughTargetSpot;
        }

        public void ExecuteGroundPass(
            SoccerPlayerController receiver,
            bool isThroughPass = false,
            bool isDriven = false,
            bool isOneTwo = false,
            float passCharge01 = -1f,
            Vector3? explicitAimDir = null)
        {
            if (ball == null) return;

            Vector3 aimDirPlanar = explicitAimDir.HasValue
                ? explicitAimDir.Value
                : (isAI ? transform.forward : GetFirstPersonAimDirection());
            aimDirPlanar.y = 0f;
            if (aimDirPlanar.sqrMagnitude < 0.001f)
                aimDirPlanar = Vector3.right * attackingGoalSign;
            aimDirPlanar.Normalize();

            bool hasManualCharge = !isAI && passCharge01 >= 0f;
            float effCharge = passCharge01 >= 0f ? Mathf.Clamp01(passCharge01) : 0.46f;

            if ((receiver == null || receiver == this) && !explicitAimDir.HasValue)
                receiver = FindBestPassTarget(aimDirPlanar, preferForward: true, powerCharge01: passCharge01, isThroughPass: isThroughPass);

            _passCooldown = 0.34f;
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            _secondManPressActive = false;
            _secondManPressTarget = null;
            IsShieldingBall = false;
            IsJockeying = false;
            IsContainingOpponent = false;
            _fakeShotBurstTimer = 0f;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _dragDuration = 0f;

            Vector3 startBallPos = new Vector3(ball.transform.position.x, SoccerBall.BallRadius, ball.transform.position.z);
            ball.transform.position = startBallPos;

            float passStat01 = Profile != null ? Mathf.InverseLerp(45f, 99f, Profile.passing) : 0.65f;

            // 조준 방향에 필드 동료가 없을 때: 우리 골키퍼 방향으로 백패스한 경우 골키퍼 발밑 안전 지점으로 정확히 연결!
            if (receiver == null || receiver == this)
            {
                Vector3 kickDir = aimDirPlanar;
                float freeDist = Mathf.Lerp(12.0f, 54.0f, effCharge);
                float extraFreeDrag = freeDist > 26.0f ? (freeDist - 26.0f) * 0.34f : 0f;
                float freeSpeed = Mathf.Clamp(9.0f + freeDist * 0.96f + extraFreeDrag + (isDriven ? 7.2f : 0f), 16.5f, isDriven ? 50.0f : 44.0f);
                bool isBackpassToOwnGk = false;

                if (ownGoalkeeper != null && aimDirPlanar.x * attackingGoalSign < -0.25f)
                {
                    Vector3 gkSafeSpot = ownGoalkeeper.transform.position + new Vector3(attackingGoalSign * 0.75f, 0f, 0f);
                    gkSafeSpot.x = attackingGoalSign > 0
                        ? Mathf.Max(gkSafeSpot.x, -ShotCalculator.PitchHalfLength + 2.4f)
                        : Mathf.Min(gkSafeSpot.x, ShotCalculator.PitchHalfLength - 2.4f);
                    Vector3 toGk = gkSafeSpot - startBallPos;
                    toGk.y = 0f;
                    float distToGk = toGk.magnitude;
                    if (distToGk >= 2.0f && distToGk <= 48.0f)
                    {
                        Vector3 dirToGk = toGk / distToGk;
                        if (Vector3.Dot(aimDirPlanar, dirToGk) >= 0.72f)
                        {
                            // 골키퍼 발앞으로 안정적으로 굴러가는 백패스 (골문으로 빗나가 자책골 방지!)
                            kickDir = dirToGk;
                            freeSpeed = Mathf.Clamp(8.2f + distToGk * 0.62f, 10.5f, 19.5f);
                            isBackpassToOwnGk = true;
                        }
                    }
                }

                PreferredFoot fFoot = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;
                if (visualRig != null)
                    visualRig.TriggerNormalKick(fFoot, false);
                ball.ReleaseFromOwner(this, 0.34f);
                ball.Rb.linearVelocity = kickDir * freeSpeed + Vector3.up * (!isBackpassToOwnGk && freeDist > 30f ? 0.45f : 0.02f);
                ball.Rb.angularVelocity = Vector3.Cross(Vector3.up, kickDir) * Mathf.Lerp(14f, 26f, effCharge);
                OnOpenPlayPassOrKickReleased?.Invoke(this, startBallPos);
                return;
            }

            LastIntendedReceiver = receiver;
            LastPassOrCrossTime = Time.time;

            Vector3 toReceiver = receiver.transform.position - startBallPos;
            toReceiver.y = 0f;
            float distToReceiver = toReceiver.magnitude;

            Vector3 targetSpot;
            float passSpeed;
            float estTime;
            bool isOverhitPass = false;
            bool isUnderhitPass = false;

            // 피파 온라인식 게이지 비거리 & 안정적인 땅볼 패스 속도 계산:
            // 세기를 동료 거리에 잘 맞춰야 정확히 도착하며, 너무 약하면 중간에 서고 너무 세면 동료를 지나쳐 다른 곳으로 날아감!
            float gaugeReachDist = Mathf.Lerp(12.0f, 54.0f, effCharge);
            float extraGaugeDrag = gaugeReachDist > 26.0f ? (gaugeReachDist - 26.0f) * 0.34f : 0f;
            float rawGaugeSpeed = 9.0f + gaugeReachDist * 0.96f + extraGaugeDrag + (isDriven ? 7.2f : 0f);

            if (isThroughPass)
            {
                // [W] 스루패스 / [Z+W] 강한 침투 스루패스:
                // 우리 팀 선수가 앞으로 뛰어가며 받아낼 '우리 팀 앞 공간'을 겨냥하되, 게이지 세기를 잘 맞춰야 정확히 떨어짐!
                Vector3 attackFwd = new Vector3(attackingGoalSign, 0f, 0f);
                Vector3 recVel = new Vector3(receiver.PlanarVelocity.x, 0f, receiver.PlanarVelocity.z);
                Vector3 runDir;
                if (recVel.sqrMagnitude > 0.85f && Vector3.Dot(recVel.normalized, attackFwd) > -0.10f)
                {
                    runDir = Vector3.Slerp(attackFwd, recVel.normalized, 0.58f).normalized;
                }
                else
                {
                    Vector3 aimForwardBlend = Vector3.Dot(aimDirPlanar, attackFwd) > 0.10f
                        ? Vector3.Slerp(attackFwd, aimDirPlanar, 0.32f).normalized
                        : attackFwd;
                    runDir = aimForwardBlend;
                }

                float roomToGoalLine = Mathf.Max(0f, (ShotCalculator.PitchHalfLength - 4.4f) - receiver.transform.position.x * attackingGoalSign);
                float minLead = isDriven ? 5.6f : 4.2f;
                float maxLead = isDriven ? 19.2f : 16.8f;
                float desiredLead = hasManualCharge
                    ? Mathf.Lerp(minLead, maxLead, effCharge)
                    : Mathf.Clamp(6.5f + distToReceiver * (isDriven ? 0.28f : 0.22f), minLead, maxLead * 0.82f);
                float safeLead = Mathf.Min(desiredLead, Mathf.Max(2.8f, roomToGoalLine));

                targetSpot = receiver.transform.position + runDir * safeLead;
                targetSpot.x = Mathf.Clamp(targetSpot.x, -ShotCalculator.PitchHalfLength + 3.6f, ShotCalculator.PitchHalfLength - 3.6f);
                targetSpot.z = Mathf.Clamp(targetSpot.z, -ShotCalculator.PitchHalfWidth + 2.4f, ShotCalculator.PitchHalfWidth - 2.4f);
                targetSpot.y = 0f;

                float totalPassDist = Vector2.Distance(
                    new Vector2(startBallPos.x, startBallPos.z),
                    new Vector2(targetSpot.x, targetSpot.z));

                float arrivalSpeed = Mathf.Lerp(7.8f, 13.8f, effCharge) + (isDriven ? 5.2f : 0f) + passStat01 * 1.6f;
                float extraLongDragComp = totalPassDist > 26.0f ? (totalPassDist - 26.0f) * 0.34f : 0f;
                float exactTargetSpeed = arrivalSpeed + totalPassDist * 0.92f + extraLongDragComp;

                if (hasManualCharge)
                {
                    float distErr = gaugeReachDist - totalPassDist;
                    if (Mathf.Abs(distErr) <= 20.5f)
                    {
                        passSpeed = Mathf.Lerp(rawGaugeSpeed, exactTargetSpeed, 0.94f);
                    }
                    else if (distErr < -20.5f)
                    {
                        // 너무 약하게 누름 -> 중간에 힘 빠져 멈춤
                        isUnderhitPass = true;
                        passSpeed = rawGaugeSpeed;
                    }
                    else
                    {
                        // 너무 세게 누름 -> 우리 팀 앞 공간을 지나쳐 훅 날아감!
                        isOverhitPass = true;
                        passSpeed = rawGaugeSpeed * 1.05f;
                    }
                }
                else
                {
                    passSpeed = exactTargetSpeed;
                }

                passSpeed = Mathf.Clamp(passSpeed, 16.0f, isDriven ? 48.0f : 42.5f);
                estTime = Mathf.Clamp(totalPassDist / Mathf.Max(12.5f, passSpeed * 0.72f), 0.16f, 1.75f);
            }
            else
            {
                // [S] 일반 땅볼 패스 / [Z+S] 강한 땅볼 패스:
                // 경쾌하면서도 컨트롤하기 좋은 현실적인 땅볼 패스 속도!
                float arrivalSpeed = hasManualCharge
                    ? (Mathf.Lerp(10.0f, 18.0f, effCharge) + (isDriven ? 6.8f : 0f) + passStat01 * 1.8f)
                    : (12.6f + (isDriven ? 6.8f : 0f) + passStat01 * 2.2f);
                float extraLongDragComp = distToReceiver > 26.0f ? (distToReceiver - 26.0f) * 0.35f : 0f;
                float exactTargetSpeed = arrivalSpeed + distToReceiver * 0.92f + extraLongDragComp;

                if (hasManualCharge)
                {
                    float distErr = gaugeReachDist - distToReceiver;
                    if (Mathf.Abs(distErr) <= 20.5f)
                    {
                        // 세기를 적당히 맞춤 -> 피파 온라인처럼 정확하게 동료 발밑 배달!
                        passSpeed = Mathf.Lerp(rawGaugeSpeed, exactTargetSpeed, 0.94f);
                    }
                    else if (distErr < -20.5f)
                    {
                        // 먼 동료에게 너무 짧게 누름 -> 중간에서 힘이 빠져 멈춤!
                        isUnderhitPass = true;
                        passSpeed = rawGaugeSpeed;
                    }
                    else
                    {
                        // 가까운 동료에게 너무 세게(풀게이지 등) 참 -> 과파워로 동료를 지나쳐 다른 곳으로 날아감!
                        isOverhitPass = true;
                        passSpeed = rawGaugeSpeed * 1.06f;
                    }
                }
                else
                {
                    passSpeed = exactTargetSpeed;
                }

                passSpeed = Mathf.Clamp(passSpeed, 17.0f, isDriven ? 50.0f : 44.5f);
                estTime = Mathf.Clamp(distToReceiver / Mathf.Max(13.5f, passSpeed * 0.76f), 0.10f, 1.25f);

                // 이동 중인 동료의 발 앞으로 자연스럽게 떨어지도록 스트라이드 리드 보정 강화!
                Vector3 receiverVel = new Vector3(receiver.PlanarVelocity.x, 0f, receiver.PlanarVelocity.z);
                Vector3 leadOffset = Vector3.ClampMagnitude(receiverVel * (estTime * 0.42f), 2.15f);
                targetSpot = receiver.transform.position + leadOffset;
                targetSpot.x = Mathf.Clamp(targetSpot.x, -ShotCalculator.PitchHalfLength + 2.5f, ShotCalculator.PitchHalfLength - 2.5f);
                targetSpot.z = Mathf.Clamp(targetSpot.z, -ShotCalculator.PitchHalfWidth + 2.0f, ShotCalculator.PitchHalfWidth - 2.0f);
                targetSpot.y = 0f;
            }

            Vector3 targetDir = targetSpot - startBallPos;
            targetDir.y = 0f;
            if (targetDir.sqrMagnitude < 0.01f)
                targetDir = toReceiver.sqrMagnitude > 0.01f ? toReceiver.normalized : transform.forward;
            else
                targetDir.Normalize();

            Vector3 passDir = targetDir;
            bool isOffAngleMiss = false;
            if (hasManualCharge)
            {
                // FC 온라인 세미-어시스트 방향 보정 (8방향 키보드 기준 ±53° 안쪽은 정밀하게 동료 스트라이드로 보정!):
                float aimAlign = Vector3.Dot(aimDirPlanar, targetDir);
                float assistWeight = Mathf.Lerp(0.90f, 1.00f, Mathf.InverseLerp(0.60f, 0.84f, aimAlign));
                if (isOverhitPass) assistWeight *= 0.60f;
                if (aimAlign < 0.60f) isOffAngleMiss = true;
                passDir = Vector3.Slerp(aimDirPlanar, targetDir, assistWeight).normalized;
            }

            if (isAI)
                transform.rotation = Quaternion.LookRotation(passDir, Vector3.up);

            PreferredFoot foot = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;
            if (visualRig != null)
                visualRig.TriggerNormalKick(foot, false);

            ball.ReleaseFromOwner(this, 0.34f);
            float effectiveDist = isOverhitPass ? gaugeReachDist : Vector2.Distance(new Vector2(startBallPos.x, startBallPos.z), new Vector2(targetSpot.x, targetSpot.z));
            float liftY = isDriven ? 0.01f : (effectiveDist > 32f ? Mathf.Lerp(0.24f, 0.95f, Mathf.InverseLerp(32f, 54f, effectiveDist)) : 0.02f);
            ball.Rb.linearVelocity = passDir * passSpeed + Vector3.up * liftY;
            ball.Rb.angularVelocity = Vector3.Cross(Vector3.up, passDir) * (isDriven ? 26f : Mathf.Lerp(14f, 24f, effCharge));
            OnOpenPlayPassOrKickReleased?.Invoke(this, startBallPos);

            // FIFA [Q+S] 2대1 패스(주고 뛰기): 패스를 내준 본인이 즉시 전방 빈 공간으로 전력 침투!
            if (isOneTwo)
            {
                float advance = (Profile != null && Profile.positionLine == PositionLine.Midfielder) ? 21.5f : 18.5f;
                float runX = Mathf.Clamp(
                    transform.position.x * attackingGoalSign + advance,
                    -ShotCalculator.PitchHalfLength + 10f,
                    ShotCalculator.PitchHalfLength - 3.2f) * attackingGoalSign;
                float runZ = Mathf.Clamp(transform.position.z * 0.85f, -ShotCalculator.PitchHalfWidth + 4.5f, ShotCalculator.PitchHalfWidth - 4.5f);
                CommandInfiltrateRun(new Vector3(runX, 0f, runZ), 4.2f);
            }

            // 과파워·약파워·각도 미스 패스는 동료에게 자석처럼 달라붙거나 강제 수신 알림을 보내지 않고 순수 물리 궤적으로 흘러감!
            if (!isOverhitPass && !isOffAngleMiss)
            {
                bool switchWhenBallTouchesReceiver = !isAI && receiver.attackingGoalSign == attackingGoalSign;
                float assistDur = isUnderhitPass ? 0.45f : (estTime + (isThroughPass ? 1.45f : 0.72f));
                receiver.NotifyIncomingGroundPass(
                    this,
                    assistDur,
                    autoSwitchOnTouch: switchWhenBallTouchesReceiver,
                    isThroughPass: isThroughPass,
                    throughTargetSpot: targetSpot);
            }
        }

        /// <summary>
        /// FIFA [Q+W] 로빙 스루패스: 길게 누를수록 더 멀리 수비수 머리 위를 포물선으로 넘겨 우리 팀 앞 침투 공간(+5.5m~+18.0m)에 떨어뜨림!
        /// </summary>
        public void ExecuteLobbedThroughPass(SoccerPlayerController receiver, float passCharge01 = -1f, Vector3? explicitAimDir = null)
        {
            if (ball == null) return;

            bool hasManualCharge = !isAI && passCharge01 >= 0f;
            float effCharge = passCharge01 >= 0f ? Mathf.Clamp01(passCharge01) : 0.52f;

            Vector3 aimDirPlanar = explicitAimDir.HasValue
                ? explicitAimDir.Value
                : (isAI ? transform.forward : GetFirstPersonAimDirection());
            aimDirPlanar.y = 0f;
            if (aimDirPlanar.sqrMagnitude < 0.001f)
                aimDirPlanar = Vector3.right * attackingGoalSign;
            aimDirPlanar.Normalize();

            if ((receiver == null || receiver == this) && !explicitAimDir.HasValue)
                receiver = FindBestPassTarget(aimDirPlanar, preferForward: true, powerCharge01: passCharge01, isThroughPass: true);

            // 조준 방향에 동료가 없어도 빈 공간으로 로빙 스루패스 발사!
            if (receiver == null || receiver == this)
            {
                Vector3 freeStart = new Vector3(ball.transform.position.x, Mathf.Max(ball.transform.position.y, SoccerBall.BallRadius), ball.transform.position.z);
                float freeDist = Mathf.Lerp(18.0f, 48.0f, effCharge);
                Vector3 freeDrop = freeStart + aimDirPlanar * freeDist;
                freeDrop.y = 0.45f;
                float freeFlight = Mathf.Clamp(freeDist / Mathf.Lerp(19.0f, 24.0f, effCharge), 0.72f, 1.38f);
                Vector3 freeVel = ShotCalculator.ComputeDampedBallisticVelocity(ball, freeStart, freeDrop, freeFlight);
                float maxFreeSpd = Mathf.Lerp(29.5f, 36.5f, effCharge);
                if (freeVel.magnitude > maxFreeSpd) freeVel = freeVel.normalized * maxFreeSpd;
                PreferredFoot pfFree = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;
                if (visualRig != null) visualRig.TriggerNormalKick(pfFree, finesse: true);
                _passCooldown = 0.46f;
                ResetPassChargeState();
                ball.ReleaseFromOwner(this, 0.36f);
                ball.Rb.linearVelocity = freeVel;
                ball.Rb.angularVelocity = Vector3.Cross(Vector3.up, freeVel.normalized) * 18f;
                OnOpenPlayPassOrKickReleased?.Invoke(this, freeStart);
                return;
            }

            _passCooldown = 0.46f;
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;

            LastIntendedReceiver = receiver;
            LastPassOrCrossTime = Time.time;

            Vector3 startPos = new Vector3(ball.transform.position.x, Mathf.Max(ball.transform.position.y, SoccerBall.BallRadius), ball.transform.position.z);
            Vector3 attackFwd = new Vector3(attackingGoalSign, 0f, 0f);
            Vector3 recVel = new Vector3(receiver.PlanarVelocity.x, 0f, receiver.PlanarVelocity.z);
            Vector3 runDir = (recVel.sqrMagnitude > 0.85f && Vector3.Dot(recVel.normalized, attackFwd) > -0.10f)
                ? Vector3.Slerp(attackFwd, recVel.normalized, 0.55f).normalized
                : (Vector3.Dot(aimDirPlanar, attackFwd) > 0.10f ? Vector3.Slerp(attackFwd, aimDirPlanar, 0.30f).normalized : attackFwd);

            float distToReceiver = Vector2.Distance(
                new Vector2(startPos.x, startPos.z),
                new Vector2(receiver.transform.position.x, receiver.transform.position.z));
            float roomToGoalLine = Mathf.Max(0f, (ShotCalculator.PitchHalfLength - 4.4f) - receiver.transform.position.x * attackingGoalSign);
            float desiredLead = hasManualCharge
                ? Mathf.Lerp(5.5f, 18.0f, effCharge)
                : Mathf.Clamp(8.5f + distToReceiver * 0.25f, 8.5f, 14.5f);
            float safeLead = Mathf.Min(desiredLead, Mathf.Max(3.2f, roomToGoalLine));

            Vector3 dropSpot = receiver.transform.position + runDir * safeLead;
            dropSpot.x = Mathf.Clamp(dropSpot.x, -ShotCalculator.PitchHalfLength + 3.8f, ShotCalculator.PitchHalfLength - 3.8f);
            dropSpot.z = Mathf.Clamp(dropSpot.z, -ShotCalculator.PitchHalfWidth + 2.8f, ShotCalculator.PitchHalfWidth - 2.8f);
            dropSpot.y = 0.45f;

            float totalDist = Vector2.Distance(new Vector2(startPos.x, startPos.z), new Vector2(dropSpot.x, dropSpot.z));
            // 수비 라인 머리 위로 부드럽고 읽기 좋은 포물선(체공 0.72~1.38초)을 그린 뒤 동료 발앞 공간에 낙하!
            float flightTime = Mathf.Clamp(totalDist / Mathf.Lerp(19.0f, 24.0f, effCharge), 0.72f, 1.38f);
            Vector3 launchVel = ShotCalculator.ComputeDampedBallisticVelocity(ball, startPos, dropSpot, flightTime);
            float maxLobSpeed = Mathf.Lerp(29.5f, 36.5f, effCharge);
            if (launchVel.magnitude > maxLobSpeed)
                launchVel = launchVel.normalized * maxLobSpeed;

            PreferredFoot foot = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;
            if (visualRig != null)
                visualRig.TriggerNormalKick(foot, finesse: true);

            ball.ReleaseFromOwner(this, 0.36f);
            ball.Rb.linearVelocity = launchVel;
            ball.Rb.angularVelocity = -Vector3.Cross(Vector3.up, new Vector3(launchVel.x, 0f, launchVel.z).normalized) * 20f;
            OnOpenPlayPassOrKickReleased?.Invoke(this, startPos);

            bool switchWhenBallTouchesReceiver = !isAI && receiver.attackingGoalSign == attackingGoalSign;
            receiver.NotifyIncomingGroundPass(
                this,
                flightTime + 1.55f,
                autoSwitchOnTouch: switchWhenBallTouchesReceiver,
                isThroughPass: true,
                throughTargetSpot: new Vector3(dropSpot.x, 0f, dropSpot.z));
        }

        /// <summary>
        /// 동료의 크로스가 올라왔을 때 AI 선수가 물리 이동으로 박스 안 낙하지점으로 전력 침투하여 실제 점프 헤딩/오버헤드킥을 연결하도록 지시!
        /// </summary>
        public void NotifyIncomingCross(Vector3 landingSpot, float flightDuration)
        {
            if (!isAI) return; // 인간 플레이어는 강제 위치 이동 없이 직접 자유롭게 뛰어가 헤딩/오버헤드킥 처리!
            _hasIncomingCross = true;
            _incomingCrossSpot = new Vector3(landingSpot.x, 0f, landingSpot.z);
            _incomingCrossTimer = flightDuration + 0.65f;
        }

        public void ExecuteOpenPlayCross(
            SoccerPlayerController receiver = null,
            bool forceBoxCross = false,
            bool isLowDrivenCross = false,
            bool isEarlyCross = false,
            float passCharge01 = -1f,
            Vector3? explicitAimDir = null)
        {
            if (ball == null) return;

            float atkSign = attackingGoalSign;
            bool hasManualCharge = !isAI && passCharge01 >= 0f;
            float effCharge = passCharge01 >= 0f ? Mathf.Clamp01(passCharge01) : 0.55f;
            Vector3 manualAimPlanar = explicitAimDir.HasValue
                ? new Vector3(explicitAimDir.Value.x, 0f, explicitAimDir.Value.z)
                : Vector3.zero;
            if (manualAimPlanar.sqrMagnitude > 0.001f) manualAimPlanar.Normalize();

            // 패스/크로스 키(우클릭)를 잘못 눌렀거나 크로스 지역 밖(자기 진영/미드필드) 또는 근거리 동료를 조준하고 누른 경우:
            // 공이 등 뒤나 엉뚱한 허공 궤적으로 날아가지 않도록 정밀 땅볼 패스(& 자동 선수 전환)로 스마트 처리!
            if (!isAI && !forceBoxCross)
            {
                bool inAttackingCrossZone = (transform.position.x * atkSign) >= 12.0f;
                if (receiver != null && receiver != this)
                {
                    float distToAimedMate = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(receiver.transform.position.x, receiver.transform.position.z));
                    bool mateInPenaltyBox = (receiver.transform.position.x * atkSign) >= (ShotCalculator.PitchHalfLength - 18.5f);
                    if (!inAttackingCrossZone || !mateInPenaltyBox || distToAimedMate < 16.0f)
                    {
                        string rName = receiver.Profile != null ? receiver.Profile.playerName : "동료 선수";
                        ExecuteGroundPass(receiver, isThroughPass: IsSprintingNow);
                        OnShotFeedback?.Invoke($"🎯 [패스] {rName} 선수에게 패스! (볼이 발에 닿는 순간 전환)", false);
                        return;
                    }
                }
                else if (!inAttackingCrossZone)
                {
                    SoccerPlayerController bestPassMate = FindBestPassTarget(GetFirstPersonAimDirection(), preferForward: true);
                    if (bestPassMate != null)
                    {
                        string rName = bestPassMate.Profile != null ? bestPassMate.Profile.playerName : "동료 선수";
                        ExecuteGroundPass(bestPassMate, isThroughPass: IsSprintingNow);
                        OnShotFeedback?.Invoke($"🎯 [패스] {rName} 선수에게 패스! (볼이 발에 닿는 순간 전환)", false);
                        return;
                    }
                }
            }

            _passCooldown = 0.50f;
            _isChargingShot = false;
            _shotCharge01 = 0f;
            ResetPassChargeState();
            _chipShotRequested = false;
            _lowDrivenRequested = false;
            _finesseShotRequested = false;
            _pendingDrivenShotTimer = 0f;
            _defenseSpaceHoldTimer = 0f;
            _defenseSpaceUsedAsBarge = false;
            _offenseCHoldTimer = 0f;
            _offenseCUsedAsHold = false;
            _secondManPressActive = false;
            _secondManPressTarget = null;
            IsShieldingBall = false;
            IsJockeying = false;
            IsContainingOpponent = false;
            _fakeShotBurstTimer = 0f;
            _isDraggingCurveShot = false;
            _dragCursorOffset = Vector2.zero;
            _peakSwipeVelX = 0f;
            _circularSpinMomentum = 0f;
            _dragDuration = 0f;

            Vector3 goalCenter = new Vector3(atkSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            Vector3 boxCenter = new Vector3(goalCenter.x - atkSign * 10.5f, 0f, 0f);
            Vector3 toBoxDir = boxCenter - transform.position;
            toBoxDir.y = 0f;
            if (toBoxDir.sqrMagnitude > 0.01f) toBoxDir.Normalize();
            else toBoxDir = Vector3.right * atkSign;

            // 인간 플레이어가 [A] 로빙패스/크로스를 동료도 없고 박스 방향도 아닌 엉뚱한 방향으로 입력한 경우:
            // 절대 반대편 공격수에게 자석 배달하지 않고 실제 입력 방향 그대로 빈 공간으로 로빙 킥(패스 미스)!
            bool humanAimedIntoEmptySpace = !isAI && hasManualCharge && receiver == null && manualAimPlanar.sqrMagnitude > 0.5f &&
                Vector3.Dot(manualAimPlanar, toBoxDir) < 0.52f;

            if (humanAimedIntoEmptySpace)
            {
                Vector3 missStart = new Vector3(ball.transform.position.x, Mathf.Max(ball.transform.position.y, SoccerBall.BallRadius), ball.transform.position.z);
                float missDist = Mathf.Lerp(14.0f, 44.0f, effCharge);
                Vector3 missDrop = missStart + manualAimPlanar * missDist;
                missDrop.y = isLowDrivenCross ? 0.52f : 0.85f;
                float missFlight = isLowDrivenCross
                    ? Mathf.Clamp(missDist / 28.0f, 0.36f, 0.90f)
                    : Mathf.Clamp(missDist / Mathf.Lerp(18.5f, 23.0f, effCharge), 0.72f, 1.65f);
                Vector3 missVel = ShotCalculator.ComputeDampedBallisticVelocity(ball, missStart, missDrop, missFlight);
                float maxMissSpd = isLowDrivenCross ? 35.0f : Mathf.Lerp(26.0f, 34.0f, effCharge);
                if (missVel.magnitude > maxMissSpd) missVel = missVel.normalized * maxMissSpd;

                PreferredFoot missFoot = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;
                if (visualRig != null)
                    visualRig.TriggerNormalKick(missFoot, finesse: true);

                ball.ReleaseFromOwner(this, 0.36f);
                ball.Rb.linearVelocity = missVel;
                ball.Rb.angularVelocity = Vector3.Cross(Vector3.up, missVel.normalized) * 20f;
                return;
            }

            // 타겟 동료를 아직 안 골랐으면 가장 전방 박스 침투에 유리한 동료 선정 (박스 방향 조준 / 코너킥 / AI)
            if (receiver == null && teammates != null && teammates.Count > 0)
            {
                float bestScore = -999f;
                for (int i = 0; i < teammates.Count; i++)
                {
                    SoccerPlayerController mate = teammates[i];
                    if (mate == null || mate == this) continue;
                    float forwardX = mate.transform.position.x * atkSign;
                    float distToBox = Vector2.Distance(
                        new Vector2(mate.transform.position.x, mate.transform.position.z),
                        new Vector2(goalCenter.x - atkSign * 10.5f, 0f));
                    PositionLine mLine = mate.Profile != null ? mate.Profile.positionLine : mate.AssignedSlot.line;
                    float lineBonus = (mate.tacticalRole == TacticalRole.Striker || mLine == PositionLine.Forward)
                        ? 8f
                        : (mLine == PositionLine.Midfielder ? 4.5f : 0f);
                    float infiltrateBonus = mate._qInfiltrateRunTimer > 0f ? 6.5f : 0f;
                    float score = forwardX * 0.65f - distToBox * 0.85f + lineBonus + infiltrateBonus;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        receiver = mate;
                    }
                }
            }

            Vector3 crossSpot;
            bool inAttackingThird = (transform.position.x * atkSign) >= 14.0f;
            bool isMidfieldLobSwitch = (hasManualCharge || !forceBoxCross) && !inAttackingThird && receiver != null;
            if (isMidfieldLobSwitch)
            {
                // 자기 진영/미드필드에서 [A] 로빙 롱패스 / 좌우 전환 패스: 동료 전방 스트라이드 공간으로 깔끔하게 띄워 배달!
                float forwardLead = hasManualCharge ? Mathf.Lerp(2.2f, 7.5f, effCharge) : 3.2f;
                crossSpot = receiver.transform.position + new Vector3(atkSign * forwardLead, 0f, 0f);
                crossSpot.x = Mathf.Clamp(crossSpot.x, -ShotCalculator.PitchHalfLength + 4.5f, ShotCalculator.PitchHalfLength - 4.5f);
                crossSpot.z = Mathf.Clamp(crossSpot.z, -ShotCalculator.PitchHalfWidth + 3.0f, ShotCalculator.PitchHalfWidth - 3.0f);
                crossSpot.y = 0.65f;
            }
            else if (receiver != null)
            {
                if (!receiver.isAI)
                {
                    // 인간 플레이어에게 올려주는 크로스: 플레이어 전방 진행 방향(또는 골문 앞)으로 정확히 배달해 오버헤드킥/점프헤딩 각 생성!
                    float targetX = Mathf.Clamp(
                        Mathf.Max(receiver.transform.position.x * atkSign + 5.5f, ShotCalculator.PitchHalfLength - 14.5f),
                        -ShotCalculator.PitchHalfLength + 6f,
                        ShotCalculator.PitchHalfLength - 6.5f) * atkSign;
                    float targetZ = Mathf.Clamp(receiver.transform.position.z * 0.65f, -7.5f, 7.5f);
                    crossSpot = new Vector3(targetX, 1.75f, targetZ);
                }
                else
                {
                    // AI 동료가 침투할 골문 앞 페널티 박스 헤더 스팟 선정 (길게 누를수록 파포스트 쪽 먼 공간으로!)
                    float zBias = hasManualCharge ? -Mathf.Sign(transform.position.z == 0f ? 1f : transform.position.z) * Mathf.Lerp(-3.2f, 4.4f, effCharge) : UnityEngine.Random.Range(-2.8f, 2.8f);
                    float boxX = goalCenter.x - atkSign * Mathf.Lerp(12.2f, 8.2f, effCharge);
                    float boxZ = Mathf.Clamp(receiver.transform.position.z * 0.38f + zBias, -5.8f, 5.8f);
                    crossSpot = new Vector3(boxX, 1.75f, boxZ);

                    // 만약 AI 러너가 너무 멀리 뒤에 처져 있었다면 페널티 아크 부근으로 전진시켜 자연스럽게 크로스 낙하지점으로 쇄도하게 함!
                    float mateDistToSpot = Vector2.Distance(
                        new Vector2(receiver.transform.position.x, receiver.transform.position.z),
                        new Vector2(crossSpot.x, crossSpot.z));
                    if (mateDistToSpot > 13.5f)
                    {
                        Vector2 dirFromSpot = (new Vector2(receiver.transform.position.x, receiver.transform.position.z) - new Vector2(crossSpot.x, crossSpot.z)).normalized;
                        if (dirFromSpot.sqrMagnitude < 0.01f) dirFromSpot = new Vector2(-atkSign, 0f);
                        Vector2 boostStart = new Vector2(crossSpot.x, crossSpot.z) + dirFromSpot * 11.5f;
                        receiver.transform.position = new Vector3(
                            Mathf.Clamp(boostStart.x, -ShotCalculator.PitchHalfLength + 5f, ShotCalculator.PitchHalfLength - 5f),
                            0f,
                            Mathf.Clamp(boostStart.y, -ShotCalculator.PitchHalfWidth + 4f, ShotCalculator.PitchHalfWidth - 4f));
                    }
                }
            }
            else
            {
                crossSpot = new Vector3(goalCenter.x - atkSign * 10.0f, 1.75f, UnityEngine.Random.Range(-3.8f, 3.8f));
            }

            Vector3 startPos = new Vector3(ball.transform.position.x, Mathf.Max(ball.transform.position.y, SoccerBall.BallRadius), ball.transform.position.z);
            if (isLowDrivenCross)
                crossSpot.y = 0.56f; // FIFA [Z+A] 낮고 빠른 땅볼 크로스!
            else if (isEarlyCross)
                crossSpot = new Vector3(goalCenter.x - atkSign * 11.2f, 1.55f, Mathf.Clamp(crossSpot.z, -4.6f, 4.6f)); // FIFA [Q+A] 얼리 크로스!

            float planarCrossDist = Vector2.Distance(new Vector2(startPos.x, startPos.z), new Vector2(crossSpot.x, crossSpot.z));
            float flightTime = isLowDrivenCross
                ? Mathf.Clamp(planarCrossDist / 25.5f, 0.40f, 0.90f)
                : (isEarlyCross ? Mathf.Clamp(planarCrossDist / 21.5f, 0.68f, 1.22f) : Mathf.Clamp(planarCrossDist / Mathf.Lerp(17.5f, 22.0f, effCharge), 0.76f, 1.65f));

            // 공기저항과 중력을 정확히 역산하여 crossSpot에 정확히 안착하는 택배 크로스/로빙패스 궤적!
            Vector3 launchVel = ShotCalculator.ComputeDampedBallisticVelocity(ball, startPos, crossSpot, flightTime);
            float maxCrossVel = isLowDrivenCross ? 31.5f : (isEarlyCross ? 28.0f : Mathf.Lerp(24.0f, 30.5f, effCharge));
            if (launchVel.magnitude > maxCrossVel)
                launchVel = launchVel.normalized * maxCrossVel;

            Vector3 toCrossPlanar = new Vector3(crossSpot.x - startPos.x, 0f, crossSpot.z - startPos.z);
            if (toCrossPlanar.sqrMagnitude > 0.01f && isAI)
                transform.rotation = Quaternion.LookRotation(toCrossPlanar.normalized, Vector3.up);

            PreferredFoot foot = Profile != null ? Profile.preferredFoot : PreferredFoot.Right;
            if (visualRig != null)
                visualRig.TriggerNormalKick(foot, finesse: true);

            ball.ReleaseFromOwner(this, 0.36f);
            ball.Rb.linearVelocity = launchVel;
            ball.Rb.angularVelocity = Vector3.Cross(Vector3.up, launchVel.normalized) * 20f;
            OnOpenPlayPassOrKickReleased?.Invoke(this, startPos);

            if (DynamicSoccerCamera.Instance != null && !isMidfieldLobSwitch)
            {
                DynamicSoccerCamera.Instance.TriggerCrossWideCamera(startPos, attackingGoalSign, Mathf.Clamp(flightTime + 1.35f, 2.1f, 3.2f));
                if (!isAI)
                    DynamicSoccerCamera.Instance.TriggerImpactShake(0.22f, 0.18f);
            }

            if (receiver != null)
            {
                LastIntendedReceiver = receiver;
                LastPassOrCrossTime = Time.time;
                receiver.NotifyIncomingCross(crossSpot, flightTime);

                if (!isAI)
                {
                    string mateName = receiver.Profile != null ? receiver.Profile.playerName : "동료 선수";
                    OnShotFeedback?.Invoke($"🚀 [우클릭 택배 크로스] {mateName} 박스 침투 헤딩 찬스!! ([C] 키로 직접 공중 타격 전환 가능!)", false);
                }
            }
            else if (!isAI)
            {
                OnShotFeedback?.Invoke("🚀 [우클릭 크로스] 페널티 박스로 날카로운 로빙 크로스 투하!", false);
            }
        }

        private void ResolveBodyJostleWithAllPlayers(float dt)
        {
            float myWeight = Profile != null ? Profile.weightKg : 75f;
            float myPhys = ComputeEffectivePhysicalStrength();
            SoccerPlayerController ballOwner = ball != null ? ball.CurrentOwner : null;
            bool iAmCarrier = ballOwner == this;

            SoccerPlayerController closestDuelOpp = null;
            float closestDuelDist = 1.56f;
            Vector3 closestToOppDir = Vector3.forward;

            // 1. 상대 팀 선수들과의 단단한 몸통 충돌 분리(관통 원천 차단) + 실시간 몸싸움 경합 감지
            float minOppSep = (_activeTackleTimer > 0f && _activeTackleIsSlide) ? 0.84f : 0.94f;
            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null || opp.IsSentOff) continue;
                Vector3 diff = transform.position - opp.transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;

                if (dist < minOppSep)
                {
                    Vector3 sepNormal = dist > 0.001f ? (diff / dist) : -transform.forward;
                    float pen = minOppSep - dist;

                    float oppWeight = opp.Profile != null ? opp.Profile.weightKg : 75f;
                    float oppPhys = opp.ComputeEffectivePhysicalStrength();
                    float myResist = myWeight * 0.55f + myPhys * 0.75f + (IsShieldingBall ? 14f : 0f);
                    float oppResist = oppWeight * 0.55f + oppPhys * 0.75f + (opp.IsShieldingBall ? 14f : 0f);
                    float myShare = Mathf.Clamp(oppResist / Mathf.Max(1f, myResist + oppResist), 0.28f, 0.76f);

                    // 겹침을 즉시 완전 해소해 몸통을 뚫고 지나가는 느낌 원천 차단!
                    MovePlanarWithBounds(sepNormal * (pen * myShare));
                    opp.MovePlanarWithBounds(-sepNormal * (pen * (1f - myShare)));

                    // 상대 몸통을 향해 파고드는 법선(관통) 속도 성분 제거 -> 어깨를 맞대고 옆으로 비벼지는 물리감!
                    Vector3 toOppDir = -sepNormal;
                    float inwardSpeed = Vector3.Dot(_planarVelocity, toOppDir);
                    if (inwardSpeed > 0f)
                    {
                        _planarVelocity -= toOppDir * (inwardSpeed * 0.92f);
                        // 어깨 마찰 저항으로 경합 중 묵직한 버팀감 부여
                        _planarVelocity *= (1f - Mathf.Clamp01(dt * 4.5f));
                    }

                    dist = minOppSep;
                    diff = sepNormal * minOppSep;
                }

                // 근접(1.56m 이내) 상대와의 실시간 몸싸움 포즈 대상 탐색 (볼 소유자/근접 압박 최우선)
                if (dist < 1.56f && dist > 0.001f)
                {
                    bool involvesBall = iAmCarrier || opp == ballOwner || (ball != null && ballOwner == null
                        && Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(ball.transform.position.x, ball.transform.position.z)) < 3.2f);
                    float effectiveScore = involvesBall ? (dist - 0.35f) : dist;
                    if (effectiveScore < closestDuelDist)
                    {
                        closestDuelDist = effectiveScore;
                        closestDuelOpp = opp;
                        closestToOppDir = (-diff) / dist;
                    }
                }
            }

            // 2. 실시간 몸싸움(어깨 기대기·팔 벌려 막기·등 뒤 밀치기) 시각 포즈 동기화
            if (visualRig != null)
            {
                if (closestDuelOpp != null && _stunTimer <= 0f && !IsHissatsuDribbleActive && !IsPerformingAcrobatic)
                {
                    float realDist = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(closestDuelOpp.transform.position.x, closestDuelOpp.transform.position.z));
                    bool involvesCarrier = iAmCarrier || closestDuelOpp == ballOwner;
                    float rawInt = Mathf.InverseLerp(involvesCarrier ? 1.54f : 1.24f, 0.94f, realDist);
                    float duelIntensity = involvesCarrier ? Mathf.Clamp01(rawInt * 1.18f) : rawInt * 0.78f;
                    float sideSign = Vector3.Dot(closestToOppDir, transform.right);
                    float frontBack = Vector3.Dot(closestToOppDir, transform.forward);
                    visualRig.SetPhysicalDuelContact(duelIntensity > 0.04f, sideSign, frontBack, duelIntensity, iAmCarrier);

                    // 인간/AI 수비수가 드리블 중인 볼 소유자와 어깨를 바짝 맞대고 밀착 주행할 때 주기적 어깨 경합 펄스!
                    if (!iAmCarrier && closestDuelOpp == ballOwner && _activeTackleTimer <= 0f && realDist <= 1.22f && _autoContactBargeCooldown <= 0f)
                    {
                        bool activelyPressing = _planarVelocity.sqrMagnitude > 0.65f || (!isAI && (IsJockeying || IsContainingOpponent));
                        if (activelyPressing)
                        {
                            _autoContactBargeCooldown = isAI ? 0.85f : 0.66f;
                            visualRig.TriggerPhysicalDuelPulse(0.76f);
                            if (closestDuelOpp.visualRig != null)
                                closestDuelOpp.visualRig.TriggerPhysicalDuelPulse(0.76f);

                            // 인간 수비수가 상대 볼 소유자에게 몸으로 바짝 비벼 붙으면 자연스럽게 어깨 경합 판정!
                            if (!isAI && !closestDuelOpp.IsHissatsuDribbleActive && !closestDuelOpp.IsPerformingAcrobatic)
                            {
                                float humanPhys01 = Profile != null ? Mathf.InverseLerp(50f, 99f, Profile.physical) : 0.7f;
                                bool won = closestDuelOpp.ReceivePhysicalBodyContest(
                                    this,
                                    closestToOppDir,
                                    bargePower01: Mathf.Lerp(0.56f, 0.82f, humanPhys01),
                                    allowSteal: true);
                                if (won)
                                {
                                    string oppName = closestDuelOpp.Profile != null ? closestDuelOpp.Profile.playerName : "상대 선수";
                                    OnShotFeedback?.Invoke($"🛡️ [몸싸움 탈취!] 어깨 경합으로 {oppName}을(를) 밀어내고 볼을 뺏었습니다!", false);
                                }
                            }
                        }
                    }
                }
                else
                {
                    visualRig.SetPhysicalDuelContact(false, 0f, 0f, 0f, false);
                }
            }

            // 3. 같은 팀 동료들과의 겹침 방지 분리
            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this) continue;
                Vector3 diff = transform.position - mate.transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                const float minMateSep = 1.05f;
                if (dist < minMateSep && dist > 0.001f)
                {
                    float share = isAI && !mate.isAI ? 0.85f : 0.5f;
                    MovePlanarWithBounds(diff.normalized * ((minMateSep - dist) * share));
                }
            }
        }

        private void UpdateAI(float dt, Vector3 aiTargetGoal)
        {
            if (ball == null) return;

            // 크로스 침투 명령이 활성화된 AI 동료: 낙하지점으로 전력 질주하여 타점 점프 헤딩 또는 아크로바틱 발리 연결!!
            if (_hasIncomingCross)
            {
                if (ball.CurrentOwner != null)
                {
                    _hasIncomingCross = false;
                }
                else
                {
                    float planarBallDist = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(ball.transform.position.x, ball.transform.position.z));

                    // 공이 머리와 발 타점 반경 내로 들어오면 즉시 다이빙 헤딩 / 오버헤드킥 마무리!
                    if (planarBallDist <= 2.35f && ball.HeightAboveGround >= 0.65f && ball.HeightAboveGround <= 3.15f)
                    {
                        _hasIncomingCross = false;
                        if (Profile != null && Profile.acrobatics >= 88 && CanDoAcrobaticNow && UnityEngine.Random.value < 0.32f)
                        {
                            StartCoroutine(ExecuteAcrobaticKickRoutine(AvailableAcrobaticType, Vector2.zero));
                        }
                        else
                        {
                            ExecuteHeaderShot();
                        }
                        return;
                    }

                    // 공의 실시간 예상 낙하지점을 향해 전력 스프린트 침투
                    Vector3 dynamicLanding = new Vector3(
                        Mathf.Lerp(_incomingCrossSpot.x, ball.transform.position.x + ball.Rb.linearVelocity.x * 0.28f, 0.45f),
                        0f,
                        Mathf.Lerp(_incomingCrossSpot.z, ball.transform.position.z + ball.Rb.linearVelocity.z * 0.28f, 0.45f));

                    Vector3 toSpot = dynamicLanding - transform.position;
                    toSpot.y = 0f;
                    if (toSpot.magnitude > 0.45f)
                    {
                        Vector3 runDir = toSpot.normalized;
                        ApplyMovementFeel(new Vector2(runDir.x, runDir.z) * 1.12f, sprinting: true, holdBackToGoalC: false, aiTargetGoal, dt);
                    }
                    else
                    {
                        ApplyMovementFeel(Vector2.zero, sprinting: false, holdBackToGoalC: false, aiTargetGoal, dt);
                    }
                    return;
                }
            }

            // 동료(플레이어)가 나에게 보낸 땅볼 패스 / W 스루패스가 굴러오는 중인 경우:
            // 일반 패스는 공을 마중 나가 트래핑하고, W 스루패스는 내 앞 빈 공간의 공 진행 경로로 전력 침투해 잡아냄!
            if (_incomingPassAssistTimer > 0f)
            {
                if (ball.CurrentOwner != null)
                {
                    _incomingPassAssistTimer = 0f;
                    _incomingPassSender = null;
                    _autoSwitchToMeOnTouch = false;
                    _incomingPassIsThrough = false;
                }
                else
                {
                    Vector3 ballPos = ball.transform.position;
                    Vector3 chasePoint = ballPos;
                    if (_incomingPassIsThrough)
                    {
                        Vector3 bv = ball.Rb != null ? new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z) : Vector3.zero;
                        Vector3 predictedBall = ballPos + bv * 0.28f;
                        predictedBall.y = 0f;
                        float distNow = Vector2.Distance(
                            new Vector2(transform.position.x, transform.position.z),
                            new Vector2(ballPos.x, ballPos.z));
                        float ballToSpotDist = Vector2.Distance(
                            new Vector2(ballPos.x, ballPos.z),
                            new Vector2(_incomingThroughTargetSpot.x, _incomingThroughTargetSpot.z));
                        // 공이 아직 멀리서 굴러오는 초반에는 뒤로 돌아오지 않고 '내 앞 스루패스 지점(_incomingThroughTargetSpot)'으로 전력 침투!
                        // 공이 내 주변(4.2m 이내)이나 목표 지점 근처(5.5m 이내)로 다가오면 공을 직접 낚아챔!
                        if (distNow <= 4.2f)
                            chasePoint = ballPos;
                        else if (ballToSpotDist <= 5.5f)
                            chasePoint = Vector3.Lerp(_incomingThroughTargetSpot, predictedBall, 0.52f);
                        else
                            chasePoint = _incomingThroughTargetSpot;
                    }

                    Vector3 toChase = chasePoint - transform.position;
                    toChase.y = 0f;
                    float distToChase = toChase.magnitude;
                    if (distToChase > 0.28f)
                    {
                        Vector3 meetDir = toChase / distToChase;
                        bool sprintToBall = _incomingPassIsThrough || distToChase > 3.2f;
                        ApplyMovementFeel(new Vector2(meetDir.x, meetDir.z), sprinting: sprintToBall, holdBackToGoalC: false, aiTargetGoal, dt);
                    }
                    else
                    {
                        ApplyMovementFeel(Vector2.zero, sprinting: false, holdBackToGoalC: false, aiTargetGoal, dt);
                    }
                    return;
                }
            }

            // 골키퍼가 공을 손에 들고 있는 동안에는 어떤 선수도 공을 뺏거나 태클하러 달려들지 않음!
            // 수비 팀은 안전 거리(7.5m 이상)를 두고 물러나며, 같은 팀은 패스를 받기 좋은 열린 공간으로 전개!
            if (ball.IsHeldByGoalkeeper)
            {
                Vector3 ballPos = ball.transform.position;
                bool myKeeperHoldsBall = (ballPos.x * attackingGoalSign) < 0f;
                Vector3 desiredSpot;
                if (myKeeperHoldsBall)
                {
                    // 우리 골키퍼가 공을 잡음 -> 전방/측면 패스 코스로 넓게 벌려 배급 대기
                    float slotX = Mathf.Clamp(AssignedSlot.kickoffDepthX * attackingGoalSign * -1f + attackingGoalSign * 6.5f,
                        -ShotCalculator.PitchHalfLength + 12f, ShotCalculator.PitchHalfLength - 12f);
                    float slotZ = Mathf.Clamp(AssignedSlot.kickoffLaneZ * 1.1f, -ShotCalculator.PitchHalfWidth + 4f, ShotCalculator.PitchHalfWidth - 4f);
                    desiredSpot = new Vector3(slotX, 0f, slotZ);
                }
                else
                {
                    // 상대 골키퍼가 공을 잡음 -> 키퍼에게 달려들지 않고 8.5m 이상 거리 유지하며 수비 대형 정렬
                    Vector3 away = transform.position - ballPos;
                    away.y = 0f;
                    float dist = away.magnitude;
                    if (dist < 8.5f)
                    {
                        Vector3 retreatDir = dist > 0.05f ? (away / dist) : new Vector3(-attackingGoalSign, 0f, 0f);
                        desiredSpot = ballPos + retreatDir * 9.5f;
                        desiredSpot.y = 0f;
                    }
                    else
                    {
                        desiredSpot = transform.position;
                    }
                }

                Vector3 moveDiff = desiredSpot - transform.position;
                moveDiff.y = 0f;
                if (moveDiff.magnitude > 0.75f)
                {
                    Vector3 dir = moveDiff.normalized;
                    ApplyMovementFeel(new Vector2(dir.x, dir.z) * 0.78f, sprinting: false, holdBackToGoalC: false, aiTargetGoal, dt);
                }
                else
                {
                    ApplyMovementFeel(Vector2.zero, sprinting: false, holdBackToGoalC: false, aiTargetGoal, dt);
                }
                return;
            }

            // FIFA 수비 [Q] 홀드 2차 협력 수비(Second-Man Press): 지시받은 AI 동료가 상대 볼 소유자에게 전력 돌진 압박 & 태클!
            if (_secondManPressActive && _secondManPressTarget != null && ball.CurrentOwner == _secondManPressTarget)
            {
                float ownGoalX = -attackingGoalSign * ShotCalculator.PitchHalfLength;
                Vector3 toOurGoal = new Vector3(ownGoalX, 0f, 0f) - _secondManPressTarget.transform.position;
                toOurGoal.y = 0f;
                if (toOurGoal.sqrMagnitude < 0.01f) toOurGoal = new Vector3(-attackingGoalSign, 0f, 0f);
                toOurGoal.Normalize();

                float distToCarrier = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(_secondManPressTarget.transform.position.x, _secondManPressTarget.transform.position.z));
                Vector3 pressSpot = _secondManPressTarget.transform.position + toOurGoal * (distToCarrier > 2.8f ? 1.15f : 0.35f);
                Vector3 toPress = pressSpot - transform.position;
                toPress.y = 0f;
                if (toPress.sqrMagnitude > 0.01f) toPress.Normalize();

                ApplyMovementFeel(new Vector2(toPress.x, toPress.z), sprinting: true, holdBackToGoalC: false, aiTargetGoal, dt);

                if (distToCarrier < 2.15f && _tackleCooldown <= 0f)
                {
                    PerformTackle(isSlide: false, explicitTarget: _secondManPressTarget);
                }
                return;
            }
            else if (_secondManPressActive)
            {
                _secondManPressActive = false;
                _secondManPressTarget = null;
            }

            _aiDecisionTimer -= dt;
            if (_aiDecisionTimer <= 0f)
            {
                _aiDecisionTimer = UnityEngine.Random.Range(0.26f, 0.52f);
                _aiStrafeOffsetZ = UnityEngine.Random.Range(-7.5f, 7.5f);
            }

            bool isPureAttackerProfile = Profile != null
                && (Profile.positionLine == PositionLine.Forward || (Profile.defense < 66 && AssignedSlot.line != PositionLine.Defender));
            if (tacticalRole == TacticalRole.Striker || AssignedSlot.line == PositionLine.Forward || isPureAttackerProfile)
                UpdateStrikerAI(dt, aiTargetGoal);
            else
                UpdateAutoDefenderAI(dt, aiTargetGoal);
        }

        /// <summary>
        /// 레드 팀 에이스 공격수 AI (105m x 68m 5대5 대응 드리블 돌파 · 연계 · 슈팅 · 오버헤드킥)
        /// </summary>
        private void UpdateStrikerAI(float dt, Vector3 aiTargetGoal)
        {
            bool aiHasBall = ball.CurrentOwner == this;
            SoccerPlayerController owner = ball.CurrentOwner;
            bool myTeamHasBall = owner != null && owner.attackingGoalSign == attackingGoalSign;
            bool oppTeamHasBall = owner != null && owner.attackingGoalSign != attackingGoalSign;

            // 공격수 AI 공중볼 오버헤드킥 시도!
            if (CanDoAcrobaticNow && Vector3.Distance(transform.position, aiTargetGoal) < 23f && UnityEngine.Random.value < 0.14f)
            {
                StartCoroutine(ExecuteAcrobaticKickRoutine(AvailableAcrobaticType, Vector2.zero));
                return;
            }

            if (aiHasBall)
            {
                _aiBallHoldTimer += dt;
                float distToGoal = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(aiTargetGoal.x, aiTargetGoal.z));

                // 플레이어나 상대 수비수가 가까이 다가왔을 때: 순간 탈압박 방향 꺾기 드리블(헛다리·치고 달리기) 또는 빈 동료에게 빠른 패스!
                if (TryHandleAIPressureDribbleOrPass(dt, aiTargetGoal))
                    return;

                // 공격 골라인 코너·측면 끝까지 몰렸을 때는 라인 밖으로 나가지 않고 하이/땅볼/얼리 크로스 구사!
                float attackMarginX = ShotCalculator.PitchHalfLength - (transform.position.x * attackingGoalSign);
                if (attackMarginX < 8.5f && Mathf.Abs(transform.position.z) > 9.5f && _passCooldown <= 0f && UnityEngine.Random.value < dt * 2.4f)
                {
                    ExecuteSmartAICross();
                    return;
                }

                // 공격수도 혼자서만 돌파하지 않고, 더 좋은 위치의 동료가 열려 있으면 연계 패스·컷백·스루패스 구사!
                if (TryExecuteAITeamBuildUpPass(dt, null))
                    return;

                // 전방 수비수 회피 벡터 합성 (골라인 바깥이 아닌 페널티박스 안쪽을 목표점으로 조준!)
                Vector3 targetPoint = new Vector3(
                    aiTargetGoal.x - attackingGoalSign * 6.5f,
                    0f,
                    Mathf.Clamp(_aiStrafeOffsetZ * 0.72f, -5.5f, 5.5f));
                Vector3 moveDir = (targetPoint - transform.position);
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude > 0.01f) moveDir.Normalize();

                Vector3 evade = ComputeDefenderEvadeVector();
                Vector3 finalDir = (moveDir + evade * 1.10f);
                finalDir.y = 0f;
                if (finalDir.sqrMagnitude > 0.01f) finalDir.Normalize();
                finalDir = ApplyAIPitchBoundarySteering(finalDir, out bool nearPitchEdge);

                bool nearOpp = opponent != null && Vector3.Distance(transform.position, opponent.transform.position) < 7.2f;
                bool shouldSprint = !nearPitchEdge && (distToGoal > 13f || nearOpp);
                ApplyMovementFeel(new Vector2(finalDir.x, finalDir.z), sprinting: shouldSprint, holdBackToGoalC: false, aiTargetGoal, dt);

                // 페널티박스 근처 슈팅 찬스 판단 (골문 코앞에서는 라인 아웃 전에 과감히 마무리!)
                float shotRate = (distToGoal < 11.5f && Mathf.Abs(transform.position.z) < 9.5f) ? 3.8f : 1.55f;
                if (distToGoal < 23.5f && UnityEngine.Random.value < dt * shotRate)
                {
                    if (Profile != null && Profile.acrobatics >= 85 && distToGoal < 16.5f && _flickCooldown <= 0f && UnityEngine.Random.value < 0.26f)
                    {
                        _flickCooldown = 1.6f;
                        Vector3 popVel = finalDir * 1.3f + Vector3.up * 7.2f;
                        ball.PopUpForAcrobatic(this, popVel);
                        return;
                    }

                    _chargingFinesse = Profile != null && Profile.curve >= 80 && UnityEngine.Random.value < 0.58f;
                    _shotCharge01 = UnityEngine.Random.Range(0.56f, 0.86f);
                    FireGroundShot(new Vector2(finalDir.x, UnityEngine.Random.Range(-1f, 1f)));
                }
            }
            else if (myTeamHasBall)
            {
                if (_callShortTimer > 0f && _callShortCaller != null)
                {
                    Vector3 fromCaller = transform.position - _callShortCaller.transform.position;
                    fromCaller.y = 0f;
                    Vector3 pocketDir = fromCaller.sqrMagnitude > 0.04f ? fromCaller.normalized : Vector3.right * attackingGoalSign;
                    Vector3 comeSpot = _callShortCaller.transform.position + pocketDir * 5.0f;
                    comeSpot.x = Mathf.Clamp(comeSpot.x, -ShotCalculator.PitchHalfLength + 4.0f, ShotCalculator.PitchHalfLength - 4.0f);
                    comeSpot.z = Mathf.Clamp(comeSpot.z, -ShotCalculator.PitchHalfWidth + 3.0f, ShotCalculator.PitchHalfWidth - 3.0f);
                    comeSpot.y = 0f;
                    MoveTowardsTacticalSpot(comeSpot, _callShortCaller.transform.position, sprintDistThreshold: 1.5f, speedScale: 1.0f, dt);
                    return;
                }

                if (_qInfiltrateRunTimer > 0f)
                {
                    float runX = Mathf.Clamp(
                        Mathf.Max(_qInfiltrateTarget.x * attackingGoalSign, ball.transform.position.x * attackingGoalSign + 14.0f),
                        -ShotCalculator.PitchHalfLength + 12f,
                        ShotCalculator.PitchHalfLength - 3.2f) * attackingGoalSign;
                    Vector3 liveTarget = new Vector3(runX, 0f, _qInfiltrateTarget.z);
                    MoveTowardsTacticalSpot(liveTarget, aiTargetGoal, sprintDistThreshold: 0.4f, speedScale: 1.0f, dt);
                    return;
                }

                // 우리 팀이 볼을 잡았을 때 본인의 포메이션 공격 레인(ST/LS/RS/LW/RW)을 따라 전방 침투 오프더볼 움직임!
                Vector3 runSpot = ComputeDefenderHomePosition(ball.transform.position, teamInPossession: true);
                runSpot.z = Mathf.Clamp(runSpot.z + _aiStrafeOffsetZ * 0.45f, -ShotCalculator.PitchHalfWidth + 5f, ShotCalculator.PitchHalfWidth - 5f);
                MoveTowardsTacticalSpot(runSpot, aiTargetGoal, sprintDistThreshold: 8f, speedScale: 0.92f, dt);
            }
            else if (oppTeamHasBall)
            {
                // 수비 시 공격수는 거의 수비에 참여하지 않고 전방/하프라인 부근에서 역습 대기!
                // (수비 대부분은 수비수·미드필더가 전담 — 단, 상대가 자기 박스 앞 깊숙한 빌드업 구역에서 바로 내 코앞(5.2m 이내)을 스쳐 지나갈 때만 잠깐 견제)
                float carrierAttackDepth = owner.transform.position.x * attackingGoalSign; // +26m 이상 = 상대 수비진영 깊숙한 빌드업 구역
                float distToOwner = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(owner.transform.position.x, owner.transform.position.z));
                bool rareFrontTokenPress = carrierAttackDepth > 26.0f && distToOwner < 5.2f && IsClosestOnTeamToBall();

                if (rareFrontTokenPress)
                {
                    Vector3 defendSpot = owner.transform.position + new Vector3(-attackingGoalSign * 0.75f, 0f, 0f);
                    Vector3 dir = defendSpot - transform.position;
                    dir.y = 0f;
                    float distToCarrier = dir.magnitude;
                    if (dir.sqrMagnitude > 0.01f) dir.Normalize();

                    ApplyMovementFeel(new Vector2(dir.x, dir.z) * 0.78f, sprinting: false, holdBackToGoalC: false, aiTargetGoal, dt);

                    if (distToCarrier < 1.85f && _tackleCooldown <= 0f && UnityEngine.Random.value < dt * 0.85f)
                        PerformTackle(isSlide: false, explicitTarget: owner);
                }
                else
                {
                    // 공격수는 뒤로 내려와 수비하지 않고 전방 역습 대기 위치 유지!
                    Vector3 counterSpot = ComputeDefenderHomePosition(ball.transform.position, teamInPossession: false);
                    MoveTowardsTacticalSpot(counterSpot, aiTargetGoal, sprintDistThreshold: 14f, speedScale: 0.76f, dt);
                }
            }
            else
            {
                // 우리 팀이 패스 전개 중(볼 비행 중)이라도 [Q] / [Q+S] 침투 지시가 걸려 있으면 뒤돌지 말고 끝까지 전방 침투!
                bool myTeamInFlightPass = ball.LastTouchPlayer != null && ball.LastTouchPlayer.attackingGoalSign == attackingGoalSign;
                if (_qInfiltrateRunTimer > 0f && myTeamInFlightPass)
                {
                    float runX = Mathf.Clamp(
                        Mathf.Max(_qInfiltrateTarget.x * attackingGoalSign, ball.transform.position.x * attackingGoalSign + 14.0f),
                        -ShotCalculator.PitchHalfLength + 12f,
                        ShotCalculator.PitchHalfLength - 3.2f) * attackingGoalSign;
                    Vector3 liveTarget = new Vector3(runX, 0f, _qInfiltrateTarget.z);
                    MoveTowardsTacticalSpot(liveTarget, aiTargetGoal, sprintDistThreshold: 0.4f, speedScale: 1.0f, dt);
                    return;
                }

                // 루즈볼 추격 (팀 내 최단거리 선수일 때 적극 경합)
                if (IsClosestOnTeamToBall())
                {
                    bool humanJustPopped = ball.IsAirborne && ball.LastTouchPlayer != null && !ball.LastTouchPlayer.isAI;
                    Vector3 dir = ball.transform.position - transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f) dir.Normalize();
                    float scale = humanJustPopped ? 0.50f : 0.96f;
                    ApplyMovementFeel(new Vector2(dir.x, dir.z) * scale, sprinting: !humanJustPopped, holdBackToGoalC: false, aiTargetGoal, dt);
                }
                else
                {
                    Vector3 supportSpot = ComputeDefenderHomePosition(ball.transform.position, teamInPossession: true);
                    MoveTowardsTacticalSpot(supportSpot, aiTargetGoal, sprintDistThreshold: 10f, speedScale: 0.88f, dt);
                }
            }
        }

        /// <summary>
        /// 팀당 3명의 자동 수비수 AI (LCB / CB·CDM / RCB):
        /// - 3백 지역 방어 라인 유지 + 가장 가까운 수비수 1명 대인 압박/태클 + 탈취 즉시 우리 공격수(플레이어/스트라이커)에게 전진 패스!
        /// </summary>
        private void UpdateAutoDefenderAI(float dt, Vector3 aiTargetGoal)
        {
            SoccerPlayerController owner = ball.CurrentOwner;
            bool iHaveBall = owner == this;
            bool myTeamHasBall = owner != null && owner.attackingGoalSign == attackingGoalSign;
            bool oppTeamHasBall = owner != null && owner.attackingGoalSign != attackingGoalSign;

            // 1. 자동 수비수가 공을 탈취/소유했을 때:
            // - 우리 팀(블루) 수비 AI는 플레이어에게 빠르게 패스 지원!
            // - 상대 팀(레드) 필드플레이어 AI는 볼만 돌리지 않고 직접 탈압박 드리블 돌파·치고 달리기를 구사하며 전진!
            if (iHaveBall)
            {
                _aiBallHoldTimer += dt;

                SoccerPlayerController humanMate = FindHumanTeammate();
                if (humanMate != null)
                {
                    // 우리 팀(블루) 수비 AI: 플레이어(1P)에게 신속하게 패스 연결! (라인 밖으로 밀리지 않도록 경계 보정 적용)
                    Vector3 blueAdvance = new Vector3(attackingGoalSign, 0f, 0f) + ComputeDefenderEvadeVector() * 0.85f;
                    blueAdvance.y = 0f;
                    if (blueAdvance.sqrMagnitude > 0.01f) blueAdvance.Normalize();
                    blueAdvance = ApplyAIPitchBoundarySteering(blueAdvance, out _);
                    ApplyMovementFeel(new Vector2(blueAdvance.x, blueAdvance.z) * 0.88f, sprinting: false, holdBackToGoalC: false, aiTargetGoal, dt);

                    bool blueUnderPressure = opponent != null && Vector3.Distance(transform.position, opponent.transform.position) < 3.4f;
                    if (_passCooldown <= 0f && (_aiBallHoldTimer >= 0.34f || blueUnderPressure))
                    {
                        ExecuteSmartAITeamPass(humanMate);
                        string myName = Profile != null ? Profile.playerName : "수비 AI";
                        humanMate.OnShotFeedback?.Invoke($"🛡️ {myName} 수비 성공 후 내게 패스 지원!", false);
                    }
                    return;
                }

                // 상대 팀(레드) 필드플레이어: 플레이어가 다가오면 패스만 돌리지 않고 직접 꺾기 드리블/치고 달리기로 제치며 돌파!
                if (TryHandleAIPressureDribbleOrPass(dt, aiTargetGoal))
                    return;

                // 측면·공격 골라인 끝까지 올라갔을 때는 라인 밖으로 나가지 않고 다양한 크로스 연결!
                float defAtkMarginX = ShotCalculator.PitchHalfLength - (transform.position.x * attackingGoalSign);
                if (defAtkMarginX < 9.0f && Mathf.Abs(transform.position.z) > 9.5f && _passCooldown <= 0f && UnityEngine.Random.value < dt * 2.2f)
                {
                    ExecuteSmartAICross();
                    return;
                }

                float distToGoal = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(aiTargetGoal.x, aiTargetGoal.z));

                Vector3 targetPoint = new Vector3(
                    aiTargetGoal.x - attackingGoalSign * 7.5f,
                    0f,
                    Mathf.Clamp(_aiStrafeOffsetZ * 0.72f, -5.5f, 5.5f));
                Vector3 moveDir = (targetPoint - transform.position);
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude > 0.01f) moveDir.Normalize();

                Vector3 safeAdvance = (moveDir + ComputeDefenderEvadeVector() * 1.15f);
                safeAdvance.y = 0f;
                if (safeAdvance.sqrMagnitude > 0.01f) safeAdvance.Normalize();
                safeAdvance = ApplyAIPitchBoundarySteering(safeAdvance, out bool nearEdge);
                ApplyMovementFeel(new Vector2(safeAdvance.x, safeAdvance.z), sprinting: !nearEdge, holdBackToGoalC: false, aiTargetGoal, dt);

                // 직접 몰고 올라가서 슈팅 거리(22m 이내)에 들어오면 과감히 슈팅!
                float defShotRate = (distToGoal < 12.0f && Mathf.Abs(transform.position.z) < 9.5f) ? 3.4f : 1.35f;
                if (distToGoal < 22.0f && UnityEngine.Random.value < dt * defShotRate)
                {
                    _chargingFinesse = Profile != null && Profile.curve >= 80 && UnityEngine.Random.value < 0.50f;
                    _shotCharge01 = UnityEngine.Random.Range(0.55f, 0.84f);
                    FireGroundShot(new Vector2(safeAdvance.x, UnityEngine.Random.Range(-1f, 1f)));
                    return;
                }

                // 수비수·미드필더는 무작정 혼자 드리블하지 않고, 오픈된 동료에게 빌드업 패스·전환 패스·스루패스로 유기적 전개!
                if (TryExecuteAITeamBuildUpPass(dt, null))
                    return;
                return;
            }

            Vector3 tacticalHome = ComputeDefenderHomePosition(ball.transform.position, myTeamHasBall);

            // 2. 상대 팀이 볼을 소유 중일 때:
            // - 1선 압박(myDefRank == 0): 일정 간격 자키 압박 + 커버 섀도우(골문·패스각 동시 차단) + 정밀 태클 타이밍 계산!
            // - 2선·주변 수비수(myDefRank >= 1): 무작정 공만 따라오지 않고 각 구역의 핵심 패스 길목·침투 러너를 선제 차단!
            if (oppTeamHasBall)
            {
                int myDefRank = GetDefenderDistanceRankTo(owner.transform.position);
                float ownGoalX = -attackingGoalSign * ShotCalculator.PitchHalfLength;
                float carrierDistToOurGoal = Mathf.Abs(owner.transform.position.x - ownGoalX);
                float myDistToCarrier = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(owner.transform.position.x, owner.transform.position.z));
                float defStat01 = Profile != null ? Mathf.InverseLerp(50f, 99f, Profile.defense) : 0.65f;

                // 1선 수비수가 주 압박 담당; 2선 수비수는 1선이 제쳐졌을 때 즉각 커버 압박으로 유동 전환!
                bool carrierInOurOrMidZone = (owner.transform.position.x * attackingGoalSign) < 30.0f;
                bool emergencySecondCover = myDefRank == 1
                                         && carrierDistToOurGoal < 28.0f
                                         && myDistToCarrier < 13.5f
                                         && IsPrimaryPresserBeaten(owner);
                bool shouldPressCarrier = (myDefRank == 0 && (carrierInOurOrMidZone || myDistToCarrier < 28.0f))
                                       || emergencySecondCover;

                if (shouldPressCarrier)
                {
                    Vector3 ownerPos = owner.transform.position;
                    Vector3 ownerVel = new Vector3(owner.PlanarVelocity.x, 0f, owner.PlanarVelocity.z);
                    float ownerSpeed = ownerVel.magnitude;
                    Vector3 ownerFuture = ownerPos + ownerVel * 0.22f;
                    ownerFuture.y = 0f;

                    Vector3 toOurGoal = new Vector3(ownGoalX, 0f, 0f) - ownerPos;
                    toOurGoal.y = 0f;
                    if (toOurGoal.sqrMagnitude < 0.01f) toOurGoal = new Vector3(-attackingGoalSign, 0f, 0f);
                    toOurGoal.Normalize();

                    Vector3 carrierToMe = transform.position - ownerPos;
                    carrierToMe.y = 0f;
                    Vector3 carrierToMeDir = carrierToMe.sqrMagnitude > 0.001f ? (carrierToMe / carrierToMe.magnitude) : toOurGoal;
                    float frontDot = Vector3.Dot(owner.transform.forward, carrierToMeDir);
                    bool isBehindCarrier = frontDot < -0.20f;
                    bool isGoalSide = Vector3.Dot(carrierToMeDir, toOurGoal) > 0.15f;

                    // 상대 볼 소유자가 [C] 등지기 중일 때:
                    // 등 뒤에 밀착해 좌우로 돌아나가며 빈틈을 노리고, 가까이 붙으면 피지컬 몸싸움을 걸어 경합!
                    if (owner.IsShieldingBall && myDistToCarrier <= 4.8f)
                    {
                        if (_aiShieldOrbitTimer <= 0f)
                        {
                            _aiShieldOrbitSign = (_aiShieldOrbitSign >= 0f) ? -1f : 1f;
                            _aiShieldOrbitTimer = UnityEngine.Random.Range(0.95f, 1.55f);
                        }

                        Vector3 tangent = new Vector3(-carrierToMeDir.z, 0f, carrierToMeDir.x);
                        float orbitRadius = 1.02f;
                        // 뒤에서 밀착하며 좌/우로 슬금슬금 돌아나가는 움직임 -> 등지기 선수가 그 방향으로 몸을 옮겨 막아냄!
                        Vector3 orbitTarget = ownerPos + (carrierToMeDir * orbitRadius) + tangent * (_aiShieldOrbitSign * 0.85f);
                        orbitTarget.x = Mathf.Clamp(orbitTarget.x, -ShotCalculator.PitchHalfLength + 2.0f, ShotCalculator.PitchHalfLength - 2.0f);
                        orbitTarget.z = Mathf.Clamp(orbitTarget.z, -ShotCalculator.PitchHalfWidth + 1.8f, ShotCalculator.PitchHalfWidth - 1.8f);
                        orbitTarget.y = 0f;

                        Vector3 toOrbit = orbitTarget - transform.position;
                        toOrbit.y = 0f;
                        if (toOrbit.sqrMagnitude > 0.02f)
                        {
                            Vector3 moveDir = toOrbit.normalized;
                            float moveThrottle = myDistToCarrier > 1.85f ? 0.96f : 0.70f;
                            ApplyMovementFeel(new Vector2(moveDir.x, moveDir.z) * moveThrottle, sprinting: myDistToCarrier > 2.2f, holdBackToGoalC: false, aiTargetGoal, dt);
                        }
                        else
                        {
                            ApplyMovementFeel(Vector2.zero, sprinting: false, holdBackToGoalC: false, aiTargetGoal, dt);
                        }

                        // 두 몸통이 겹쳐 관통하지 않도록 단단한 최소 이격 거리(0.94m) 유지
                        Vector3 postDiff = transform.position - ownerPos;
                        postDiff.y = 0f;
                        float postDist = postDiff.magnitude;
                        if (postDist < 0.94f && postDist > 0.001f)
                        {
                            Vector3 sepPos = ownerPos + (postDiff / postDist) * 0.94f;
                            transform.position = new Vector3(sepPos.x, 0f, sepPos.z);
                        }

                        // 항상 등지기 선수를 바라보며 밀착 압박
                        if (carrierToMe.sqrMagnitude > 0.04f)
                        {
                            Quaternion faceShielder = Quaternion.LookRotation(-carrierToMeDir, Vector3.up);
                            transform.rotation = Quaternion.Slerp(transform.rotation, faceShielder, 1f - Mathf.Exp(-14f * dt));
                        }

                        // 등 뒤에서 주기적으로 피지컬 몸싸움(어깨/가슴 밀기) 경합 시도!
                        if (myDistToCarrier <= 1.54f && _shoulderBargeCooldown <= 0f)
                        {
                            _shoulderBargeCooldown = UnityEngine.Random.Range(0.62f, 0.92f);
                            Vector3 pushDir = -carrierToMeDir;
                            float sideSign = Vector3.Dot(tangent * _aiShieldOrbitSign, transform.right) >= 0f ? 1f : -1f;
                            if (visualRig != null)
                                visualRig.TriggerShoulderBarge(sideSign, 0.40f);

                            float physStat01 = Profile != null ? Mathf.InverseLerp(50f, 99f, Profile.physical) : 0.65f;
                            float aiBargePower = Mathf.Lerp(0.62f, 0.92f, physStat01);
                            owner.ReceivePhysicalBodyContest(this, pushDir, bargePower01: aiBargePower, allowSteal: true);
                        }
                        return;
                    }

                    // 상대 슛/패스 차징(선동작) 포착 시 즉시 거리를 좁혀 블록·태클 진입!
                    bool carrierTelegraph = owner.IsChargingShot || owner.IsChargingPass;

                    // 드리블 중인 상대 옆·대각선 뒤에 밀착했을 때:
                    // 몸통을 뚫는 스탠딩 태클 대신 실제 FIFA 어깨 대 어깨 몸싸움 경합(어깨 비비기 -> 파워 바디체크)!
                    bool shoulderDuelAngle = myDistToCarrier <= 1.65f && frontDot <= 0.45f && !carrierTelegraph;
                    if (shoulderDuelAngle)
                    {
                        Vector3 carrierMoveDir = ownerSpeed > 0.35f ? (ownerVel / ownerSpeed) : owner.transform.forward;
                        Vector3 lateralAxis = new Vector3(-carrierMoveDir.z, 0f, carrierMoveDir.x);
                        float mySide = Vector3.Dot(carrierToMeDir, lateralAxis) >= 0f ? 1f : -1f;
                        // 상대 몸통 중앙이 아닌 어깨 옆(0.96m)으로 바짝 붙어 나란히 달리며 밀어붙임!
                        Vector3 shoulderSpot = ownerPos + carrierMoveDir * 0.22f + lateralAxis * (mySide * 0.96f);
                        shoulderSpot.x = Mathf.Clamp(shoulderSpot.x, -ShotCalculator.PitchHalfLength + 2.0f, ShotCalculator.PitchHalfLength - 2.0f);
                        shoulderSpot.z = Mathf.Clamp(shoulderSpot.z, -ShotCalculator.PitchHalfWidth + 1.8f, ShotCalculator.PitchHalfWidth - 1.8f);
                        shoulderSpot.y = 0f;

                        Vector3 toShoulder = shoulderSpot - transform.position;
                        toShoulder.y = 0f;
                        if (toShoulder.sqrMagnitude > 0.02f)
                        {
                            Vector3 moveDir = toShoulder.normalized;
                            ApplyMovementFeel(new Vector2(moveDir.x, moveDir.z) * 0.96f, sprinting: ownerSpeed > 4.2f, holdBackToGoalC: false, aiTargetGoal, dt);
                        }
                        else
                        {
                            ApplyMovementFeel(new Vector2(carrierMoveDir.x, carrierMoveDir.z) * 0.82f, sprinting: ownerSpeed > 4.2f, holdBackToGoalC: false, aiTargetGoal, dt);
                        }

                        // 밀착 어깨 경합 중 주기적으로 묵직한 어깨 바디체크(Shoulder Barge)로 볼 소유자를 밀어냄!
                        if (myDistToCarrier <= 1.48f && _shoulderBargeCooldown <= 0f)
                        {
                            _shoulderBargeCooldown = UnityEngine.Random.Range(0.64f, 0.96f);
                            Vector3 pushDir = -carrierToMeDir;
                            float bargeSide = Vector3.Dot(pushDir, transform.right) >= 0f ? 1f : -1f;
                            if (visualRig != null)
                                visualRig.TriggerShoulderBarge(bargeSide, 0.40f);

                            float physStat01 = Profile != null ? Mathf.InverseLerp(50f, 99f, Profile.physical) : 0.65f;
                            float aiBargePower = Mathf.Lerp(0.60f, 0.90f, physStat01);
                            owner.ReceivePhysicalBodyContest(this, pushDir, bargePower01: aiBargePower, allowSteal: true);
                        }
                        return;
                    }

                    float baseStandoff = carrierDistToOurGoal < 21.0f
                        ? Mathf.Lerp(1.85f, 1.45f, defStat01)
                        : Mathf.Lerp(2.55f, 1.95f, defStat01);
                    if (carrierTelegraph)
                        baseStandoff = 0.58f;
                    else if (_aiPressStalkTimer > Mathf.Lerp(0.75f, 0.35f, defStat01) && myDistToCarrier < 2.95f)
                        baseStandoff = 0.72f; // 타이밍을 읽고 간격을 좁혀 스텝인!

                    // 커버 섀도우(Cover Shadow): 중거리 접근 시 골문 쪽 길목을 지키면서 1순위 전방 패스각까지 살짝 걸침
                    Vector3 shadowOffset = Vector3.zero;
                    if (!carrierTelegraph && myDistToCarrier > 2.25f && TryFindPrimaryPassThreatDir(owner, out Vector3 passThreatDir))
                    {
                        shadowOffset = passThreatDir * Mathf.Lerp(0.45f, 0.85f, defStat01);
                    }

                    Vector3 containSpot = ownerFuture + toOurGoal * baseStandoff + shadowOffset;
                    containSpot.x = Mathf.Clamp(containSpot.x, -ShotCalculator.PitchHalfLength + 2.5f, ShotCalculator.PitchHalfLength - 2.5f);
                    containSpot.z = Mathf.Clamp(containSpot.z, -ShotCalculator.PitchHalfWidth + 2.0f, ShotCalculator.PitchHalfWidth - 2.0f);
                    containSpot.y = 0f;

                    // 일정 거리(1.5~3.6m) 골사이드에서는 무작정 돌진 대신 안정적인 자키 압박으로 타이밍 계산!
                    bool holdingJockeyDistance = isGoalSide && !isBehindCarrier && myDistToCarrier <= 3.75f && !carrierTelegraph;
                    if (holdingJockeyDistance)
                        _aiPressStalkTimer += dt;
                    else
                        _aiPressStalkTimer = Mathf.Max(0f, _aiPressStalkTimer - dt * 1.4f);

                    Vector3 toSpot = containSpot - transform.position;
                    toSpot.y = 0f;
                    float distToSpot = toSpot.magnitude;
                    if (distToSpot > 0.25f)
                    {
                        Vector3 moveDir = toSpot / distToSpot;
                        bool sprintToRecover = !holdingJockeyDistance || distToSpot > 2.35f || isBehindCarrier;
                        float moveThrottle = holdingJockeyDistance ? Mathf.Clamp(distToSpot / 1.45f, 0.32f, 0.94f) : 0.98f;
                        ApplyMovementFeel(new Vector2(moveDir.x, moveDir.z) * moveThrottle, sprinting: sprintToRecover, holdBackToGoalC: false, aiTargetGoal, dt);
                    }
                    else
                    {
                        ApplyMovementFeel(Vector2.zero, sprinting: false, holdBackToGoalC: false, aiTargetGoal, dt);
                    }

                    // 자키 압박 중에는 시선을 항상 볼 소유자에게 고정해 즉각 대응 준비
                    if (holdingJockeyDistance && carrierToMe.sqrMagnitude > 0.04f)
                    {
                        Quaternion faceOwner = Quaternion.LookRotation(-carrierToMeDir, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, faceOwner, 1f - Mathf.Exp(-14f * dt));
                    }

                    // 정밀 태클 타이밍 계산 (무작위 남발 대신 노출·선동작·충돌각·자키 타이밍 기반!)
                    if (_tackleCooldown <= 0f && _aiTackleReadCooldown <= 0f)
                    {
                        float ballDist = Vector2.Distance(
                            new Vector2(transform.position.x, transform.position.z),
                            new Vector2(ball.transform.position.x, ball.transform.position.z));
                        float closingSpeed = Vector3.Dot(ownerVel, carrierToMeDir);
                        float stalkThreshold = Mathf.Lerp(0.85f, 0.36f, defStat01);

                        // (A) 계산된 슬라이딩 태클: 돌파 가속 중이거나 위험 지역 슛 선동작 시 각도가 맞을 때만 과감히 차단!
                        float nextSlideAllowed = attackingGoalSign > 0 ? _nextBlueAiSlideAllowedTime : _nextRedAiSlideAllowedTime;
                        bool slideWindowReady = Time.time >= nextSlideAllowed;
                        bool inSlideRange = myDistToCarrier >= 2.15f && myDistToCarrier <= 3.60f;
                        bool cleanSlideAngle = frontDot > -0.10f || (carrierDistToOurGoal < 20.0f && frontDot > -0.35f);
                        bool slideTriggerCondition = (owner.IsChargingShot && carrierDistToOurGoal < 25.0f)
                                                  || (ownerSpeed > 5.75f && closingSpeed > 1.8f)
                                                  || (carrierDistToOurGoal < 20.0f && ownerSpeed > 4.6f && !isGoalSide);

                        if (slideWindowReady && inSlideRange && cleanSlideAngle && slideTriggerCondition)
                        {
                            float slideProb = Mathf.Lerp(0.85f, 1.85f, defStat01) * (AssignedSlot.line == PositionLine.Defender ? 1.15f : 0.90f);
                            if (isBehindCarrier) slideProb *= 0.25f;
                            if (UnityEngine.Random.value < dt * slideProb)
                            {
                                float cd = UnityEngine.Random.Range(4.8f, 7.6f);
                                if (attackingGoalSign > 0) _nextBlueAiSlideAllowedTime = Time.time + cd;
                                else _nextRedAiSlideAllowedTime = Time.time + cd;
                                _aiPressStalkTimer = 0f;
                                _aiTackleReadCooldown = 0.55f;
                                PerformTackle(isSlide: true, explicitTarget: owner);
                                return;
                            }
                        }

                        // (B) 정밀 스탠딩 태클: 몸통 뒤에서 뚫는 태클은 차단하고, 정면에서 공이 실제로 노출되었을 때만 정확히 발을 뻗음!
                        bool ballCleanlyAccessible = ballDist <= myDistToCarrier + 0.18f;
                        if (myDistToCarrier <= 2.28f && frontDot > 0.22f && ballCleanlyAccessible)
                        {
                            bool ballExposedInFront = ballDist <= 1.56f && frontDot > 0.25f;
                            bool telegraphWindow = carrierTelegraph && myDistToCarrier <= 2.25f;
                            bool headOnCollisionWindow = closingSpeed >= 2.15f && myDistToCarrier <= 2.08f && frontDot > 0.30f;
                            bool patientJockeyStepIn = _aiPressStalkTimer >= stalkThreshold && myDistToCarrier <= 2.05f;

                            if (ballExposedInFront || telegraphWindow || headOnCollisionWindow || patientJockeyStepIn)
                            {
                                _aiPressStalkTimer = 0f;
                                _aiTackleReadCooldown = 0.48f;
                                PerformTackle(isSlide: false, explicitTarget: owner);
                                return;
                            }
                        }
                    }
                    return;
                }

                // 압박 비담당 수비수/미드필더는 자키 타이머 초기화
                _aiPressStalkTimer = 0f;

                // FIFA [F4] 전원 압박(Team Press) 활성 시: 공 소유자 주변 20m 내 우리 팀 AI가 적극적으로 전방 압박!
                if (_teamPressTimer > 0f && attackingGoalSign > 0)
                {
                    float distOwner = Vector2.Distance(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(owner.transform.position.x, owner.transform.position.z));
                    if (distOwner <= 19.5f)
                    {
                        Vector3 pressSpot = owner.transform.position + new Vector3(-attackingGoalSign * 0.85f, 0f, 0f);
                        MoveTowardsTacticalSpot(pressSpot, owner.transform.position, sprintDistThreshold: 1.5f, speedScale: 1.0f, dt);
                        return;
                    }
                }

                // 2선/주변 수비수·미드필더: 무작정 공을 쫓지 않고 내 수비 구역의 패스 길목 차단 + 침투 러너 선제 마킹!
                if (_offsideTrapTimer <= 0f && TryComputePassLaneBlockSpot(owner, tacticalHome, out Vector3 laneBlockSpot, out bool urgentRunner))
                {
                    float laneSprintDist = urgentRunner ? 3.2f : 5.8f;
                    float laneSpeedScale = urgentRunner ? 0.98f : 0.92f;
                    MoveTowardsTacticalSpot(laneBlockSpot, owner.transform.position, sprintDistThreshold: laneSprintDist, speedScale: laneSpeedScale, dt);
                    return;
                }

                // 차단할 근접 패스 옵션이 없을 때는 수비 대형 유지 & 배후 공간 커버!
                MoveTowardsTacticalSpot(tacticalHome, owner.transform.position, sprintDistThreshold: _offsideTrapTimer > 0f ? 1.5f : 6.5f, speedScale: _offsideTrapTimer > 0f ? 1.0f : 0.90f, dt);
                return;
            }

            _aiPressStalkTimer = 0f;

            // 3. 우리 팀 동료가 공을 가지고 있을 때: Z 선수 부르기 / Q 침투 지시 최우선 실행!
            bool isMidfielderUnit = AssignedSlot.line == PositionLine.Midfielder
                                 || (Profile != null && Profile.positionLine == PositionLine.Midfielder);
            if (myTeamHasBall)
            {
                if (_callShortTimer > 0f && _callShortCaller != null)
                {
                    Vector3 fromCaller = transform.position - _callShortCaller.transform.position;
                    fromCaller.y = 0f;
                    Vector3 pocketDir = fromCaller.sqrMagnitude > 0.04f ? fromCaller.normalized : Vector3.right * attackingGoalSign;
                    Vector3 comeSpot = _callShortCaller.transform.position + pocketDir * 5.0f;
                    comeSpot.x = Mathf.Clamp(comeSpot.x, -ShotCalculator.PitchHalfLength + 4.0f, ShotCalculator.PitchHalfLength - 4.0f);
                    comeSpot.z = Mathf.Clamp(comeSpot.z, -ShotCalculator.PitchHalfWidth + 3.0f, ShotCalculator.PitchHalfWidth - 3.0f);
                    comeSpot.y = 0f;
                    MoveTowardsTacticalSpot(comeSpot, _callShortCaller.transform.position, sprintDistThreshold: 1.5f, speedScale: 1.0f, dt);
                    return;
                }

                if (_qInfiltrateRunTimer > 0f)
                {
                    float runX = Mathf.Clamp(
                        Mathf.Max(_qInfiltrateTarget.x * attackingGoalSign, ball.transform.position.x * attackingGoalSign + 14.0f),
                        -ShotCalculator.PitchHalfLength + 12f,
                        ShotCalculator.PitchHalfLength - 3.2f) * attackingGoalSign;
                    Vector3 liveTarget = new Vector3(runX, 0f, _qInfiltrateTarget.z);
                    MoveTowardsTacticalSpot(liveTarget, aiTargetGoal, sprintDistThreshold: 0.4f, speedScale: 1.0f, dt);
                    return;
                }

                // 미드필더는 공격 전개 시 2선 침투·오버래핑 합류 속도를 높여 활발히 전진!
                float offSprintDist = isMidfielderUnit ? 5.0f : 10.0f;
                float offSpeedScale = isMidfielderUnit ? 0.95f : 0.82f;
                MoveTowardsTacticalSpot(tacticalHome, aiTargetGoal, sprintDistThreshold: offSprintDist, speedScale: offSpeedScale, dt);
                return;
            }

            // 4. 루즈볼 / 패스 비행 중 상황:
            // - 우리 팀 패스가 굴러가는 중에도 [Q] / [Q+S] 침투 명령이 걸려 있으면 침투를 끊지 않고 끝까지 전방 질주!
            bool myTeamInFlight = ball.LastTouchPlayer != null && ball.LastTouchPlayer.attackingGoalSign == attackingGoalSign;
            if (_qInfiltrateRunTimer > 0f && myTeamInFlight)
            {
                float runX = Mathf.Clamp(
                    Mathf.Max(_qInfiltrateTarget.x * attackingGoalSign, ball.transform.position.x * attackingGoalSign + 14.0f),
                    -ShotCalculator.PitchHalfLength + 12f,
                    ShotCalculator.PitchHalfLength - 3.2f) * attackingGoalSign;
                Vector3 liveTarget = new Vector3(runX, 0f, _qInfiltrateTarget.z);
                MoveTowardsTacticalSpot(liveTarget, aiTargetGoal, sprintDistThreshold: 0.4f, speedScale: 1.0f, dt);
                return;
            }

            // 상대가 패스한 공이 내 수비 길목을 스쳐 지나갈 때: 패스 궤적 앞 지점으로 즉시 뛰어들어 적극 인터셉트!
            bool oppPassInFlight = ball.LastTouchPlayer != null && ball.LastTouchPlayer.attackingGoalSign != attackingGoalSign;
            if (oppPassInFlight && ball.HeightAboveGround < 2.25f && TryComputeBallInterceptSpot(out Vector3 passInterceptSpot))
            {
                Vector3 toCut = passInterceptSpot - transform.position;
                toCut.y = 0f;
                if (toCut.sqrMagnitude > 0.04f)
                {
                    Vector3 cutDir = toCut.normalized;
                    ApplyMovementFeel(new Vector2(cutDir.x, cutDir.z), sprinting: true, holdBackToGoalC: false, aiTargetGoal, dt);
                    return;
                }
            }

            // 플레이어가 셀프 플릭(Q/A)한 공은 방해하지 않고, 팀 내 최단거리면 즉시 달려가 회수!
            bool humanPoppedForAcro = ball.IsAirborne && ball.LastTouchPlayer != null && !ball.LastTouchPlayer.isAI && attackingGoalSign == ball.LastTouchPlayer.attackingGoalSign;
            if (!humanPoppedForAcro && IsClosestOnTeamToBall())
            {
                Vector3 dir = ball.transform.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f) dir.Normalize();
                ApplyMovementFeel(new Vector2(dir.x, dir.z) * 0.96f, sprinting: true, holdBackToGoalC: false, aiTargetGoal, dt);
            }
            else
            {
                Vector3 holdSpot = myTeamInFlight ? ComputeDefenderHomePosition(ball.transform.position, teamInPossession: true) : tacticalHome;
                MoveTowardsTacticalSpot(holdSpot, aiTargetGoal, sprintDistThreshold: isMidfielderUnit ? 6.0f : 8.5f, speedScale: isMidfielderUnit ? 0.92f : 0.86f, dt);
            }
        }

        private Vector3 ComputeDefenderHomePosition(Vector3 ballPos, bool teamInPossession)
        {
            // 11 vs 11 랜덤 포메이션 슬롯(AssignedSlot) 기반 유기적 전술 라인 산출!
            float ballProgressAlongAttack = ballPos.x * attackingGoalSign; // -52.5(우리 골문) ~ +52.5(상대 골문)
            float slotBaseDepth = AssignedSlot.normDepthX * (ShotCalculator.PitchHalfLength * 0.74f); // 약 -38.8m ~ +38.8m

            bool isMidfielder = AssignedSlot.line == PositionLine.Midfielder
                             || (Profile != null && Profile.positionLine == PositionLine.Midfielder);
            string midPosCode = Profile != null && !string.IsNullOrEmpty(Profile.positionCode)
                ? Profile.positionCode
                : (AssignedSlot.positionCode ?? string.Empty);
            bool isDefensiveMid = midPosCode == "CDM" || midPosCode == "LDM" || midPosCode == "RDM";
            bool isAttackingOrWideMid = midPosCode == "LM" || midPosCode == "RM" || midPosCode == "CAM" || midPosCode == "LAM" || midPosCode == "RAM";

            float ballShiftFactor = teamInPossession
                ? (isMidfielder ? (isDefensiveMid ? 0.42f : (isAttackingOrWideMid ? 0.58f : 0.52f)) : 0.38f)
                : 0.32f;
            float ballShift = ballProgressAlongAttack * ballShiftFactor;

            float possessionBias;
            float secondLineSurge = 0f;
            if (teamInPossession)
            {
                if (AssignedSlot.line == PositionLine.Forward)
                {
                    possessionBias = 7.5f;
                }
                else if (isMidfielder)
                {
                    if (isDefensiveMid)
                    {
                        possessionBias = 6.5f;
                    }
                    else if (isAttackingOrWideMid)
                    {
                        possessionBias = 11.5f;
                        // 공이 상대 진영으로 올라갈수록 LM/RM/CAM이 측면·하프스페이스·박스 근처까지 자연 2선 침투!
                        secondLineSurge = Mathf.InverseLerp(8.0f, 38.0f, ballProgressAlongAttack) * 7.5f;
                    }
                    else
                    {
                        possessionBias = 9.5f;
                        // LCM/RCM 박스 투 박스 2선 침투 가담 (아크·박스 외곽까지 전진 지원)
                        secondLineSurge = Mathf.InverseLerp(10.0f, 40.0f, ballProgressAlongAttack) * 6.5f;
                    }
                }
                else
                {
                    possessionBias = 2.5f;
                }
            }
            else
            {
                possessionBias = AssignedSlot.line == PositionLine.Defender ? -4.5f : -2.5f;
            }

            // FIFA 실시간 전술 멘탈리티([F1]/[F2]: 초수비 -2 ~ 전원공격 +2) 및 오프사이드 트랩([F3]) 라인 반영!
            float mentalityBias = attackingGoalSign > 0 ? BlueTeamMentality * 5.2f : 0f;
            float offsideTrapPush = (_offsideTrapTimer > 0f && AssignedSlot.line == PositionLine.Defender) ? 8.5f : 0f;

            float maxForwardProgress = (teamInPossession && (AssignedSlot.line == PositionLine.Forward || (isMidfielder && isAttackingOrWideMid)))
                ? (ShotCalculator.PitchHalfLength - 6.5f)
                : (ShotCalculator.PitchHalfLength - 9.0f);

            float targetAttackProgress = Mathf.Clamp(
                slotBaseDepth + ballShift + possessionBias + secondLineSurge + mentalityBias + offsideTrapPush,
                -ShotCalculator.PitchHalfLength + 8.5f,
                maxForwardProgress);

            // 수비 시에도 공격수(Forward)는 하프라인 부근 이상에서 역습 대기, 미드필더(LM/RM/CM/CAM 등)는 수비 라인 앞 중원 블록 유지!
            bool stayUpfieldAttacker = AssignedSlot.line == PositionLine.Forward
                                    || tacticalRole == TacticalRole.Striker
                                    || (Profile != null && Profile.positionLine == PositionLine.Forward);
            if (!teamInPossession && stayUpfieldAttacker)
                targetAttackProgress = Mathf.Max(targetAttackProgress, -3.5f);
            else if (isMidfielder)
            {
                float midFloor = isDefensiveMid ? -24.0f : -18.5f;
                targetAttackProgress = Mathf.Max(targetAttackProgress, midFloor);
            }

            float homeX = attackingGoalSign * targetAttackProgress;
            // normLaneZ: 음수 = 좌측(LW/LM/LCB), 양수 = 우측(RW/RM/RCB).
            // 블루(+X 공격) 기준 좌측 = +Z(화면 위), 우측 = -Z(화면 아래)이므로 -normLaneZ * attackingGoalSign!
            float baseLaneZ = -AssignedSlot.normLaneZ * (ShotCalculator.PitchHalfWidth * 0.72f) * attackingGoalSign;
            float homeZ = Mathf.Clamp(
                baseLaneZ + ballPos.z * 0.25f,
                -ShotCalculator.PitchHalfWidth + 5.0f,
                ShotCalculator.PitchHalfWidth - 5.0f);

            return new Vector3(homeX, 0f, homeZ);
        }

        private void MoveTowardsTacticalSpot(Vector3 targetSpot, Vector3 goalCenter, float sprintDistThreshold, float speedScale, float dt)
        {
            Vector3 diff = targetSpot - transform.position;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist < 0.65f)
            {
                ApplyMovementFeel(Vector2.zero, sprinting: false, holdBackToGoalC: false, goalCenter, dt);
                // 정지 대기 중에는 공 방향 주시
                if (ball != null)
                {
                    Vector3 lookBall = ball.transform.position - transform.position;
                    lookBall.y = 0f;
                    if (lookBall.sqrMagnitude > 0.04f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookBall.normalized), dt * 8f);
                }
                return;
            }

            Vector3 dir = diff / dist;
            float throttle = Mathf.Clamp01(dist / 2.5f) * speedScale;
            ApplyMovementFeel(new Vector2(dir.x, dir.z) * throttle, sprinting: dist > sprintDistThreshold, holdBackToGoalC: false, goalCenter, dt);
        }

        /// <summary>
        /// 상대 AI 볼 소유자가 수비수(특히 플레이어)가 가까이 다가왔을 때:
        /// 패스만 돌리지 않고 1순위로 현란한 방향 전환 꺾기 드리블(사이드스텝·바디페인트) 및 치고 달리기로 직접 수비수를 제치며 돌파!
        /// (패스는 2명 이상에게 완전히 막혔거나 드리블 쿨타임 중 코앞에 몰렸을 때만 간헐적으로 수행)
        /// </summary>
        private bool TryHandleAIPressureDribbleOrPass(float dt, Vector3 aiTargetGoal)
        {
            if (opponents == null || opponents.Count == 0)
                return false;

            SoccerPlayerController closestThreat = null;
            float closestDist = float.MaxValue;
            int nearbyPressCount = 0;

            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null) continue;

                float d = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(opp.transform.position.x, opp.transform.position.z));

                Vector3 oppToMe = transform.position - opp.transform.position;
                oppToMe.y = 0f;
                float closingSpeed = oppToMe.sqrMagnitude > 0.01f
                    ? Vector3.Dot(opp.PlanarVelocity, oppToMe.normalized)
                    : 0f;
                float effectiveDist = d - Mathf.Clamp(closingSpeed * 0.16f, 0f, 1.50f);

                if (effectiveDist < 5.2f)
                    nearbyPressCount++;

                if (effectiveDist < closestDist)
                {
                    closestDist = effectiveDist;
                    closestThreat = opp;
                }
            }

            // 현재 탈압박 방향 전환 드리블(Juke/Cut/Knock-On)이 진행 중인 경우:
            // 수비수의 실시간 움직임과 경기장 라인 경계를 동시에 고려해 안쪽으로 파고들며 제침!
            if (_aiEvasiveDribbleTimer > 0f)
            {
                if (_aiEvasiveDribbleDir.sqrMagnitude < 0.01f)
                    _aiEvasiveDribbleDir = new Vector3(attackingGoalSign, 0f, 0f);

                // 다가오는 수비수가 내 진로를 다시 막으려 하면 실시간으로 반대 대각선 각도를 더 날카롭게 꺾음
                if (closestThreat != null && closestDist < 3.6f)
                {
                    Vector3 liveCut = ComputeBestEvasiveDribbleDirection(closestThreat, aiTargetGoal);
                    _aiEvasiveDribbleDir = Vector3.Slerp(_aiEvasiveDribbleDir, liveCut, dt * 8.5f).normalized;
                }

                // 라인 근처로 몰리면 자동으로 안쪽으로 방향을 꺾고 과속 관성을 줄여 어이없는 아웃 방지!
                _aiEvasiveDribbleDir = ApplyAIPitchBoundarySteering(_aiEvasiveDribbleDir, out bool evadingNearEdge);

                float topSpeed = Profile != null ? Profile.EffectiveTopSpeed : 8.2f;
                float speedMul = evadingNearEdge ? 0.88f : 1.16f;
                Vector3 burstVel = _aiEvasiveDribbleDir * (topSpeed * speedMul);
                _planarVelocity = Vector3.MoveTowards(_planarVelocity, burstVel, (evadingNearEdge ? 42f : 32f) * dt);
                MovePlanarWithBounds(_planarVelocity * dt);

                if (_aiEvasiveDribbleDir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_aiEvasiveDribbleDir, Vector3.up), dt * 18f);

                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(_planarVelocity, !evadingNearEdge, dt);

                return true;
            }

            if (closestThreat == null || closestDist > 5.6f)
                return false;

            // 라인 바로 옆/코너 구석에 몰린 상태에서 압박당하면 무리하게 밖으로 꺾지 말고 먼저 안전한 동료 패스/크로스 검토!
            float curMarginZ = ShotCalculator.PitchHalfWidth - Mathf.Abs(transform.position.z);
            float curAtkMarginX = ShotCalculator.PitchHalfLength - (transform.position.x * attackingGoalSign);
            float curOwnMarginX = ShotCalculator.PitchHalfLength + (transform.position.x * attackingGoalSign);
            bool pinnedNearLine = curMarginZ < 4.2f || curAtkMarginX < 6.2f || curOwnMarginX < 6.2f;

            if (pinnedNearLine && _passCooldown <= 0f && _aiBallHoldTimer >= 0.42f && closestDist < 4.4f)
            {
                if (curAtkMarginX < 8.5f && Mathf.Abs(transform.position.z) > 9.0f && UnityEngine.Random.value < 0.55f)
                {
                    ExecuteSmartAICross();
                    return true;
                }

                SoccerPlayerController escapeMate = FindOpenTeammateUnderPressure(closestThreat);
                if (escapeMate != null && UnityEngine.Random.value < 0.72f)
                {
                    ExecuteSmartAITeamPass(escapeMate);
                    return true;
                }
            }

            // 압박을 받는 상황에서 먼저 포지션·패스 능력치에 따라 빈 동료에게 패스할지, 직접 제칠지 균형 있게 판단!
            PositionLine myLine = Profile != null ? Profile.positionLine : AssignedSlot.line;
            float passBias01 = Profile != null ? Mathf.InverseLerp(65f, 99f, Profile.passing) : 0.55f;
            float pressurePassChance = myLine == PositionLine.Defender
                ? Mathf.Lerp(0.62f, 0.80f, passBias01)
                : (myLine == PositionLine.Midfielder
                    ? Mathf.Lerp(0.50f, 0.72f, passBias01)
                    : Mathf.Lerp(0.32f, 0.50f, passBias01));
            if (nearbyPressCount >= 2)
                pressurePassChance = Mathf.Min(0.86f, pressurePassChance + 0.28f);

            if (_passCooldown <= 0f && _aiBallHoldTimer >= 0.48f && closestDist <= 4.8f && UnityEngine.Random.value < dt * (2.6f * pressurePassChance))
            {
                SoccerPlayerController openMate = FindOpenTeammateUnderPressure(closestThreat);
                if (openMate != null)
                {
                    ExecuteSmartAITeamPass(openMate);
                    return true;
                }
            }

            // [1순위-B] 순간 탈압박 드리블 돌파! (측면 급격한 방향 꺾기 바디페인트 & 치고 달리기 가속 돌파)
            if (_aiEvasiveDribbleCooldown <= 0f && closestDist <= 5.2f)
            {
                // 드리블 쿨타임 진입 시에도 수비수·미드필더나 2인 포위 상황에서는 일정 확률로 패스 우선 선택!
                if (_passCooldown <= 0f && _aiBallHoldTimer >= 0.55f && UnityEngine.Random.value < pressurePassChance * 0.75f)
                {
                    SoccerPlayerController openMate = FindOpenTeammateUnderPressure(closestThreat);
                    if (openMate != null)
                    {
                        ExecuteSmartAITeamPass(openMate);
                        return true;
                    }
                }

                Vector3 jukeDir = ComputeBestEvasiveDribbleDirection(closestThreat, aiTargetGoal);
                jukeDir = ApplyAIPitchBoundarySteering(jukeDir, out bool jukeNearEdge);
                _aiEvasiveDribbleDir = jukeDir;
                _aiEvasiveDribbleTimer = UnityEngine.Random.Range(jukeNearEdge ? 0.36f : 0.48f, jukeNearEdge ? 0.54f : 0.74f);
                _aiEvasiveDribbleCooldown = UnityEngine.Random.Range(1.25f, 2.15f);

                float topSpeed = Profile != null ? Profile.EffectiveTopSpeed : 8.2f;

                // 치고 달리기(Knock-On)는 전방 8.5m 착지 지점이 라인 안쪽 여유 공간일 때만 실행 (라인 밖으로 공 차버리기 방지!)
                Vector3 knockLanding = transform.position + jukeDir * 8.5f;
                bool knockSafeInBounds = Mathf.Abs(knockLanding.x) < (ShotCalculator.PitchHalfLength - 6.5f)
                                      && Mathf.Abs(knockLanding.z) < (ShotCalculator.PitchHalfWidth - 6.0f);

                float openSpaceScore = EvaluateDribbleEscapeDirection(jukeDir);
                if (!jukeNearEdge && knockSafeInBounds && openSpaceScore > 5.2f && _flickCooldown <= 0f && UnityEngine.Random.value < 0.32f)
                {
                    _flickCooldown = 0.75f;
                    ball.ReleaseFromOwner(this, 0.06f);
                    ball.Rb.linearVelocity = jukeDir * (topSpeed * 1.18f) + Vector3.up * 0.30f;
                    _planarVelocity = jukeDir * (topSpeed * 1.22f);
                }
                else
                {
                    // 발밑에 공을 붙인 채 순간 안쪽으로 툭 꺾어 수비수를 제치는 팬텀/사이드스텝 드리블!
                    _planarVelocity = jukeDir * (topSpeed * (jukeNearEdge ? 0.90f : 1.18f));
                }

                transform.rotation = Quaternion.LookRotation(jukeDir, Vector3.up);

                // 수비수가 코앞(2.8m 이내)에서 태클로 들어올 때 점프로 태클을 뛰어넘으며 돌파!
                if (closestDist < 2.85f && _jumpHeightOffset <= 0.02f && UnityEngine.Random.value < 0.30f)
                {
                    TriggerManualJump();
                }

                MovePlanarWithBounds(_planarVelocity * dt);
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(_planarVelocity, !jukeNearEdge, dt);
                return true;
            }

            // [2순위] 탈압박 쿨타임 중 압박받거나 포위되었을 때는 지체 없이 빈 동료에게 패스 연결!
            if (_passCooldown <= 0f && _aiBallHoldTimer >= 0.72f && (nearbyPressCount >= 2 || closestDist < 3.45f))
            {
                SoccerPlayerController openMate = FindOpenTeammateUnderPressure(closestThreat);
                if (openMate != null && UnityEngine.Random.value < dt * 2.65f)
                {
                    ExecuteSmartAITeamPass(openMate);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 상대 AI 팀의 유기적 패스 빌드업(수비→미드필드→공격수 연계 · 좌우 전환 · 2대1 주고 뛰기 · 로빙 스루패스):
        /// 혼자서만 끝까지 드리블하지 않고 포지션과 패스 능력치에 맞게 자연스럽게 동료에게 패스!
        /// </summary>
        private bool TryExecuteAITeamBuildUpPass(float dt, SoccerPlayerController pressingOpp)
        {
            if (_passCooldown > 0f)
                return false;

            PositionLine myLine = Profile != null ? Profile.positionLine : AssignedSlot.line;
            float passStat01 = Profile != null ? Mathf.InverseLerp(65f, 99f, Profile.passing) : 0.55f;

            // 포지션별 프로 수준 패스 빌드업 리듬 (수비수 빠른 배급 · 미드필더 템포 조절 · 공격수 원투/연계!)
            float minHoldTime = myLine == PositionLine.Defender
                ? 0.50f
                : (myLine == PositionLine.Midfielder ? 0.66f : 0.92f);
            if (_aiBallHoldTimer < minHoldTime)
                return false;

            // 골문 바로 앞(14m 이내) 1:1 슈팅 찬스에서는 패스보다 마무리 우선!
            float distToGoal = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(attackingGoalSign * ShotCalculator.PitchHalfLength, 0f));
            if (distToGoal < 14.0f && myLine == PositionLine.Forward)
                return false;

            float baseRate = myLine == PositionLine.Defender
                ? Mathf.Lerp(1.65f, 2.45f, passStat01)
                : (myLine == PositionLine.Midfielder
                    ? Mathf.Lerp(1.30f, 2.15f, passStat01)
                    : Mathf.Lerp(0.75f, 1.30f, passStat01));

            // 볼을 오래 끌수록 패스 확률 점진 증가 (불필요한 개인 드리블 고립 방지!)
            float holdUrgency = 1f + Mathf.Clamp01((_aiBallHoldTimer - minHoldTime) / 1.8f) * 1.65f;
            if (UnityEngine.Random.value >= dt * baseRate * holdUrgency)
                return false;

            SoccerPlayerController openMate = FindOpenTeammateUnderPressure(pressingOpp);
            if (openMate == null)
                return false;

            float forwardGain = (openMate.transform.position.x - transform.position.x) * attackingGoalSign;
            // 공격수는 비압박 상태에서 굳이 너무 뒤로만 백패스하지 않고 전진/측면 연계 우선
            if (myLine == PositionLine.Forward && pressingOpp == null && forwardGain < -7.5f)
                return false;

            ExecuteSmartAITeamPass(openMate);
            return true;
        }

        private float ComputeGroundPassLaneClearance(SoccerPlayerController mate)
        {
            if (mate == null || opponents == null || opponents.Count == 0)
                return 99f;

            Vector2 a = new Vector2(transform.position.x, transform.position.z);
            Vector2 b = new Vector2(mate.transform.position.x, mate.transform.position.z);
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 4.0f) return 99f;

            float minClearance = 99f;
            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null || opp.IsSentOff) continue;
                Vector2 p = new Vector2(opp.transform.position.x, opp.transform.position.z);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                if (t < 0.10f || t > 0.90f) continue;
                Vector2 closest = a + ab * t;
                float d = (p - closest).magnitude;
                if (d < minClearance)
                    minClearance = d;
            }
            return minClearance;
        }

        private bool IsDirectGroundPassLaneCrowded(SoccerPlayerController mate)
        {
            return ComputeGroundPassLaneClearance(mate) < 2.65f;
        }

        private bool IsTeammateCurrentlyOffside(SoccerPlayerController mate)
        {
            if (mate == null || ball == null || opponents == null || opponents.Count == 0)
                return false;

            float mateAtkX = mate.transform.position.x * attackingGoalSign;
            if (mateAtkX <= 0.15f)
                return false; // 자기 진영에서는 오프사이드 없음

            float ballAtkX = ball.transform.position.x * attackingGoalSign;
            if (mateAtkX <= ballAtkX + 0.15f)
                return false; // 공보다 뒤에 있으면 온사이드

            // 상대 골키퍼가 최후방(골라인 근처)에 있다고 가정하므로 필드 상대 중 가장 깊숙한 수비수가 최종 2번째 상대 선수!
            float deepestFieldDefAtkX = -999f;
            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null || opp.IsSentOff) continue;
                float oppAtkX = opp.transform.position.x * attackingGoalSign;
                if (oppAtkX > deepestFieldDefAtkX)
                    deepestFieldDefAtkX = oppAtkX;
            }

            if (deepestFieldDefAtkX < -500f)
                return false;

            return mateAtkX > deepestFieldDefAtkX + 0.12f;
        }

        /// <summary>
        /// AI 측면 크로스 통합 실행: 위치와 상황에 따라 [A] 일반 하이 크로스 / [Z+A] 낮고 빠른 땅볼 크로스 / [Q+A] 얼리 크로스를 고르게 구사!
        /// </summary>
        private void ExecuteSmartAICross(SoccerPlayerController targetMate = null)
        {
            float myAtkX = transform.position.x * attackingGoalSign;
            bool inEarlyCrossZone = myAtkX >= 14.0f && myAtkX < 34.0f;
            float roll = UnityEngine.Random.value;

            if (inEarlyCrossZone && roll < 0.62f)
            {
                // [Q+A] 얼리 크로스
                ExecuteOpenPlayCross(targetMate, forceBoxCross: true, isLowDrivenCross: false, isEarlyCross: true);
            }
            else if (roll < 0.46f)
            {
                // [Z+A] 낮고 빠른 땅볼 크로스
                ExecuteOpenPlayCross(targetMate, forceBoxCross: true, isLowDrivenCross: true, isEarlyCross: false);
            }
            else
            {
                // [A] 정통 하이 크로스
                ExecuteOpenPlayCross(targetMate, forceBoxCross: true, isLowDrivenCross: false, isEarlyCross: false);
            }
        }

        /// <summary>
        /// AI 전술 패스 풀 레퍼토리: 오프사이드 라인과 패스 길목 여유폭을 정밀 판독해
        /// [S] 일반 땅볼 / [Z+S] 강한 땅볼 / [Q+S] 2대1 패스 / [W] 스루 / [Z+W] 강한 스루 / [Q+W] 로빙 스루 / [A] 로빙 전환·크로스 / [Z+A] 땅볼 크로스 / [Q+A] 얼리 크로스를 프로 수준으로 구사!
        /// </summary>
        private void ExecuteSmartAITeamPass(SoccerPlayerController mate)
        {
            if (mate == null) return;

            float dist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(mate.transform.position.x, mate.transform.position.z));
            float myAtkX = transform.position.x * attackingGoalSign;
            float mateAtkX = mate.transform.position.x * attackingGoalSign;
            float forwardGain = mateAtkX - myAtkX;
            float lateralSpan = Mathf.Abs(mate.transform.position.z - transform.position.z);
            float mateRoomAhead = (ShotCalculator.PitchHalfLength - 6.0f) - mateAtkX;
            bool amWide = Mathf.Abs(transform.position.z) >= 10.5f;
            bool mateInBox = mateAtkX >= (ShotCalculator.PitchHalfLength - 18.5f) && Mathf.Abs(mate.transform.position.z) <= 16.0f;
            float laneClearance = ComputeGroundPassLaneClearance(mate);
            bool laneTight = laneClearance < 2.65f;
            bool laneBlocked = laneClearance < 1.85f;
            int passStat = Profile != null ? Profile.passing : 78;
            PositionLine myLine = Profile != null ? Profile.positionLine : AssignedSlot.line;

            // 1) [A / Z+A / Q+A] 측면 공격 지역에서 박스 안 동료에게 올리는 크로스 (얼리/땅볼/하이 크로스 정밀 선택)
            if (amWide && myAtkX >= 15.0f && mateInBox && dist >= 11.0f && (laneTight || UnityEngine.Random.value < 0.78f))
            {
                ExecuteSmartAICross(mate);
                return;
            }

            // 2) [A] 미드필드·수비 진영에서 반대편 빈 측면으로 크게 전환하는 로빙 롱패스
            if (myAtkX < 20.0f && dist >= 20.0f && lateralSpan >= 15.0f && (laneTight || UnityEngine.Random.value < 0.48f))
            {
                ExecuteOpenPlayCross(mate, forceBoxCross: false, isLowDrivenCross: false, isEarlyCross: false);
                return;
            }

            // 3) [Q+W] 수비 뒷공간을 넘기는 로빙 스루패스 (땅볼 길목이 막혔거나 뒷공간 침투 시 최우선 활용!)
            if (dist >= 15.0f && dist <= 38.0f && forwardGain > 6.5f && mateRoomAhead > 6.0f)
            {
                float lobChance = laneBlocked
                    ? 0.82f
                    : (laneTight ? 0.56f : (passStat >= 84 ? 0.30f : 0.18f));
                if (UnityEngine.Random.value < lobChance)
                {
                    ExecuteLobbedThroughPass(mate);
                    return;
                }
            }

            // 4) [W] 일반 스루패스 / [Z+W] 강한 스루패스 — 앞 공간과 패스 각도가 확실히 열려 있을 때 날카롭게 찔러줌!
            bool canThrough = !laneBlocked && forwardGain > 6.0f && mateRoomAhead > 6.5f && (dist >= 11.5f || mate.IsSprintingNow);
            float throughChance = mate.IsSprintingNow ? 0.42f : 0.28f;
            if (canThrough && UnityEngine.Random.value < throughChance)
            {
                bool drivenThrough = (dist >= 16.5f || laneTight) && UnityEngine.Random.value < 0.52f;
                ExecuteGroundPass(mate, isThroughPass: true, isDriven: drivenThrough, isOneTwo: false);
                return;
            }

            // 5) 발밑 땅볼 패스 계열: [Q+S] 2대1 주고 뛰기 / [Z+S] 강한 땅볼 패스 / [S] 일반 땅볼 패스!
            bool inBuildUpOrAtk = myAtkX > -14.0f;
            if (inBuildUpOrAtk && myLine != PositionLine.Defender && dist >= 5.0f && dist <= 21.0f && UnityEngine.Random.value < 0.36f)
            {
                bool drivenOneTwo = (dist >= 14.5f || laneTight) && UnityEngine.Random.value < 0.42f;
                ExecuteGroundPass(mate, isThroughPass: false, isDriven: drivenOneTwo, isOneTwo: true);
                return;
            }

            // [Z+S] 강한 땅볼 패스 (중장거리 또는 좁은 수비 틈 관통) vs [S] 깔끔한 일반 땅볼 패스
            bool isDrivenGround = (dist >= 14.0f || laneTight) && UnityEngine.Random.value < (laneTight ? 0.72f : 0.48f);
            ExecuteGroundPass(mate, isThroughPass: false, isDriven: isDrivenGround, isOneTwo: false);
        }

        private Vector3 ComputeBestEvasiveDribbleDirection(SoccerPlayerController threat, Vector3 aiTargetGoal)
        {
            Vector3 toGoal = aiTargetGoal - transform.position;
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f)
                toGoal = new Vector3(attackingGoalSign, 0f, 0f);
            toGoal.Normalize();

            Vector3 toThreat = threat.transform.position - transform.position;
            toThreat.y = 0f;
            if (toThreat.sqrMagnitude < 0.001f)
                toThreat = toGoal;
            toThreat.Normalize();

            // 수비수 기준 좌/우 대각선 + 경기장 중앙/안쪽 컷인·백턴까지 5개 후보를 비교해 라인 밖 탈출 방지!
            Vector3 awayFromThreat = -toThreat;
            Vector3 perpLeft = new Vector3(-toThreat.z, 0f, toThreat.x);
            Vector3 perpRight = new Vector3(toThreat.z, 0f, -toThreat.x);
            float inwardSignZ = transform.position.z >= 0f ? -1f : 1f;
            Vector3 toPitchCenter = (new Vector3(transform.position.x * 0.65f, 0f, 0f) - transform.position);
            toPitchCenter.y = 0f;
            if (toPitchCenter.sqrMagnitude < 0.01f) toPitchCenter = new Vector3(attackingGoalSign, 0f, inwardSignZ);
            toPitchCenter.Normalize();

            Vector3 optionA = (toGoal * 0.55f + perpLeft * 0.95f + awayFromThreat * 0.30f).normalized;
            Vector3 optionB = (toGoal * 0.55f + perpRight * 0.95f + awayFromThreat * 0.30f).normalized;
            Vector3 optionC = (toPitchCenter * 0.90f + toGoal * 0.35f).normalized;
            Vector3 optionD = new Vector3(attackingGoalSign * 0.65f, 0f, inwardSignZ * 0.76f).normalized;
            Vector3 optionE = new Vector3(-attackingGoalSign * 0.45f, 0f, inwardSignZ * 0.89f).normalized;

            Vector3 bestDir = optionA;
            float bestScore = EvaluateDribbleEscapeDirection(optionA);

            float sB = EvaluateDribbleEscapeDirection(optionB);
            if (sB > bestScore) { bestScore = sB; bestDir = optionB; }
            float sC = EvaluateDribbleEscapeDirection(optionC);
            if (sC > bestScore) { bestScore = sC; bestDir = optionC; }
            float sD = EvaluateDribbleEscapeDirection(optionD);
            if (sD > bestScore) { bestScore = sD; bestDir = optionD; }
            float sE = EvaluateDribbleEscapeDirection(optionE);
            if (sE > bestScore) { bestDir = optionE; }

            return ApplyAIPitchBoundarySteering(bestDir, out _);
        }

        private float EvaluateDribbleEscapeDirection(Vector3 candidateDir)
        {
            Vector3 samplePos = transform.position + candidateDir * 4.0f;
            Vector3 farPos = transform.position + candidateDir * 7.2f;

            // 1) 터치라인/골라인 근접·이탈 시 강한 페널티 (라인 밖으로 스스로 나가는 선택을 확실히 억제!)
            float marginZ = Mathf.Min(
                ShotCalculator.PitchHalfWidth - Mathf.Abs(samplePos.z),
                ShotCalculator.PitchHalfWidth - Mathf.Abs(farPos.z) + 1.4f);
            float marginX = Mathf.Min(
                ShotCalculator.PitchHalfLength - Mathf.Abs(samplePos.x),
                ShotCalculator.PitchHalfLength - Mathf.Abs(farPos.x) + 1.4f);

            float score = Mathf.Min(marginZ, 11f) * 0.85f + Mathf.Min(marginX, 11f) * 0.55f;
            if (marginZ < 4.5f)
                score -= (4.5f - marginZ) * 6.5f;
            if (marginZ < 1.2f)
                score -= 36.0f;
            if (marginX < 5.0f)
                score -= (5.0f - marginX) * 6.5f;
            if (marginX < 1.5f)
                score -= 36.0f;

            // 2) 공격 전진성 보너스
            score += (candidateDir.x * attackingGoalSign) * 3.2f;

            // 3) 주변 모든 상대 수비수들과의 이격 거리 점수
            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null) continue;
                Vector3 oppFuture = opp.transform.position + opp.PlanarVelocity * 0.25f;
                float d = Vector2.Distance(new Vector2(samplePos.x, samplePos.z), new Vector2(oppFuture.x, oppFuture.z));
                if (d < 5.5f)
                    score -= (5.5f - d) * 3.2f;
            }

            return score;
        }

        /// <summary>
        /// AI 볼 소유자가 터치라인·골라인에 가까워질 때 라인 바깥 방향 성분을 자연스럽게 억제하고
        /// 경기장 안쪽(측면 컷인·중앙 복귀)으로 조향해 멍청한 자발적 라인 아웃을 크게 줄임.
        /// (강제 투명 벽은 두지 않아 태클·강한 관성 시에는 자연스럽게 아웃 발생 가능!)
        /// </summary>
        private Vector3 ApplyAIPitchBoundarySteering(Vector3 desiredDir, out bool nearEdge)
        {
            nearEdge = false;
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude < 0.0001f)
                desiredDir = new Vector3(attackingGoalSign, 0f, 0f);
            else
                desiredDir.Normalize();

            Vector3 pos = transform.position;
            float marginZ = ShotCalculator.PitchHalfWidth - Mathf.Abs(pos.z);
            float atkProgressX = pos.x * attackingGoalSign;
            float attackMarginX = ShotCalculator.PitchHalfLength - atkProgressX;
            float ownMarginX = ShotCalculator.PitchHalfLength + atkProgressX;

            Vector3 dir = desiredDir;

            // 1) 터치라인(±34m) 근접 시 바깥 Z 성분 억제 + 안쪽 조향
            if (marginZ < 5.8f)
            {
                float zSign = pos.z >= 0f ? 1f : -1f;
                float t = Mathf.InverseLerp(5.8f, 1.4f, marginZ); // 0(여유) ~ 1(라인 직전)
                if (marginZ < 3.8f)
                    nearEdge = true;

                if (dir.z * zSign > 0f)
                    dir.z *= (1f - t);

                // 안쪽(-zSign)으로 자연스럽게 방향 틀기
                dir.z -= zSign * Mathf.Lerp(0.18f, 1.35f, t * t);
            }

            // 2) 공격 골라인(+52.5m) 근접 시 골대 바깥 구간에서는 골문 안쪽(중앙/컷백)으로 꺾기
            if (attackMarginX < 7.8f)
            {
                bool outsideGoalMouth = Mathf.Abs(pos.z) > (ShotCalculator.GoalHalfWidth - 0.55f);
                if (outsideGoalMouth || attackMarginX < 4.2f)
                {
                    float t = Mathf.InverseLerp(7.8f, 1.8f, attackMarginX);
                    if (attackMarginX < 4.6f)
                        nearEdge = true;

                    if (dir.x * attackingGoalSign > 0f)
                        dir.x *= (1f - t);

                    // 골라인 직전이면 살짝 안쪽으로 되돌리며 중앙(Z=0)으로 컷인!
                    if (attackMarginX < 4.2f)
                        dir.x -= attackingGoalSign * Mathf.Lerp(0.15f, 0.85f, t);

                    float toCenterZ = pos.z > 0.4f ? -1f : (pos.z < -0.4f ? 1f : 0f);
                    if (Mathf.Abs(toCenterZ) > 0.1f)
                        dir.z += toCenterZ * Mathf.Lerp(0.30f, 1.25f, t);
                }
            }

            // 3) 우리 골라인(-52.5m) 근접 시 뒤로 드리블해 코너킥/자책 위기 만드는 행동 방지
            if (ownMarginX < 6.8f)
            {
                float t = Mathf.InverseLerp(6.8f, 2.0f, ownMarginX);
                if (ownMarginX < 4.2f)
                    nearEdge = true;

                if (dir.x * attackingGoalSign < 0f)
                    dir.x *= (1f - t);
                dir.x += attackingGoalSign * Mathf.Lerp(0.25f, 1.25f, t);
            }

            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = new Vector3(attackingGoalSign * 0.5f, 0f, pos.z >= 0f ? -0.86f : 0.86f);
            return dir.normalized;
        }

        private SoccerPlayerController FindOpenTeammateUnderPressure(SoccerPlayerController pressingOpp)
        {
            if (teammates == null || teammates.Count == 0)
                return null;

            SoccerPlayerController bestMate = null;
            float bestScore = -999f;

            Vector3 toPresserDir = Vector3.zero;
            float presserDist = 999f;
            if (pressingOpp != null)
            {
                Vector3 diffP = pressingOpp.transform.position - transform.position;
                diffP.y = 0f;
                presserDist = diffP.magnitude;
                if (presserDist > 0.01f)
                    toPresserDir = diffP / presserDist;
            }

            float myAtkX = transform.position.x * attackingGoalSign;

            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this || mate.IsSentOff) continue;

                // 오프사이드 위치에 서 있는 동료에게 무작정 패스해 턴오버하는 실수 방지!
                if (IsTeammateCurrentlyOffside(mate))
                    continue;

                Vector3 toMate = mate.transform.position - transform.position;
                toMate.y = 0f;
                float dist = toMate.magnitude;
                if (dist < 4.2f || dist > 48.0f) continue;

                Vector3 dirToMate = toMate / dist;

                // 압박해 들어오는 수비수가 패스 길목을 정면으로 가로막고 있으면 제외
                if (pressingOpp != null && dist > presserDist)
                {
                    float blockAngle = Vector3.Angle(toPresserDir, dirToMate);
                    if (blockAngle < 24f)
                        continue;
                }

                // 패스 받을 동료 주변의 상대 수비수 마킹 거리 확인
                float minOppDistToMate = 99f;
                for (int j = 0; j < opponents.Count; j++)
                {
                    SoccerPlayerController opp = opponents[j];
                    if (opp == null || opp.IsSentOff) continue;
                    float dOpp = Vector2.Distance(
                        new Vector2(mate.transform.position.x, mate.transform.position.z),
                        new Vector2(opp.transform.position.x, opp.transform.position.z));
                    if (dOpp < minOppDistToMate)
                        minOppDistToMate = dOpp;
                }

                if (minOppDistToMate < 2.4f)
                    continue;

                // 전체 상대 수비수 기준 실제 땅볼 패스 길목 여유폭 정밀 평가!
                float laneClearance = ComputeGroundPassLaneClearance(mate);
                float mateAtkX = mate.transform.position.x * attackingGoalSign;
                float forwardGain = mateAtkX - myAtkX;
                float lateralSpan = Mathf.Abs(mate.transform.position.z - transform.position.z);
                bool validAerialOption = dist >= 15.0f && minOppDistToMate >= 3.6f && (forwardGain > 6.5f || lateralSpan >= 15.0f);

                // 땅볼 패스 길목이 수비수 발에 완전히 막혀 있고 로빙/전환 옵션도 안 되면 패스 차단 방지!
                if (laneClearance < 1.55f && !validAerialOption)
                    continue;

                float laneScore = laneClearance >= 3.2f
                    ? 4.6f
                    : (laneClearance >= 2.1f ? 2.2f : (validAerialOption ? 0.4f : -4.5f));

                float spaceScore = Mathf.Min(minOppDistToMate, 14f) * 1.40f;
                float distPenalty = Mathf.Abs(dist - 15.5f) * 0.14f;

                // 프로 전술 가중치: 전방 침투/박스 안 프리 공격수/반대편 빈 측면 전환에 높은 점수 부여!
                bool mateInBox = mateAtkX >= (ShotCalculator.PitchHalfLength - 18.5f) && Mathf.Abs(mate.transform.position.z) <= 15.5f;
                float boxThreatBonus = mateInBox ? 5.2f : 0f;
                float strikerBonus = (mate.tacticalRole == TacticalRole.Striker || (mate.Profile != null && mate.Profile.positionLine == PositionLine.Forward)) ? 2.6f : 0f;
                float runBonus = (mate.IsSprintingNow && forwardGain > 4.0f) ? 2.4f : 0f;
                float switchBonus = (lateralSpan >= 16.0f && minOppDistToMate >= 5.5f && myAtkX > -18.0f) ? 2.2f : 0f;

                float totalScore = spaceScore + laneScore + forwardGain * 0.36f + boxThreatBonus + strikerBonus + runBonus + switchBonus - distPenalty;
                if (totalScore > bestScore)
                {
                    bestScore = totalScore;
                    bestMate = mate;
                }
            }

            return bestMate;
        }

        private Vector3 ComputeDefenderEvadeVector()
        {
            Vector3 evade = Vector3.zero;
            float marginZ = ShotCalculator.PitchHalfWidth - Mathf.Abs(transform.position.z);
            float atkMarginX = ShotCalculator.PitchHalfLength - (transform.position.x * attackingGoalSign);
            float ownMarginX = ShotCalculator.PitchHalfLength + (transform.position.x * attackingGoalSign);

            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null) continue;
                Vector3 away = transform.position - opp.transform.position;
                away.y = 0f;
                float d = away.magnitude;
                if (d < 6.8f && d > 0.01f)
                {
                    Vector3 awayNorm = away / d;
                    float weight = (6.8f - d) / 6.8f;

                    // 터치라인/골라인 근처에서는 회피 벡터 자체가 라인 바깥으로 밀리지 않도록 바깥 성분 제거!
                    if (marginZ < 7.5f && awayNorm.z * transform.position.z > 0f)
                        awayNorm.z = 0f;
                    if (atkMarginX < 8.5f && awayNorm.x * attackingGoalSign > 0f)
                        awayNorm.x = 0f;
                    if (ownMarginX < 7.5f && awayNorm.x * attackingGoalSign < 0f)
                        awayNorm.x = 0f;

                    // 단순 후퇴가 아니라 수비수 옆 공간(측면 대각선)으로 부드럽게 흘려 제치는 회피 벡터 합성!
                    Vector3 lateral = new Vector3(-awayNorm.z, 0f, awayNorm.x);
                    if (transform.position.z > ShotCalculator.PitchHalfWidth - 9f)
                        lateral = new Vector3(lateral.x, 0f, -Mathf.Abs(lateral.z));
                    else if (transform.position.z < -ShotCalculator.PitchHalfWidth + 9f)
                        lateral = new Vector3(lateral.x, 0f, Mathf.Abs(lateral.z));
                    else if (Vector3.Dot(lateral, new Vector3(attackingGoalSign, 0f, 0f)) < 0f)
                        lateral = -lateral;

                    evade += (awayNorm * 0.50f + lateral * 0.90f) * weight;
                }
            }
            return evade;
        }

        private SoccerPlayerController FindHumanTeammate()
        {
            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate != null && !mate.isAI)
                    return mate;
            }
            return null;
        }

        private SoccerPlayerController FindTeamStriker()
        {
            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate != null && mate.tacticalRole == TacticalRole.Striker)
                    return mate;
            }
            return null;
        }

        private float ComputeDynamicDefenderPressCost(
            SoccerPlayerController unit,
            Vector3 carrierPos,
            Vector3 predictedPos,
            Vector3 toOurGoal,
            Vector3 carrierMoveDir,
            float carrierSpeed,
            bool midfieldPressZone)
        {
            Vector3 pos = unit.transform.position;
            float distPred = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(predictedPos.x, predictedPos.z));

            Vector3 fromCarrier = pos - carrierPos;
            fromCarrier.y = 0f;
            float goalSideDot = fromCarrier.sqrMagnitude > 0.04f
                ? Vector3.Dot(fromCarrier.normalized, toOurGoal)
                : 0.5f;

            float cost = distPred;

            // 이미 제쳐져 볼 소유자 뒤쪽(골문 반대편)에 처진 선수는 큰 페널티 -> 앞쪽 골사이드 수비수로 즉각 유동 교체!
            if (goalSideDot < -0.05f)
            {
                float behindSeverity = Mathf.Clamp01((-goalSideDot - 0.05f) / 0.85f);
                cost += Mathf.Lerp(5.4f, 8.8f, behindSeverity);
            }
            else if (goalSideDot > 0.25f)
            {
                // 골문과 볼 소유자 사이에 정확히 자리 잡은 수비수 우선
                cost -= 2.2f;
            }

            // 볼 소유자가 이 수비수 방향으로 드리블 돌파 중이면 우선 배정
            if (carrierSpeed > 1.4f && fromCarrier.sqrMagnitude > 0.25f)
            {
                float approachDot = Vector3.Dot(carrierMoveDir, fromCarrier.normalized);
                if (approachDot > 0.35f)
                    cost -= 1.4f * approachDot;
            }

            // 중원·전방 지역에서는 미드필더가 1차 압박을 우선 맡고, 자기 박스 근처에서는 수비수가 자연스럽게 인계!
            if (midfieldPressZone && unit.AssignedSlot.line == PositionLine.Midfielder)
                cost -= 3.4f;

            // 현재 상대팀 활성 커서 선수와 압박 담당을 자연스럽게 동기화
            if (unit.IsCurrentOpponentCursor && goalSideDot >= -0.05f)
                cost -= 0.65f;

            return cost;
        }

        private int GetDefenderDistanceRankTo(Vector3 worldPt)
        {
            float ballDepthAlongAttack = worldPt.x * attackingGoalSign;
            bool midfieldPressZone = ballDepthAlongAttack > -12.0f;

            float ownGoalX = -attackingGoalSign * ShotCalculator.PitchHalfLength;
            Vector3 toOurGoal = new Vector3(ownGoalX - worldPt.x, 0f, -worldPt.z);
            if (toOurGoal.sqrMagnitude < 0.01f) toOurGoal = new Vector3(-attackingGoalSign, 0f, 0f);
            toOurGoal.Normalize();

            Vector3 carrierVel = (ball != null && ball.CurrentOwner != null)
                ? new Vector3(ball.CurrentOwner.PlanarVelocity.x, 0f, ball.CurrentOwner.PlanarVelocity.z)
                : Vector3.zero;
            float carrierSpeed = carrierVel.magnitude;
            Vector3 carrierMoveDir = carrierSpeed > 0.2f ? (carrierVel / carrierSpeed) : Vector3.zero;
            Vector3 predictedPt = worldPt + carrierVel * 0.36f;

            float myEffDist = ComputeDynamicDefenderPressCost(this, worldPt, predictedPt, toOurGoal, carrierMoveDir, carrierSpeed, midfieldPressZone);

            int rank = 0;
            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this || mate.IsSentOff)
                    continue;
                // 공격수(Forward / Striker)는 수비 순위에서 완전히 제외하여 수비수·미드필더가 수비를 전담!
                if (mate.tacticalRole == TacticalRole.Striker || mate.AssignedSlot.line == PositionLine.Forward)
                    continue;
                float mateEffDist = ComputeDynamicDefenderPressCost(mate, worldPt, predictedPt, toOurGoal, carrierMoveDir, carrierSpeed, midfieldPressZone);
                if (mateEffDist < myEffDist - 0.05f)
                    rank++;
            }
            return rank;
        }

        /// <summary>
        /// 1선 압박 수비수가 볼 소유자에게 제쳐져 뒤쪽(골문 반대편)에 처졌는지 판별.
        /// 제쳐졌을 때만 2선 수비수가 즉각 커버 압박으로 전환하여 무의미한 2인 추격 방지!
        /// </summary>
        private bool IsPrimaryPresserBeaten(SoccerPlayerController carrier)
        {
            if (carrier == null || teammates == null) return false;

            float ownGoalX = -attackingGoalSign * ShotCalculator.PitchHalfLength;
            Vector3 carrierPos = carrier.transform.position;
            Vector3 toOurGoal = new Vector3(ownGoalX - carrierPos.x, 0f, -carrierPos.z);
            if (toOurGoal.sqrMagnitude < 0.01f) toOurGoal = new Vector3(-attackingGoalSign, 0f, 0f);
            toOurGoal.Normalize();

            SoccerPlayerController primary = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this || mate.IsSentOff) continue;
                if (mate.tacticalRole == TacticalRole.Striker || mate.AssignedSlot.line == PositionLine.Forward) continue;

                float d = Vector2.Distance(
                    new Vector2(mate.transform.position.x, mate.transform.position.z),
                    new Vector2(carrierPos.x, carrierPos.z));
                if (d < bestDist)
                {
                    bestDist = d;
                    primary = mate;
                }
            }

            if (primary == null) return true;
            if (bestDist > 5.2f) return true;

            Vector3 carrierToPrimary = primary.transform.position - carrierPos;
            carrierToPrimary.y = 0f;
            if (carrierToPrimary.sqrMagnitude < 0.01f) return false;
            return Vector3.Dot(carrierToPrimary.normalized, toOurGoal) < 0.05f;
        }

        /// <summary>
        /// 1선 압박 수비수가 커버 섀도우를 걸기 위해, 볼 소유자가 가장 노리기 쉬운 전방 패스 방향을 탐지!
        /// </summary>
        private bool TryFindPrimaryPassThreatDir(SoccerPlayerController carrier, out Vector3 passThreatDir)
        {
            passThreatDir = Vector3.zero;
            if (carrier == null || opponents == null || opponents.Count == 0) return false;

            Vector3 cPos = carrier.transform.position;
            Vector3 cFwd = carrier.transform.forward;
            cFwd.y = 0f;
            if (cFwd.sqrMagnitude < 0.01f) cFwd = new Vector3(-attackingGoalSign, 0f, 0f);
            cFwd.Normalize();

            float bestScore = 0.5f;
            Vector3 bestDir = Vector3.zero;

            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null || opp == carrier || opp.IsSentOff) continue;

                Vector3 diff = opp.transform.position - cPos;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist < 4.0f || dist > 28.0f) continue;

                Vector3 dir = diff / dist;
                float towardOurGoal = -dir.x * attackingGoalSign; // 우리 골문 방향 전진 패스일수록 위험!
                if (towardOurGoal < -0.15f) continue;

                float aimDot = Vector3.Dot(cFwd, dir);
                float runBonus = opp.ActiveTacticalCommand == FifaTacticalCommandKind.InfiltrateRun ? 1.5f : 0f;
                float score = towardOurGoal * 2.2f + Mathf.Max(0f, aimDot) * 2.0f + runBonus - dist * 0.04f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = dir;
                }
            }

            if (bestDir.sqrMagnitude < 0.01f) return false;
            passThreatDir = bestDir;
            return true;
        }

        /// <summary>
        /// 2선/주변 수비수·미드필더 전용 패스 길목 차단(Passing Lane Interception) 위치 계산:
        /// - 자기 수비 구역(tacticalHome) 근처에서 가장 위협적인 상대 패스 수신자·침투 러너를 전담 마크
        /// - 볼 소유자와 수신자 사이의 패스 라인을 골사이드에서 선제 차단하며, 다른 동료가 이미 더 가까이 맡은 길목은 중복 마킹 방지!
        /// </summary>
        private bool TryComputePassLaneBlockSpot(
            SoccerPlayerController carrier,
            Vector3 tacticalHome,
            out Vector3 laneSpot,
            out bool urgentRunner)
        {
            laneSpot = tacticalHome;
            urgentRunner = false;
            if (carrier == null || opponents == null || opponents.Count == 0) return false;

            Vector3 cPos = carrier.transform.position;
            Vector3 cFwd = carrier.transform.forward;
            cFwd.y = 0f;
            if (cFwd.sqrMagnitude < 0.01f) cFwd = new Vector3(-attackingGoalSign, 0f, 0f);
            cFwd.Normalize();

            Vector3 toOurGoalAxis = new Vector3(-attackingGoalSign, 0f, 0f);
            float ownGoalX = -attackingGoalSign * ShotCalculator.PitchHalfLength;

            SoccerPlayerController bestTarget = null;
            Vector3 bestSpot = tacticalHome;
            float bestScore = -999f;
            bool bestUrgent = false;

            for (int i = 0; i < opponents.Count; i++)
            {
                SoccerPlayerController opp = opponents[i];
                if (opp == null || opp == carrier || opp.IsSentOff) continue;

                Vector3 oppPos = opp.transform.position;
                Vector3 cToOpp = oppPos - cPos;
                cToOpp.y = 0f;
                float passDist = cToOpp.magnitude;
                if (passDist < 5.0f || passDist > 38.0f) continue;

                // 패스 수신자가 내 수비 구역(tacticalHome)과 너무 동떨어져 있으면 내 포지션을 버리지 않음
                float distToMyHome = Vector2.Distance(
                    new Vector2(oppPos.x, oppPos.z),
                    new Vector2(tacticalHome.x, tacticalHome.z));
                if (distToMyHome > 21.0f) continue;

                Vector3 oppVel = new Vector3(opp.PlanarVelocity.x, 0f, opp.PlanarVelocity.z);
                float runTowardOurGoal = Vector3.Dot(oppVel, toOurGoalAxis);
                bool isInfiltrating = opp.ActiveTacticalCommand == FifaTacticalCommandKind.InfiltrateRun || runTowardOurGoal > 4.2f;

                Vector3 oppFuture = oppPos + oppVel * (isInfiltrating ? 0.48f : 0.28f);
                oppFuture.y = 0f;

                // 패스 길목 차단 지점: 침투 러너는 수신자 앞쪽(0.68)에서 스루패스 차단, 일반 지원은 중간(0.48)에서 패스 길목 차단!
                float laneT = isInfiltrating ? 0.68f : 0.48f;
                Vector3 candidateSpot = Vector3.Lerp(cPos, oppFuture, laneT);
                // 약간 골문 쪽(Goal-side)으로 치우쳐 스루패스 배후 침투까지 함께 방어
                candidateSpot += toOurGoalAxis * (isInfiltrating ? 2.1f : 1.25f);
                candidateSpot.y = 0f;

                // 자기 구역에서 너무 벗어나지 않도록 홈 기준 14m 반경 내로 안전 클램프
                Vector3 homeOffset = candidateSpot - tacticalHome;
                homeOffset.y = 0f;
                if (homeOffset.magnitude > 14.0f)
                    candidateSpot = tacticalHome + homeOffset.normalized * 14.0f;

                candidateSpot.x = Mathf.Clamp(candidateSpot.x, -ShotCalculator.PitchHalfLength + 3.5f, ShotCalculator.PitchHalfLength - 3.5f);
                candidateSpot.z = Mathf.Clamp(candidateSpot.z, -ShotCalculator.PitchHalfWidth + 2.5f, ShotCalculator.PitchHalfWidth - 2.5f);

                // 다른 비압박 수비 동료가 이 차단 지점에 훨씬 가까이 있다면 중복 마킹 방지!
                float myDistToSpot = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(candidateSpot.x, candidateSpot.z));
                bool anotherMateCloser = false;
                if (teammates != null)
                {
                    for (int t = 0; t < teammates.Count; t++)
                    {
                        SoccerPlayerController mate = teammates[t];
                        if (mate == null || mate == this || mate.IsSentOff) continue;
                        if (mate.tacticalRole == TacticalRole.Striker || mate.AssignedSlot.line == PositionLine.Forward) continue;

                        float mateDistToCarrier = Vector2.Distance(
                            new Vector2(mate.transform.position.x, mate.transform.position.z),
                            new Vector2(cPos.x, cPos.z));
                        if (mateDistToCarrier < 4.0f) continue; // 1선 압박 담당은 제외

                        float mateDistToSpot = Vector2.Distance(
                            new Vector2(mate.transform.position.x, mate.transform.position.z),
                            new Vector2(candidateSpot.x, candidateSpot.z));
                        if (mateDistToSpot < myDistToSpot - 3.2f)
                        {
                            anotherMateCloser = true;
                            break;
                        }
                    }
                }
                if (anotherMateCloser) continue;

                Vector3 dirOwnerToOpp = cToOpp / passDist;
                float aimReadDot = Vector3.Dot(cFwd, dirOwnerToOpp);
                float dangerGoalProx = Mathf.InverseLerp(58.0f, 10.0f, Mathf.Abs(oppPos.x - ownGoalX));

                float score = dangerGoalProx * 6.0f
                            + Mathf.Max(-0.3f, aimReadDot) * 4.5f
                            + (isInfiltrating ? 6.2f : 0f)
                            - distToMyHome * 0.32f
                            - myDistToSpot * 0.14f;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = opp;
                    bestSpot = candidateSpot;
                    bestUrgent = isInfiltrating || dangerGoalProx > 0.65f;
                }
            }

            if (bestTarget == null || bestScore < -1.5f) return false;
            laneSpot = bestSpot;
            urgentRunner = bestUrgent;
            return true;
        }

        /// <summary>
        /// 상대가 패스한 공이 굴러가거나 낮게 날아갈 때, 내 위치에서 패스 궤적 위로 뛰어들어
        /// 인터셉트 가능한 최근접 차단 지점을 계산!
        /// </summary>
        private bool TryComputeBallInterceptSpot(out Vector3 interceptSpot)
        {
            interceptSpot = Vector3.zero;
            if (ball == null || ball.Rb == null) return false;

            Vector3 bPos = ball.transform.position;
            bPos.y = 0f;
            Vector3 bVel = ball.Rb.linearVelocity;
            bVel.y = 0f;
            float bSpeed = bVel.magnitude;
            if (bSpeed < 4.5f) return false;

            Vector3 bDir = bVel / bSpeed;
            Vector3 myPos = transform.position;
            myPos.y = 0f;
            Vector3 toMe = myPos - bPos;

            // 공 진행선 위에서 나에게 가장 가까운 지점(향후 0.68초 이내 도달 구간) 계산
            float maxLookDist = Mathf.Min(bSpeed * 0.68f, 22.0f);
            float proj = Vector3.Dot(toMe, bDir);
            if (proj < 0.6f || proj > maxLookDist) return false;

            Vector3 closestOnRay = bPos + bDir * proj;
            float lateralDist = Vector2.Distance(
                new Vector2(myPos.x, myPos.z),
                new Vector2(closestOnRay.x, closestOnRay.z));
            if (lateralDist > 5.4f) return false;

            float ballArrivalTime = proj / bSpeed;
            float myTopSpeed = Profile != null ? Profile.EffectiveTopSpeed : 8.0f;
            float myReachTime = lateralDist / Mathf.Max(5.5f, myTopSpeed);
            if (myReachTime > ballArrivalTime + 0.18f) return false;

            interceptSpot = closestOnRay;
            return true;
        }

        private bool IsClosestOnTeamToBall()
        {
            if (ball == null) return false;
            Vector3 bp = ball.transform.position;
            Vector3 bVel = ball.Rb != null ? new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z) : Vector3.zero;
            float bSpeed = bVel.magnitude;
            float lookahead = bSpeed > 2.2f ? Mathf.Clamp(bSpeed * 0.055f, 0.14f, 0.56f) : 0f;
            Vector3 predBp = bp + bVel * lookahead;
            predBp.x = Mathf.Clamp(predBp.x, -ShotCalculator.PitchHalfLength + 1.5f, ShotCalculator.PitchHalfLength - 1.5f);
            predBp.z = Mathf.Clamp(predBp.z, -ShotCalculator.PitchHalfWidth + 1.5f, ShotCalculator.PitchHalfWidth - 1.5f);

            float myDist = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(predBp.x, predBp.z));
            if (ball.CurrentOwner == null && ball.LastTouchPlayer == this && bSpeed > 4.2f)
                myDist += 6.2f; // 방금 패스한 선수는 즉각 받는 동료에게 공 추격권 양보!

            for (int i = 0; i < teammates.Count; i++)
            {
                SoccerPlayerController mate = teammates[i];
                if (mate == null || mate == this || mate.IsSentOff) continue;
                float mateDist = Vector2.Distance(new Vector2(mate.transform.position.x, mate.transform.position.z), new Vector2(predBp.x, predBp.z));
                if (ball.CurrentOwner == null && ball.LastTouchPlayer == mate && bSpeed > 4.2f)
                    mateDist += 6.2f;
                // 인간 플레이어가 공과 거의 비슷한 거리(2.2m 이내 차이)에 있으면 플레이어에게 양보!
                float bias = !mate.isAI ? -2.2f : 0f;
                if (mateDist + bias < myDist)
                    return false;
            }
            return true;
        }

        private void MovePlanarWithBounds(Vector3 delta)
        {
            Vector3 p = transform.position + delta;
            // 선수들도 터치라인·골라인 바깥 런오프 구역(광고판 앞까지) 자유롭게 나갈 수 있도록 허용!
            float goalOuterZ = ShotCalculator.GoalHalfWidth + 0.35f;
            float goalInnerZ = ShotCalculator.GoalHalfWidth - 0.30f;
            float maxRunoffX = ShotCalculator.PitchHalfLength + 2.75f;
            float maxRunoffZ = ShotCalculator.PitchHalfWidth + 2.15f;
            float maxGoalDepthX = ShotCalculator.PitchHalfLength + 2.15f;

            // 골대 그물 관통 방지 (골대 내부 폭에서는 뒷그물 앞까지만, 옆그물 외부에서는 골대 옆면 통과 방지)
            if (Mathf.Abs(p.z) < goalInnerZ)
            {
                if (p.x > maxGoalDepthX)
                {
                    p.x = maxGoalDepthX;
                    if (_planarVelocity.x > 0f) _planarVelocity.x = 0f;
                }
                else if (p.x < -maxGoalDepthX)
                {
                    p.x = -maxGoalDepthX;
                    if (_planarVelocity.x < 0f) _planarVelocity.x = 0f;
                }
            }
            else
            {
                // 이미 골대 내부에 있었으면 옆그물 통과 방지
                if (Mathf.Abs(transform.position.x) > ShotCalculator.PitchHalfLength && Mathf.Abs(transform.position.z) < goalInnerZ)
                {
                    if (p.z > goalInnerZ)
                    {
                        p.z = goalInnerZ;
                        if (_planarVelocity.z > 0f) _planarVelocity.z = 0f;
                    }
                    else if (p.z < -goalInnerZ)
                    {
                        p.z = -goalInnerZ;
                        if (_planarVelocity.z < 0f) _planarVelocity.z = 0f;
                    }
                }
                else
                {
                    // 골대 바깥쪽 엔드라인 런오프 구역 (골라인 너머 광고판 앞 +2.75m까지 자유 이동!)
                    if (Mathf.Abs(p.z) < goalOuterZ && Mathf.Abs(p.x) > ShotCalculator.PitchHalfLength - 0.15f)
                    {
                        p.z = Mathf.Sign(p.z) * goalOuterZ;
                    }
                    if (p.x > maxRunoffX)
                    {
                        p.x = maxRunoffX;
                        if (_planarVelocity.x > 0f) _planarVelocity.x = 0f;
                    }
                    else if (p.x < -maxRunoffX)
                    {
                        p.x = -maxRunoffX;
                        if (_planarVelocity.x < 0f) _planarVelocity.x = 0f;
                    }
                }
            }

            // 사이드 터치라인 바깥 런오프 구역 (터치라인 너머 광고판 앞 +2.15m까지 자유 이동!)
            if (p.z > maxRunoffZ)
            {
                p.z = maxRunoffZ;
                if (_planarVelocity.z > 0f) _planarVelocity.z = 0f;
            }
            else if (p.z < -maxRunoffZ)
            {
                p.z = -maxRunoffZ;
                if (_planarVelocity.z < 0f) _planarVelocity.z = 0f;
            }

            p.y = 0f;
            transform.position = p;
        }

        #region FIFA Input Readers (New Input System: Keyboard + Gamepad)

        public static Vector2 ReadMoveInput()
        {
            Vector2 v = Vector2.zero;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed) v.y += 1f;
                if (kb.downArrowKey.isPressed) v.y -= 1f;
                if (kb.leftArrowKey.isPressed) v.x -= 1f;
                if (kb.rightArrowKey.isPressed) v.x += 1f;
            }

            Gamepad gp = Gamepad.current;
            if (gp != null && v.sqrMagnitude < 0.01f)
            {
                v = gp.leftStick.ReadValue();
            }

            if (v.sqrMagnitude > 1f) v.Normalize();
            return v;
        }

        public static bool ReadSprint()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.isPressed)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.rightTrigger.ReadValue() > 0.35f;
        }

        public static bool ReadCrossPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.aKey.wasPressedThisFrame)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonWest.wasPressedThisFrame;
        }

        public static bool ReadKnockOnBurstPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame))
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonNorth.wasPressedThisFrame;
        }

        public static bool ReadKnockOnBurstHeld()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonNorth.isPressed;
        }

        public static bool ReadHoldZ()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.zKey.isPressed)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.middleButton.isPressed)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.rightShoulder.isPressed;
        }

        public static bool ReadHoldAcrobaticPosture()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.leftAltKey.isPressed)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.leftTrigger.ReadValue() > 0.35f;
        }

        public static bool ReadPlayerSwitchPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.leftShoulder.wasPressedThisFrame;
        }

        public static bool ReadHoldC()
        {
            return ReadHoldAcrobaticPosture();
        }

        public static bool ReadShootPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.dKey.wasPressedThisFrame)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonEast.wasPressedThisFrame;
        }

        public static bool ReadShootHeld()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.dKey.isPressed)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonEast.isPressed;
        }

        public static bool ReadShootReleasedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.dKey.wasReleasedThisFrame)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonEast.wasReleasedThisFrame;
        }

        public static bool ReadPassPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.sKey.wasPressedThisFrame)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasPressedThisFrame;
        }

        public static bool ReadPassHeld()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.sKey.isPressed)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonSouth.isPressed;
        }

        public static bool ReadPassReleasedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.sKey.wasReleasedThisFrame)
                return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasReleasedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasReleasedThisFrame;
        }

        public static bool ReadThroughPassWPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.wKey.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonNorth.wasPressedThisFrame;
        }

        public static bool ReadThroughPassWHeld()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.wKey.isPressed)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonNorth.isPressed;
        }

        public static bool ReadThroughPassWReleasedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.wKey.wasReleasedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonNorth.wasReleasedThisFrame;
        }

        public static bool ReadLobAPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.aKey.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonWest.wasPressedThisFrame;
        }

        public static bool ReadLobAHeld()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.aKey.isPressed)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonWest.isPressed;
        }

        public static bool ReadLobAReleasedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.aKey.wasReleasedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonWest.wasReleasedThisFrame;
        }

        public static bool ReadFlickQPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.qKey.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.rightStickButton.wasPressedThisFrame;
        }

        public static bool ReadPassSPressedThisFrame()
        {
            return ReadPassPressedThisFrame();
        }

        public static bool ReadKnockOnShiftPressedThisFrame()
        {
            return ReadKnockOnBurstPressedThisFrame();
        }

        public static bool ReadJumpOrDashSpacePressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasPressedThisFrame;
        }

        public static bool ReadStandingTackleSpacePressedThisFrame()
        {
            return ReadJumpOrDashSpacePressedThisFrame();
        }

        public static bool ReadTackleRPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonWest.wasPressedThisFrame;
        }

        public static bool ReadShoulderBargePressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame)
                return true;
            return false;
        }

        public static bool ReadBallFocusHeld()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.vKey.isPressed)
                return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.leftStickButton.isPressed;
        }

        #endregion
    }
}

