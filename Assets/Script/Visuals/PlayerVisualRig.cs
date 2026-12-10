using System.Collections.Generic;
using Soccer3D.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace Soccer3D.Visuals
{
    public class PlayerVisualRig : MonoBehaviour
    {
        private enum AnimAction
        {
            None,
            NormalKick,
            OverheadKick,
            ScissorsVolley,
            Tackle,
            FoulFall,
            Stumble,
            WallJump,
            KeeperDive,
            Celebrate,
            TrapBall,
            Header,
            BlitzDash,
            ShoulderBarge,
            FireTornado,
            GodHand,
            KeeperThrow,
            CloneStrike,
            HissatsuSignature,
            HissatsuHitReact,
            RefereeProtest,
            GoalDisappointed,
            FreeKickStrike,
            ThrowInThrow
        }

        private struct HairStrandNode
        {
            public Transform pivot;
            public Quaternion restRot;
            public float flexWeight;
            public float phaseOffset;
        }

        private struct ClothFlapNode
        {
            public Transform pivot;
            public Quaternion restRot;
            public float windAxisPitch;
            public float windAxisRoll;
            public float flutterAmp;
            public float phaseOffset;
        }

        private struct HandRig
        {
            public Transform thumbPivot;
            public Transform indexPivot;
            public Transform otherFingersPivot;
            public float sideSign;
        }

        [Header("Dribble Body Lean & Inertia (Inspector 조절 가능)")]
        [Tooltip("회전 각속도에 따른 Visual Mesh Z축(좌우) 최대 안쪽 기울기 각도 (15~20도 권장)")]
        [SerializeField, Range(8f, 25f)] public float maxBodyLeanRollDeg = 19.0f;
        [Tooltip("회전·가속 시 Visual Mesh X축(앞뒤) 최대 기울기 각도 (15~20도 권장)")]
        [SerializeField, Range(8f, 25f)] public float maxBodyLeanPitchDeg = 17.5f;
        [Tooltip("최대 기울기에 도달하는 회전 각속도 (도/초)")]
        [SerializeField, Range(120f, 420f)] public float yawRateForMaxLean = 240f;
        [Tooltip("회전 시 안쪽으로 기울어지는 Quaternion.Slerp 속도")]
        [SerializeField, Range(4f, 24f)] public float bodyLeanInRate = 12.0f;
        [Tooltip("직진 복귀 시 수직으로 부드럽게 되돌아오는 Quaternion.Slerp 속도")]
        [SerializeField, Range(4f, 20f)] public float bodyLeanReturnRate = 8.5f;

        [Header("Animator Blend Tree & Footwork (Inspector 조절 가능)")]
        [Tooltip("Blend Tree가 연결된 Animator (비워두면 자식에서 자동 탐색)")]
        [SerializeField] public Animator characterAnimator;
        [SerializeField] public string animatorSpeedParam = "Speed";
        [SerializeField] public string animatorTurnAngleParam = "TurnAngle";
        [SerializeField] public string animatorIsDribblingParam = "IsDribbling";
        [SerializeField] public string animatorIsSprintingParam = "IsSprinting";
        [SerializeField] public string animatorDribbleTouchTrigger = "DribbleTouch";
        [Tooltip("true면 Animator Speed를 0(정지)~0.33(걷기)~0.66(조깅)~1.0(질주)로 정규화, false면 실제 m/s 전달")]
        [SerializeField] public bool normalizeAnimatorSpeed01 = true;
        [Tooltip("Animator Speed 파라미터 DampTime (부드러운 걷기/조깅/질주 전환)")]
        [SerializeField, Range(0.02f, 0.40f)] public float animatorSpeedDampTime = 0.12f;
        [Tooltip("Animator TurnAngle 파라미터 DampTime (부드러운 회전 풋워크 전환)")]
        [SerializeField, Range(0.02f, 0.40f)] public float animatorTurnAngleDampTime = 0.10f;
        [Tooltip("걷기 드리블 최고 속도 기준 (m/s)")]
        [SerializeField, Range(1.2f, 4.0f)] public float walkDribbleMaxSpeed = 2.6f;
        [Tooltip("조깅 드리블 최고 속도 기준 (m/s)")]
        [SerializeField, Range(3.0f, 6.8f)] public float jogDribbleMaxSpeed = 5.1f;
        [Tooltip("전력 질주 드리블 기준 속도 (m/s)")]
        [SerializeField, Range(5.0f, 10.5f)] public float sprintDribbleRefSpeed = 7.2f;

        private Transform _bodyRoot;
        private Transform _pelvis;
        private Transform _spine;
        private Transform _head;
        private Transform _hairRoot;

        private Transform _leftHip;
        private Transform _leftKnee;
        private Transform _leftFootTip;

        private Transform _rightHip;
        private Transform _rightKnee;
        private Transform _rightFootTip;

        private Transform _leftShoulder;
        private Transform _leftElbow;
        private Transform _rightShoulder;
        private Transform _rightElbow;
        private HandRig _leftHandRig;
        private HandRig _rightHandRig;

        // FC27 동적 머리카락·유니폼 옷자락 스프링 물리 노드
        private readonly List<HairStrandNode> _hairStrands = new List<HairStrandNode>();
        private readonly List<ClothFlapNode> _clothFlaps = new List<ClothFlapNode>();
        private float _hairSwayPitch;
        private float _hairSwayPitchVel;
        private float _hairSwayRoll;
        private float _hairSwayRollVel;
        private float _clothWindBlend;
        private float _clothFlutterPhase;
        private float _prevWorldYaw;
        private float _prevBodyLocalY;
        private bool _hasSecondaryPrevState;
        private static readonly Dictionary<string, Material> _jerseyBackNumberMatCache = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetVisualRigStaticCaches()
        {
            _customModelPrefabCache.Clear();
            _customModelMatCache.Clear();
            _jerseyBackNumberMatCache.Clear();
            _cachedFifaRingMesh = null;
            _cachedDirTriangleMesh = null;
        }

        private GameObject _chargeFootAura;
        private GameObject _groundIndicatorObj;
        private GameObject _overheadCursorObj;
        private Renderer _overheadCursorRenderer;
        private Renderer _groundIndicatorRenderer;
        private Color _teamJerseyColor = Color.white;
        private readonly List<Renderer> _firstPersonHiddenRenderers = new List<Renderer>();
        private bool _hasCustomModel;
        private Transform _customModelRoot;
        private SkinnedMixamoHandle _skinnedMixamoRig;
        private int _lastRigAnimFrame = -1;
        private static readonly Dictionary<string, GameObject> _customModelPrefabCache = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, Material> _customModelMatCache = new Dictionary<string, Material>();
        private float _walkCycle;
        private float _heightScale = 1f;
        private float _buildScale = 1f;
        private float _jumpHeightOffset;
        private bool _hasPrevTurnYaw;
        private float _prevTurnWorldYaw;
        private float _smoothedTurnNorm;
        private float _smoothedTurnIntensity;
        private float _turnPivotStepPhase;
        private float _dribbleTouchTimer;
        private float _dribbleTouchDuration = 0.14f;
        private bool _dribbleTouchRightFoot = true;
        private float _dribbleTouchIntensity;

        private bool _animatorParamsResolved;
        private int _animSpeedHash;
        private int _animTurnAngleHash;
        private int _animIsDribblingHash;
        private int _animIsSprintingHash;
        private int _animDribbleTouchHash;
        private bool _hasAnimSpeedParam;
        private bool _hasAnimTurnAngleParam;
        private bool _hasAnimIsDribblingParam;
        private bool _hasAnimIsSprintingParam;
        private bool _hasAnimDribbleTouchParam;

        private bool _isDribblingAnimState;
        private float _inputSignedTurnAngleDeg;
        private float _dampedBlendSpeed01;
        private float _dampedBlendSpeedVel;
        private float _dampedBlendTurnAngleDeg;
        private float _dampedBlendTurnAngleVel;

        /// <summary>
        /// 드리블 소유 상태와 입력 방향 기준 부호 있는 회전 각도(TurnAngle, -180~+180도)를 Animator·풋워크 블렌드에 전달.
        /// </summary>
        public void SetDribbleAnimState(bool isDribbling, float signedTurnAngleDeg)
        {
            _isDribblingAnimState = isDribbling;
            _inputSignedTurnAngleDeg = Mathf.Clamp(signedTurnAngleDeg, -180f, 180f);
        }

        private void EnsureAnimatorParametersResolved()
        {
            if (characterAnimator == null)
                characterAnimator = GetComponentInChildren<Animator>();
            if (characterAnimator == null || characterAnimator.runtimeAnimatorController == null)
            {
                _animatorParamsResolved = false;
                return;
            }
            if (_animatorParamsResolved)
                return;

            _animSpeedHash = Animator.StringToHash(animatorSpeedParam);
            _animTurnAngleHash = Animator.StringToHash(animatorTurnAngleParam);
            _animIsDribblingHash = Animator.StringToHash(animatorIsDribblingParam);
            _animIsSprintingHash = Animator.StringToHash(animatorIsSprintingParam);
            _animDribbleTouchHash = Animator.StringToHash(animatorDribbleTouchTrigger);

            _hasAnimSpeedParam = false;
            _hasAnimTurnAngleParam = false;
            _hasAnimIsDribblingParam = false;
            _hasAnimIsSprintingParam = false;
            _hasAnimDribbleTouchParam = false;

            AnimatorControllerParameter[] ps = characterAnimator.parameters;
            for (int i = 0; i < ps.Length; i++)
            {
                int h = ps[i].nameHash;
                AnimatorControllerParameterType pt = ps[i].type;
                if (h == _animSpeedHash && pt == AnimatorControllerParameterType.Float) _hasAnimSpeedParam = true;
                else if (h == _animTurnAngleHash && pt == AnimatorControllerParameterType.Float) _hasAnimTurnAngleParam = true;
                else if (h == _animIsDribblingHash && pt == AnimatorControllerParameterType.Bool) _hasAnimIsDribblingParam = true;
                else if (h == _animIsSprintingHash && pt == AnimatorControllerParameterType.Bool) _hasAnimIsSprintingParam = true;
                else if (h == _animDribbleTouchHash && pt == AnimatorControllerParameterType.Trigger) _hasAnimDribbleTouchParam = true;
            }
            _animatorParamsResolved = true;
        }

        private void UpdateAnimatorBlendTreeParameters(float speedMps, bool isSprinting, float liveYawRateDeg, float dt)
        {
            // 3단계 드리블 속도 구간 정규화: 0(정지) -> 0.33(걷기) -> 0.66(조깅) -> 1.0(전력 질주)
            float walkMax = Mathf.Max(0.8f, walkDribbleMaxSpeed);
            float jogMax = Mathf.Max(walkMax + 0.5f, jogDribbleMaxSpeed);
            float sprintRef = Mathf.Max(jogMax + 0.5f, sprintDribbleRefSpeed);

            float targetNormSpeed;
            if (speedMps <= 0.12f)
                targetNormSpeed = 0f;
            else if (speedMps <= walkMax)
                targetNormSpeed = Mathf.Lerp(0.05f, 0.33f, Mathf.InverseLerp(0.12f, walkMax, speedMps));
            else if (speedMps <= jogMax && !isSprinting)
                targetNormSpeed = Mathf.Lerp(0.33f, 0.66f, Mathf.InverseLerp(walkMax, jogMax, speedMps));
            else
            {
                float sprintT = Mathf.InverseLerp(walkMax, sprintRef, speedMps);
                float baseSprint = isSprinting ? Mathf.Max(0.72f, Mathf.Lerp(0.66f, 1.0f, sprintT)) : Mathf.Lerp(0.66f, 0.94f, Mathf.InverseLerp(jogMax, sprintRef, speedMps));
                targetNormSpeed = Mathf.Clamp01(baseSprint);
            }

            float safeDt = Mathf.Max(0.0001f, dt);
            _dampedBlendSpeed01 = Mathf.SmoothDamp(_dampedBlendSpeed01, targetNormSpeed, ref _dampedBlendSpeedVel, Mathf.Max(0.02f, animatorSpeedDampTime), 10f, safeDt);

            // 입력 방향 차이(TurnAngle)와 실시간 각속도(YawRate)를 합성해 부드럽게 보간
            float combinedTurnDeg = Mathf.Abs(_inputSignedTurnAngleDeg) > 4f
                ? _inputSignedTurnAngleDeg
                : Mathf.Clamp(liveYawRateDeg * 0.25f, -90f, 90f);
            _dampedBlendTurnAngleDeg = Mathf.SmoothDamp(_dampedBlendTurnAngleDeg, combinedTurnDeg, ref _dampedBlendTurnAngleVel, Mathf.Max(0.02f, animatorTurnAngleDampTime), 720f, safeDt);

            // 외부 Unity Animator Blend Tree가 연결되어 있으면 DampTime을 적용해 Speed & TurnAngle 실시간 전달!
            EnsureAnimatorParametersResolved();
            if (characterAnimator != null && characterAnimator.isActiveAndEnabled && characterAnimator.runtimeAnimatorController != null)
            {
                if (_hasAnimSpeedParam)
                {
                    float animSpeedVal = normalizeAnimatorSpeed01 ? targetNormSpeed : speedMps;
                    characterAnimator.SetFloat(_animSpeedHash, animSpeedVal, animatorSpeedDampTime, safeDt);
                }
                if (_hasAnimTurnAngleParam)
                {
                    characterAnimator.SetFloat(_animTurnAngleHash, combinedTurnDeg, animatorTurnAngleDampTime, safeDt);
                }
                if (_hasAnimIsDribblingParam)
                {
                    characterAnimator.SetBool(_animIsDribblingHash, _isDribblingAnimState);
                }
                if (_hasAnimIsSprintingParam)
                {
                    characterAnimator.SetBool(_animIsSprintingHash, isSprinting && speedMps > walkMax * 0.7f);
                }
            }
        }

        public void TriggerDribbleTouch(bool rightFoot, float intensity = 0.75f)
        {
            _dribbleTouchRightFoot = rightFoot;
            _dribbleTouchIntensity = Mathf.Clamp01(intensity);
            _dribbleTouchDuration = Mathf.Lerp(0.14f, 0.21f, _dribbleTouchIntensity);
            _dribbleTouchTimer = _dribbleTouchDuration;

            EnsureAnimatorParametersResolved();
            if (characterAnimator != null && characterAnimator.isActiveAndEnabled && _hasAnimDribbleTouchParam)
                characterAnimator.SetTrigger(_animDribbleTouchHash);
        }

        public bool IsFirstPersonMode { get; private set; }
        public float WalkCycle => _walkCycle;
        public bool IsPerformingAction => _currentAction != AnimAction.None;

        public void SetJumpHeightOffset(float offsetY)
        {
            _jumpHeightOffset = Mathf.Max(0f, offsetY);
        }

        public void SetBroadcastSoloVisible(bool visible)
        {
            if (_bodyRoot != null && _bodyRoot.gameObject.activeSelf != visible)
                _bodyRoot.gameObject.SetActive(visible);
        }

        private AnimAction _currentAction = AnimAction.None;
        private float _actionTimer;
        private bool _isHoldingBall;
        private float _actionDuration;
        private PreferredFoot _animKickFoot = PreferredFoot.Right;
        private bool _isFinessePose;
        private bool _isSlideTacklePose;
        private float _trapBallHeight = 0.25f;
        private float _diveDirSign;
        private SignatureCelebration _currentCelebrationStyle = SignatureCelebration.BellinghamStand;
        private GameObject _humanRingObj;
        private Transform _humanDirArrowPivot;
        private bool _isControlledPlayer;
        private bool _isOpponentCursor;
        private bool _isNextSwitchTarget;
        private bool _indicatorsSuppressed;
        private Vector3 _lastControlDir = Vector3.right;
        private static Mesh _cachedFifaRingMesh;
        private static Mesh _cachedDirTriangleMesh;

        private static Mesh GetFifaRingMesh()
        {
            if (_cachedFifaRingMesh != null) return _cachedFifaRingMesh;
            const int segs = 64;
            const float innerR = 0.89f;
            const float outerR = 0.98f;
            Vector3[] verts = new Vector3[segs * 2];
            int[] tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                int next = (i + 1) % segs;
                int t = i * 6;
                tris[t] = i * 2;
                tris[t + 1] = i * 2 + 1;
                tris[t + 2] = next * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = next * 2 + 1;
                tris[t + 5] = next * 2;
            }
            Mesh m = new Mesh { name = "FifaControlRingMesh", vertices = verts, triangles = tris };
            m.RecalculateNormals();
            _cachedFifaRingMesh = m;
            return m;
        }

        private static Mesh GetDirectionTriangleMesh()
        {
            if (_cachedDirTriangleMesh != null) return _cachedDirTriangleMesh;
            Vector3[] verts =
            {
                new Vector3(0f, 0f, 0.28f),
                new Vector3(-0.18f, 0f, -0.06f),
                new Vector3(0.18f, 0f, -0.06f)
            };
            int[] tris = { 0, 2, 1 };
            Mesh m = new Mesh { name = "FifaDirTriangleMesh", vertices = verts, triangles = tris };
            m.RecalculateNormals();
            _cachedDirTriangleMesh = m;
            return m;
        }

        public void BuildFromProfile(PlayerProfile profile, bool isGoalkeeper = false)
        {
            ClearExistingChildren();
            _hairStrands.Clear();
            _clothFlaps.Clear();
            _hasSecondaryPrevState = false;
            _hairSwayPitch = 0f;
            _hairSwayPitchVel = 0f;
            _hairSwayRoll = 0f;
            _hairSwayRollVel = 0f;
            _clothWindBlend = 0f;

            _heightScale = profile != null ? profile.HeightScale : 1f;
            _buildScale = profile != null ? profile.BodyBuildScale : 1f;

            Color skin = profile != null ? profile.skinColor : new Color(0.90f, 0.72f, 0.58f);
            Color jersey = profile != null ? profile.jerseyPrimaryColor : new Color(0.15f, 0.45f, 0.95f);
            Color trim = profile != null ? profile.jerseySecondaryColor : Color.white;
            Color shorts = profile != null ? profile.shortsColor : new Color(0.12f, 0.14f, 0.20f);
            Color boot = profile != null ? profile.bootColor : new Color(1f, 0.35f, 0.1f);
            Color hair = profile != null ? profile.hairColor : new Color(0.12f, 0.10f, 0.09f);
            int jerseyNum = profile != null ? profile.jerseyNumber : 10;

            if (isGoalkeeper)
            {
                jersey = new Color(0.14f, 0.78f, 0.38f);
                shorts = new Color(0.09f, 0.15f, 0.12f);
            }

            // FC27급 PBR 물성 차별화: 통기성 매트 패브릭(0.18), 새틴 트림(0.42), 자연스러운 피부 윤기(0.38), 유광 스피드 축구화(0.84)
            Material matSkin = MaterialHelper.CreateLitMaterial(skin, smoothness: 0.38f, metallic: 0.0f);
            Material matLip = MaterialHelper.CreateLitMaterial(Color.Lerp(skin, new Color(0.68f, 0.34f, 0.32f), 0.52f), smoothness: 0.44f, metallic: 0.0f);
            Material matJersey = MaterialHelper.CreateLitMaterial(jersey, smoothness: 0.18f, metallic: 0.0f);
            Material matJerseyDeep = MaterialHelper.CreateLitMaterial(Color.Lerp(jersey, Color.black, 0.16f), smoothness: 0.20f, metallic: 0.0f);
            Material matTrim = MaterialHelper.CreateLitMaterial(trim, smoothness: 0.42f, metallic: 0.08f);
            Material matGoldCrest = MaterialHelper.CreateLitMaterial(new Color(0.94f, 0.76f, 0.24f), smoothness: 0.72f, metallic: 0.65f);
            Material matShorts = MaterialHelper.CreateLitMaterial(shorts, smoothness: 0.18f, metallic: 0.0f);
            Material matSocks = MaterialHelper.CreateLitMaterial(Color.Lerp(jersey, Color.white, 0.25f), smoothness: 0.20f);
            Material matBoot = MaterialHelper.CreateLitMaterial(boot, smoothness: 0.84f, metallic: 0.24f);
            Material matSole = MaterialHelper.CreateLitMaterial(new Color(0.16f, 0.18f, 0.22f), smoothness: 0.72f, metallic: 0.38f);
            Material matStud = MaterialHelper.CreateLitMaterial(new Color(0.86f, 0.89f, 0.94f), smoothness: 0.88f, metallic: 0.82f);
            Material matHair = MaterialHelper.CreateLitMaterial(hair, smoothness: 0.38f, metallic: 0.04f);
            Material matIris = MaterialHelper.CreateLitMaterial(new Color(0.24f, 0.15f, 0.09f), smoothness: 0.86f, metallic: 0.05f);
            Material matDark = MaterialHelper.CreateLitMaterial(new Color(0.05f, 0.05f, 0.07f), smoothness: 0.90f);
            Material matWhite = MaterialHelper.CreateLitMaterial(new Color(0.97f, 0.97f, 0.98f), smoothness: 0.52f);

            _bodyRoot = CreateNode("BodyRoot", transform, new Vector3(0f, 0.92f * _heightScale, 0f));
            _pelvis = CreateNode("Pelvis", _bodyRoot, Vector3.zero);

            // 반바지 골반 & 힙 라인 + 허리 밴드
            CreatePart(PrimitiveType.Capsule, "ShortsPelvis", _pelvis,
                new Vector3(0f, 0.02f * _heightScale, 0f),
                new Vector3(0.35f * _buildScale, 0.155f * _heightScale, 0.245f * _buildScale), matShorts);
            CreatePart(PrimitiveType.Cylinder, "ShortsWaistband", _pelvis,
                new Vector3(0f, 0.105f * _heightScale, 0f),
                new Vector3(0.345f * _buildScale, 0.022f * _heightScale, 0.238f * _buildScale), matTrim);

            // 상체 척추 & FC27 운동선수 V-테이퍼 흉곽/복근/승모근/가슴 근육 조형
            _spine = CreateNode("Spine", _pelvis, new Vector3(0f, 0.10f * _heightScale, 0f));

            // 허리 라인 & 측면 통기성 메쉬 패널
            CreatePart(PrimitiveType.Capsule, "LowerTorsoWaist", _spine,
                new Vector3(0f, 0.16f * _heightScale, 0f),
                new Vector3(0.332f * _buildScale, 0.18f * _heightScale, 0.218f * _buildScale), matJersey);
            CreatePart(PrimitiveType.Cube, "SideMeshL", _spine,
                new Vector3(-0.168f * _buildScale, 0.22f * _heightScale, 0f),
                new Vector3(0.018f * _buildScale, 0.28f * _heightScale, 0.11f * _buildScale), matTrim);
            CreatePart(PrimitiveType.Cube, "SideMeshR", _spine,
                new Vector3(0.168f * _buildScale, 0.22f * _heightScale, 0f),
                new Vector3(0.018f * _buildScale, 0.28f * _heightScale, 0.11f * _buildScale), matTrim);

            // 넓은 흉근/어깨 라인 + 좌우 대흉근 & 승모근 볼륨
            CreatePart(PrimitiveType.Capsule, "UpperChest", _spine,
                new Vector3(0f, 0.355f * _heightScale, 0.005f),
                new Vector3(0.415f * _buildScale, 0.205f * _heightScale, 0.258f * _buildScale), matJersey);
            CreatePart(PrimitiveType.Sphere, "PecLeft", _spine,
                new Vector3(-0.088f * _buildScale, 0.385f * _heightScale, 0.072f * _buildScale),
                new Vector3(0.175f * _buildScale, 0.135f * _heightScale, 0.145f * _buildScale), matJersey);
            CreatePart(PrimitiveType.Sphere, "PecRight", _spine,
                new Vector3(0.088f * _buildScale, 0.385f * _heightScale, 0.072f * _buildScale),
                new Vector3(0.175f * _buildScale, 0.135f * _heightScale, 0.145f * _buildScale), matJersey);
            GameObject trapL = CreatePart(PrimitiveType.Capsule, "TrapLeft", _spine,
                new Vector3(-0.11f * _buildScale, 0.495f * _heightScale, -0.005f),
                new Vector3(0.095f * _buildScale, 0.11f * _heightScale, 0.105f * _buildScale), matJersey);
            trapL.transform.localRotation = Quaternion.Euler(0f, 0f, 52f);
            GameObject trapR = CreatePart(PrimitiveType.Capsule, "TrapRight", _spine,
                new Vector3(0.11f * _buildScale, 0.495f * _heightScale, -0.005f),
                new Vector3(0.095f * _buildScale, 0.11f * _heightScale, 0.105f * _buildScale), matJersey);
            trapR.transform.localRotation = Quaternion.Euler(0f, 0f, -52f);

            // 유니폼 V-넥 칼라 + 어깨 3선 스트라이프 + 좌측 가슴 금장 엠블럼 + 전면 스폰서 포인트
            CreatePart(PrimitiveType.Cylinder, "JerseyCollar", _spine,
                new Vector3(0f, 0.52f * _heightScale, 0.008f),
                new Vector3(0.158f * _buildScale, 0.026f * _heightScale, 0.158f * _buildScale), matTrim);
            CreatePart(PrimitiveType.Cube, "VNeckInsert", _spine,
                new Vector3(0f, 0.485f * _heightScale, 0.102f * _buildScale),
                new Vector3(0.068f * _buildScale, 0.048f * _heightScale, 0.032f * _buildScale), matSkin);
            // 좌측 가슴 구단 엠블럼(골드 테두리 + 팀 방패)
            CreatePart(PrimitiveType.Cube, "ClubCrestRim", _spine,
                new Vector3(-0.098f * _buildScale, 0.405f * _heightScale, 0.138f * _buildScale),
                new Vector3(0.056f * _buildScale, 0.064f * _heightScale, 0.012f), matGoldCrest);
            CreatePart(PrimitiveType.Cube, "ClubCrestInner", _spine,
                new Vector3(-0.098f * _buildScale, 0.405f * _heightScale, 0.143f * _buildScale),
                new Vector3(0.040f * _buildScale, 0.048f * _heightScale, 0.008f), matTrim);
            // 우측 가슴 브랜드 뱃지 + 중앙 스폰서 바
            CreatePart(PrimitiveType.Cube, "BrandMark", _spine,
                new Vector3(0.092f * _buildScale, 0.410f * _heightScale, 0.138f * _buildScale),
                new Vector3(0.042f * _buildScale, 0.022f * _heightScale, 0.010f), matTrim);
            CreatePart(PrimitiveType.Cube, "ChestSponsorBar", _spine,
                new Vector3(0f, 0.318f * _heightScale, 0.134f * _buildScale),
                new Vector3(0.24f * _buildScale, 0.032f * _heightScale, 0.014f), matTrim);

            // 등번호 3D 백넘버 플레이트 (고해상도 숫자 텍스처로 각 선수 실제 등번호 선명하게 표시!)
            BuildJerseyBackNumber(_spine, jerseyNum, trim);

            // 동적 흔들림 유니폼 하단 옷자락 4면 플랩(앞/뒤/좌/우) — 질주·점프·턴 시 바람에 펄럭임!
            BuildDynamicJerseyHemFlaps(_spine, matJersey, matJerseyDeep, matTrim);

            // 목(Neck) & FC27 정밀 두상/얼굴 조형
            _head = CreateNode("HeadPivot", _spine, new Vector3(0f, 0.54f * _heightScale, 0f));
            float headScale = Mathf.Lerp(1f, _heightScale, 0.42f);

            CreatePart(PrimitiveType.Cylinder, "Neck", _head,
                new Vector3(0f, 0.038f * headScale, 0f),
                new Vector3(0.106f * headScale, 0.058f * headScale, 0.106f * headScale), matSkin);

            // 두상 + 광대뼈 + 턱선 + 콧대/코끝 + 입술 + 귀 + 3중 레이어 눈동자(흰자/홍채/동공/하이라이트)
            CreatePart(PrimitiveType.Sphere, "HeadSkull", _head,
                new Vector3(0f, 0.174f * headScale, 0f),
                new Vector3(0.242f * headScale, 0.272f * headScale, 0.258f * headScale), matSkin);
            CreatePart(PrimitiveType.Sphere, "CheekLeft", _head,
                new Vector3(-0.072f * headScale, 0.148f * headScale, 0.088f * headScale),
                new Vector3(0.088f * headScale, 0.072f * headScale, 0.076f * headScale), matSkin);
            CreatePart(PrimitiveType.Sphere, "CheekRight", _head,
                new Vector3(0.072f * headScale, 0.148f * headScale, 0.088f * headScale),
                new Vector3(0.088f * headScale, 0.072f * headScale, 0.076f * headScale), matSkin);
            CreatePart(PrimitiveType.Sphere, "JawChin", _head,
                new Vector3(0f, 0.102f * headScale, 0.032f * headScale),
                new Vector3(0.168f * headScale, 0.132f * headScale, 0.182f * headScale), matSkin);
            GameObject noseBridge = CreatePart(PrimitiveType.Capsule, "NoseBridge", _head,
                new Vector3(0f, 0.168f * headScale, 0.126f * headScale),
                new Vector3(0.028f * headScale, 0.032f * headScale, 0.032f * headScale), matSkin);
            noseBridge.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            CreatePart(PrimitiveType.Sphere, "NoseTip", _head,
                new Vector3(0f, 0.148f * headScale, 0.138f * headScale),
                new Vector3(0.034f * headScale, 0.026f * headScale, 0.032f * headScale), matSkin);
            CreatePart(PrimitiveType.Capsule, "UpperLip", _head,
                new Vector3(0f, 0.114f * headScale, 0.121f * headScale),
                new Vector3(0.048f * headScale, 0.011f * headScale, 0.016f * headScale), matLip).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            CreatePart(PrimitiveType.Capsule, "LowerLip", _head,
                new Vector3(0f, 0.105f * headScale, 0.120f * headScale),
                new Vector3(0.042f * headScale, 0.012f * headScale, 0.016f * headScale), matLip).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            CreatePart(PrimitiveType.Sphere, "LeftEar", _head,
                new Vector3(-0.122f * headScale, 0.165f * headScale, -0.005f),
                new Vector3(0.030f * headScale, 0.056f * headScale, 0.040f * headScale), matSkin);
            CreatePart(PrimitiveType.Sphere, "RightEar", _head,
                new Vector3(0.122f * headScale, 0.165f * headScale, -0.005f),
                new Vector3(0.030f * headScale, 0.056f * headScale, 0.040f * headScale), matSkin);

            // 3중 레이어 눈동자 (흰자 + 홍채 + 동공 + 미세 광택 캐치라이트) & 입체 눈썹
            CreatePart(PrimitiveType.Sphere, "LeftSclera", _head,
                new Vector3(-0.046f * headScale, 0.184f * headScale, 0.114f * headScale),
                new Vector3(0.040f * headScale, 0.024f * headScale, 0.022f * headScale), matWhite);
            CreatePart(PrimitiveType.Sphere, "RightSclera", _head,
                new Vector3(0.046f * headScale, 0.184f * headScale, 0.114f * headScale),
                new Vector3(0.040f * headScale, 0.024f * headScale, 0.022f * headScale), matWhite);
            CreatePart(PrimitiveType.Sphere, "LeftIris", _head,
                new Vector3(-0.046f * headScale, 0.184f * headScale, 0.123f * headScale),
                new Vector3(0.021f * headScale, 0.021f * headScale, 0.012f * headScale), matIris);
            CreatePart(PrimitiveType.Sphere, "RightIris", _head,
                new Vector3(0.046f * headScale, 0.184f * headScale, 0.123f * headScale),
                new Vector3(0.021f * headScale, 0.021f * headScale, 0.012f * headScale), matIris);
            CreatePart(PrimitiveType.Sphere, "LeftPupil", _head,
                new Vector3(-0.046f * headScale, 0.184f * headScale, 0.128f * headScale),
                new Vector3(0.011f * headScale, 0.011f * headScale, 0.008f * headScale), matDark);
            CreatePart(PrimitiveType.Sphere, "RightPupil", _head,
                new Vector3(0.046f * headScale, 0.184f * headScale, 0.128f * headScale),
                new Vector3(0.011f * headScale, 0.011f * headScale, 0.008f * headScale), matDark);
            CreatePart(PrimitiveType.Sphere, "LeftCatchlight", _head,
                new Vector3(-0.042f * headScale, 0.187f * headScale, 0.132f * headScale),
                Vector3.one * (0.0045f * headScale), matWhite);
            CreatePart(PrimitiveType.Sphere, "RightCatchlight", _head,
                new Vector3(0.050f * headScale, 0.187f * headScale, 0.132f * headScale),
                Vector3.one * (0.0045f * headScale), matWhite);

            GameObject lb = CreatePart(PrimitiveType.Cube, "LeftBrow", _head,
                new Vector3(-0.046f * headScale, 0.205f * headScale, 0.118f * headScale),
                new Vector3(0.048f * headScale, 0.011f * headScale, 0.016f * headScale), matHair);
            lb.transform.localRotation = Quaternion.Euler(0f, 10f, -6f);
            GameObject rb = CreatePart(PrimitiveType.Cube, "RightBrow", _head,
                new Vector3(0.046f * headScale, 0.205f * headScale, 0.118f * headScale),
                new Vector3(0.048f * headScale, 0.011f * headScale, 0.016f * headScale), matHair);
            rb.transform.localRotation = Quaternion.Euler(0f, -10f, 6f);

            // 랜덤 헤어스타일 생성 (다층 머리카락 가닥 + 동적 물리 흔들림 등록!)
            _hairRoot = CreateNode("HairRoot", _head, new Vector3(0f, 0.174f * headScale, 0f));
            _hairRoot.localScale = Vector3.one * headScale;
            HairStyleType hairType = profile != null ? profile.hairStyle : HairStyleType.ShortCrop;
            BuildHairStyle(hairType, matHair, matTrim);

            // 양팔 (삼각근 -> 흔들리는 소매 커프 -> 이두/삼두 -> 전완근 -> 손목 테이핑 -> 5손가락 관절 손!)
            Material handMat = isGoalkeeper
                ? MaterialHelper.CreateLitMaterial(new Color(0.98f, 0.90f, 0.16f), 0.55f)
                : matSkin;
            float handMult = isGoalkeeper ? 1.38f : 1.0f;

            _leftShoulder = BuildArm("LeftArm", -1f, matJersey, matTrim, matSkin, matWhite, handMat, handMult, out _leftElbow, out _leftHandRig);
            _rightShoulder = BuildArm("RightArm", 1f, matJersey, matTrim, matSkin, matWhite, handMat, handMult, out _rightElbow, out _rightHandRig);

            // 양다리 (사이드 스트라이프 반바지 + 동적 반바지 밑단 -> 대퇴사두근 -> 슬개골 -> 종아리 -> 6스터드 FC27 스피드 축구화!)
            bool rightPreferred = profile == null || profile.preferredFoot == PreferredFoot.Right;
            _leftHip = BuildLeg("LeftLeg", -1f, matShorts, matSkin, matSocks, matTrim, matBoot, matSole, matStud, !rightPreferred && !isGoalkeeper, out _leftKnee, out _leftFootTip);
            _rightHip = BuildLeg("RightLeg", 1f, matShorts, matSkin, matSocks, matTrim, matBoot, matSole, matStud, rightPreferred && !isGoalkeeper, out _rightKnee, out _rightFootTip);

            // 아크로바틱 차징 시 발끝 에너지 링
            _chargeFootAura = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _chargeFootAura.name = "ChargeFootAura";
            RemoveCollider(_chargeFootAura);
            _chargeFootAura.transform.SetParent(_rightFootTip, false);
            _chargeFootAura.transform.localPosition = Vector3.zero;
            _chargeFootAura.transform.localScale = Vector3.one * 0.36f;
            _chargeFootAura.GetComponent<Renderer>().sharedMaterial =
                MaterialHelper.CreateHdrUnlitMaterial(new Color(1f, 0.65f, 0.12f, 1f), 4.0f);
            _chargeFootAura.SetActive(false);

            // 바닥 플레이어 링 마커 (더 얇고 세련된 링으로 업그레이드)
            _groundIndicatorObj = null;
            if (!isGoalkeeper)
            {
                GameObject baseRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
                baseRing.name = "GroundIndicator";
                RemoveCollider(baseRing);
                baseRing.transform.SetParent(transform, false);
                baseRing.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                baseRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                baseRing.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
                Renderer gr = baseRing.GetComponent<Renderer>();
                gr.sharedMaterial = MaterialHelper.CreateAdditiveVfxMaterial(jersey, 2.0f, useRing: true);
                gr.shadowCastingMode = ShadowCastingMode.Off;
                _groundIndicatorRenderer = gr;
                _teamJerseyColor = jersey;
                _groundIndicatorObj = baseRing;

                // 피파 스타일 머리 위 조종 마커 (역삼각형/다이아몬드, 현재 조종 중인 선수만 활성화)
                GameObject cursorObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cursorObj.name = "HumanControlMarker";
                RemoveCollider(cursorObj);
                cursorObj.transform.SetParent(transform, false);
                cursorObj.transform.localPosition = new Vector3(0f, 2.35f * _heightScale, 0f);
                cursorObj.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                cursorObj.transform.localScale = new Vector3(0.28f, 0.28f, 0.28f);
                Renderer cr = cursorObj.GetComponent<Renderer>();
                cr.sharedMaterial = MaterialHelper.CreateHdrUnlitMaterial(new Color(0.18f, 0.78f, 1.0f), 2.8f);
                cr.shadowCastingMode = ShadowCastingMode.Off;
                cursorObj.SetActive(false);
                _overheadCursorObj = cursorObj;
                _overheadCursorRenderer = cr;

                Material fifaNeonMat = MaterialHelper.CreateHdrUnlitMaterial(new Color(0.45f, 1.0f, 0.08f, 0.98f), 2.3f);

                _humanRingObj = new GameObject("FifaControlRing");
                _humanRingObj.transform.SetParent(transform, false);
                _humanRingObj.transform.localPosition = new Vector3(0f, 0.025f, 0f);
                MeshFilter rf = _humanRingObj.AddComponent<MeshFilter>();
                rf.sharedMesh = GetFifaRingMesh();
                MeshRenderer rr = _humanRingObj.AddComponent<MeshRenderer>();
                rr.sharedMaterial = fifaNeonMat;
                rr.shadowCastingMode = ShadowCastingMode.Off;
                _humanRingObj.SetActive(false);

                GameObject arrowPivot = new GameObject("FifaDirArrowPivot");
                arrowPivot.transform.SetParent(transform, false);
                arrowPivot.transform.localPosition = new Vector3(0f, 0.028f, 0f);
                _humanDirArrowPivot = arrowPivot.transform;

                GameObject arrowTri = new GameObject("FifaDirTriangle");
                arrowTri.transform.SetParent(_humanDirArrowPivot, false);
                arrowTri.transform.localPosition = new Vector3(0f, 0f, 1.12f);
                MeshFilter tf = arrowTri.AddComponent<MeshFilter>();
                tf.sharedMesh = GetDirectionTriangleMesh();
                MeshRenderer tr = arrowTri.AddComponent<MeshRenderer>();
                tr.sharedMaterial = fifaNeonMat;
                tr.shadowCastingMode = ShadowCastingMode.Off;

                _humanDirArrowPivot.gameObject.SetActive(false);
            }

            _hasCustomModel = false;
            _customModelRoot = null;
            _skinnedMixamoRig = null;
            if (profile != null && !string.IsNullOrEmpty(profile.customModelResourcePath))
            {
                TryApplyCustomModelOverlay(profile);
            }

            CacheFirstPersonHiddenRenderers();
            SetFirstPersonViewMode(IsFirstPersonMode);
        }

        private void HideProceduralBodyRenderers()
        {
            if (_pelvis == null) return;
            Renderer[] primRenderers = _pelvis.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < primRenderers.Length; i++)
            {
                Renderer pr = primRenderers[i];
                if (pr == null) continue;
                if (_chargeFootAura != null && pr.transform.IsChildOf(_chargeFootAura.transform))
                    continue;
                pr.enabled = false;
            }
        }

        private void TryApplyCustomModelOverlay(PlayerProfile profile)
        {
            if (_bodyRoot == null || profile == null || string.IsNullOrEmpty(profile.customModelResourcePath))
                return;

            string modelPath = profile.customModelResourcePath;
            float targetHeight = Mathf.Clamp(profile.heightCm * 0.01f, 1.55f, 2.08f);
            float baseRootY = 0.92f * _heightScale;

            // 1) 리깅된 GLB(.bytes TextAsset) 우선 시도 -> 실제 Mixamo 54본 SkinnedMeshRenderer로 로드!
            SkinnedMixamoHandle rigged = RuntimeSkinnedGlbLoader.TryInstantiate(
                modelPath,
                profile.customTextureResourcePath,
                _bodyRoot,
                targetHeight,
                baseRootY);
            if (rigged != null && rigged.ModelRoot != null)
            {
                HideProceduralBodyRenderers();
                _skinnedMixamoRig = rigged;
                _customModelRoot = rigged.ModelRoot;
                _hasCustomModel = true;
                return;
            }

            // 2) 정적 3D 프리팹(.obj 등) 폴백
            if (!_customModelPrefabCache.TryGetValue(modelPath, out GameObject prefab) || prefab == null)
            {
                prefab = Resources.Load<GameObject>(modelPath);
                if (prefab != null)
                    _customModelPrefabCache[modelPath] = prefab;
            }

            if (prefab == null)
            {
                Debug.LogWarning($"[PlayerVisualRig] 커스텀 모델 리소스를 찾을 수 없습니다: Resources/{modelPath}");
                return;
            }

            HideProceduralBodyRenderers();

            GameObject modelInst = Instantiate(prefab, _bodyRoot, false);
            modelInst.name = "CustomCharacterModel";

            Collider[] cols = modelInst.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (Application.isPlaying) Destroy(cols[i]);
                else DestroyImmediate(cols[i]);
            }

            // URP 호환 Lit 머티리얼 + 전용 BaseColor 텍스처 강제 적용 (핑크 셰이더 원천 차단!)
            Material customMat = null;
            if (!string.IsNullOrEmpty(profile.customTextureResourcePath))
            {
                string texPath = profile.customTextureResourcePath;
                if (!_customModelMatCache.TryGetValue(texPath, out customMat) || customMat == null)
                {
                    Texture2D tex = Resources.Load<Texture2D>(texPath);
                    if (tex != null)
                    {
                        customMat = MaterialHelper.CreateLitMaterial(Color.white, smoothness: 0.1f, metallic: 0.0f);
                        if (customMat.HasProperty("_Smoothness")) customMat.SetFloat("_Smoothness", 0.1f);
                        if (customMat.HasProperty("_Glossiness")) customMat.SetFloat("_Glossiness", 0.1f);
                        if (customMat.HasProperty("_BumpMap")) customMat.SetTexture("_BumpMap", null);
                        if (customMat.HasProperty("_BumpScale")) customMat.SetFloat("_BumpScale", 0f);
                        customMat.DisableKeyword("_NORMALMAP");
                        if (customMat.HasProperty("_EnvironmentReflections"))
                        {
                            customMat.SetFloat("_EnvironmentReflections", 0f);
                            customMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                        }
                        if (customMat.HasProperty("_SpecularHighlights"))
                        {
                            customMat.SetFloat("_SpecularHighlights", 0f);
                            customMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                        }
                        customMat.mainTexture = tex;
                        if (customMat.HasProperty("_BaseMap"))
                            customMat.SetTexture("_BaseMap", tex);
                        _customModelMatCache[texPath] = customMat;
                    }
                }
            }

            // 원본 메쉬 바운딩 박스 기준 자동 키 스케일(187cm) & 잔디 접지 정렬!
            bool hasBounds = false;
            Bounds combinedLocalBounds = new Bounds(Vector3.zero, Vector3.zero);
            MeshFilter[] meshFilters = modelInst.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                if (meshFilters[i] == null || meshFilters[i].sharedMesh == null) continue;
                Bounds b = meshFilters[i].sharedMesh.bounds;
                if (!hasBounds)
                {
                    combinedLocalBounds = b;
                    hasBounds = true;
                }
                else
                {
                    combinedLocalBounds.Encapsulate(b);
                }
            }

            Renderer[] modelRenderers = modelInst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < modelRenderers.Length; i++)
            {
                Renderer r = modelRenderers[i];
                if (r == null) continue;
                if (customMat != null)
                    r.sharedMaterial = customMat;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            float rawHeight = hasBounds ? Mathf.Max(0.05f, combinedLocalBounds.size.y) : 1.0f;
            float uniformScale = targetHeight / rawHeight;

            modelInst.transform.localRotation = Quaternion.identity;
            modelInst.transform.localScale = Vector3.one * uniformScale;

            float minY = hasBounds ? combinedLocalBounds.min.y : 0f;
            float centerX = hasBounds ? combinedLocalBounds.center.x : 0f;
            float centerZ = hasBounds ? combinedLocalBounds.center.z : 0f;
            modelInst.transform.localPosition = new Vector3(
                -centerX * uniformScale,
                -baseRootY - minY * uniformScale,
                -centerZ * uniformScale);

            _hasCustomModel = true;
            _customModelRoot = modelInst.transform;
        }

        private void CacheFirstPersonHiddenRenderers()
        {
            _firstPersonHiddenRenderers.Clear();
            if (_hasCustomModel && _customModelRoot != null)
            {
                Renderer[] customRenderers = _customModelRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < customRenderers.Length; i++)
                {
                    if (customRenderers[i] != null)
                        _firstPersonHiddenRenderers.Add(customRenderers[i]);
                }
                return;
            }
            if (_spine == null) return;

            Renderer[] spineRenderers = _spine.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < spineRenderers.Length; i++)
            {
                Renderer r = spineRenderers[i];
                if (r == null) continue;

                // 전완근·손목 테이핑·손(_leftElbow / _rightElbow 하위)은 1인칭 달리기 시 시야 양옆에 자연스럽게 보이도록 유지!
                if ((_leftElbow != null && r.transform.IsChildOf(_leftElbow)) ||
                    (_rightElbow != null && r.transform.IsChildOf(_rightElbow)))
                {
                    continue;
                }

                // 머리·헤어·목·유니폼 칼라·상체 흉곽은 ShadowsOnly로 전환해 카메라 클리핑을 완벽히 차단하면서 잔디 그림자는 그대로 유지!
                _firstPersonHiddenRenderers.Add(r);
            }
        }

        public void SetFirstPersonViewMode(bool firstPerson)
        {
            IsFirstPersonMode = firstPerson;
            ShadowCastingMode mode = firstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            for (int i = 0; i < _firstPersonHiddenRenderers.Count; i++)
            {
                if (_firstPersonHiddenRenderers[i] != null)
                    _firstPersonHiddenRenderers[i].shadowCastingMode = mode;
            }

            if (_groundIndicatorObj != null)
                _groundIndicatorObj.SetActive(!_indicatorsSuppressed && !firstPerson && !_isControlledPlayer);
            if (_humanRingObj != null)
                _humanRingObj.SetActive(!_indicatorsSuppressed && !firstPerson && _isControlledPlayer);
            if (_humanDirArrowPivot != null)
                _humanDirArrowPivot.gameObject.SetActive(!_indicatorsSuppressed && !firstPerson && _isControlledPlayer);
        }

        private void RefreshOverheadCursorVisual()
        {
            if (_overheadCursorObj == null) return;

            bool show = !_indicatorsSuppressed && (_isControlledPlayer || _isOpponentCursor || _isNextSwitchTarget);
            _overheadCursorObj.SetActive(show);
            if (!show) return;

            // 피파식 커서 위계: 1) 현재 조작(시안/하늘색) -> 2) 상대 액티브(빨간색) -> 3) 다음 전환 미리보기(반투명 화이트/아이스 그레이, 살짝 작게)
            Color col;
            float scale;
            if (_isControlledPlayer)
            {
                col = new Color(0.18f, 0.84f, 1.0f) * 2.6f;
                col.a = 1f;
                scale = 0.28f;
            }
            else if (_isOpponentCursor)
            {
                col = new Color(1.0f, 0.24f, 0.22f) * 2.6f;
                col.a = 1f;
                scale = 0.26f;
            }
            else
            {
                col = new Color(0.92f, 0.96f, 1.0f, 0.72f) * 1.45f;
                col.a = 0.75f;
                scale = 0.20f;
            }

            _overheadCursorObj.transform.localScale = new Vector3(scale, scale, scale);
            if (_overheadCursorRenderer != null && _overheadCursorRenderer.sharedMaterial != null)
            {
                if (_overheadCursorRenderer.sharedMaterial.HasProperty("_BaseColor"))
                    _overheadCursorRenderer.sharedMaterial.SetColor("_BaseColor", col);
                if (_overheadCursorRenderer.sharedMaterial.HasProperty("_Color"))
                    _overheadCursorRenderer.sharedMaterial.SetColor("_Color", col);
            }
        }

        public void SetNextSwitchIndicator(bool isNextTarget)
        {
            if (_isNextSwitchTarget == isNextTarget) return;
            _isNextSwitchTarget = isNextTarget;
            RefreshOverheadCursorVisual();
        }

        public bool IsIndicatorsSuppressed => _indicatorsSuppressed;

        public void SetIndicatorsSuppressed(bool suppressed)
        {
            _indicatorsSuppressed = suppressed;

            RefreshOverheadCursorVisual();
            if (_humanRingObj != null)
                _humanRingObj.SetActive(!suppressed && _isControlledPlayer && !IsFirstPersonMode);
            if (_humanDirArrowPivot != null)
                _humanDirArrowPivot.gameObject.SetActive(!suppressed && _isControlledPlayer && !IsFirstPersonMode);
            if (_groundIndicatorObj != null)
                _groundIndicatorObj.SetActive(!suppressed && !_isControlledPlayer && !IsFirstPersonMode);
        }

        public void SetOpponentCursorHighlight(bool isOpponentActive)
        {
            _isOpponentCursor = isOpponentActive;
            RefreshOverheadCursorVisual();
        }

        public void SetControlledPlayerHighlight(bool isControlled)
        {
            _isControlledPlayer = isControlled;
            if (isControlled)
                _isNextSwitchTarget = false;
            RefreshOverheadCursorVisual();

            if (_humanRingObj != null)
                _humanRingObj.SetActive(!_indicatorsSuppressed && isControlled && !IsFirstPersonMode);

            if (_humanDirArrowPivot != null)
                _humanDirArrowPivot.gameObject.SetActive(!_indicatorsSuppressed && isControlled && !IsFirstPersonMode);

            if (_groundIndicatorObj != null)
            {
                _groundIndicatorObj.SetActive(!_indicatorsSuppressed && !isControlled && !IsFirstPersonMode);
                _groundIndicatorObj.transform.localScale = new Vector3(0.76f, 0.008f, 0.76f);
            }

            if (_groundIndicatorRenderer != null && _groundIndicatorRenderer.material != null)
                _groundIndicatorRenderer.material.color = new Color(_teamJerseyColor.r, _teamJerseyColor.g, _teamJerseyColor.b, 0.45f);
        }

        public void UpdateControlDirectionArrow(Vector2 moveInput, Vector3 fallbackForward)
        {
            if (_humanDirArrowPivot == null || !_isControlledPlayer || IsReplayPoseOverride || _indicatorsSuppressed) return;

            if (moveInput.sqrMagnitude > 0.04f)
            {
                _lastControlDir = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
            }
            else if (_lastControlDir.sqrMagnitude < 0.01f)
            {
                Vector3 f = new Vector3(fallbackForward.x, 0f, fallbackForward.z);
                _lastControlDir = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.right;
            }

            Quaternion wantRot = Quaternion.LookRotation(_lastControlDir, Vector3.up);
            _humanDirArrowPivot.rotation = Quaternion.Slerp(_humanDirArrowPivot.rotation, wantRot, Mathf.Clamp01(Time.deltaTime * 24f));
        }

        public Vector3 GetFirstPersonEyeWorldPosition(Vector3 facingForward)
        {
            float rootY = _bodyRoot != null
                ? _bodyRoot.position.y
                : (transform.position.y + 0.92f * _heightScale);
            float eyeY = rootY + 0.62f * _heightScale;
            return new Vector3(transform.position.x, eyeY, transform.position.z) + facingForward * 0.16f;
        }

        private void BuildDynamicJerseyHemFlaps(Transform spineParent, Material matJersey, Material matJerseyDeep, Material matTrim)
        {
            // 허리 라인 둘레에 4면 동적 옷자락 플랩(앞/뒤/좌/우)을 배치해 달리기·점프·회전 시 실제 천처럼 흔들리게 구성!
            float hemY = 0.045f * _heightScale;
            float hemH = 0.095f * _heightScale;

            // 앞자락
            Transform fPivot = CreateNode("JerseyHemFrontPivot", spineParent, new Vector3(0f, hemY, 0.106f * _buildScale));
            CreatePart(PrimitiveType.Cube, "JerseyHemFront", fPivot, new Vector3(0f, -hemH * 0.45f, 0f),
                new Vector3(0.28f * _buildScale, hemH, 0.022f), matJersey);
            CreatePart(PrimitiveType.Cube, "JerseyHemFrontTrim", fPivot, new Vector3(0f, -hemH * 0.90f, 0.003f),
                new Vector3(0.282f * _buildScale, 0.012f * _heightScale, 0.020f), matTrim);
            _clothFlaps.Add(new ClothFlapNode { pivot = fPivot, restRot = Quaternion.identity, windAxisPitch = -1f, windAxisRoll = 0.15f, flutterAmp = 10f, phaseOffset = 0.0f });

            // 뒷자락 (질주 시 바람을 받아 가장 역동적으로 뒤로 나부낌!)
            Transform bPivot = CreateNode("JerseyHemBackPivot", spineParent, new Vector3(0f, hemY, -0.106f * _buildScale));
            CreatePart(PrimitiveType.Cube, "JerseyHemBack", bPivot, new Vector3(0f, -hemH * 0.48f, 0f),
                new Vector3(0.29f * _buildScale, hemH * 1.08f, 0.022f), matJerseyDeep);
            CreatePart(PrimitiveType.Cube, "JerseyHemBackTrim", bPivot, new Vector3(0f, -hemH * 0.96f, -0.003f),
                new Vector3(0.292f * _buildScale, 0.012f * _heightScale, 0.020f), matTrim);
            _clothFlaps.Add(new ClothFlapNode { pivot = bPivot, restRot = Quaternion.identity, windAxisPitch = 1.65f, windAxisRoll = 0.25f, flutterAmp = 16f, phaseOffset = 1.4f });

            // 좌측 옷자락
            Transform lPivot = CreateNode("JerseyHemLeftPivot", spineParent, new Vector3(-0.162f * _buildScale, hemY, 0f));
            CreatePart(PrimitiveType.Cube, "JerseyHemLeft", lPivot, new Vector3(0f, -hemH * 0.45f, 0f),
                new Vector3(0.022f, hemH, 0.195f * _buildScale), matJersey);
            _clothFlaps.Add(new ClothFlapNode { pivot = lPivot, restRot = Quaternion.identity, windAxisPitch = 0.35f, windAxisRoll = -1.15f, flutterAmp = 12f, phaseOffset = 2.6f });

            // 우측 옷자락
            Transform rPivot = CreateNode("JerseyHemRightPivot", spineParent, new Vector3(0.162f * _buildScale, hemY, 0f));
            CreatePart(PrimitiveType.Cube, "JerseyHemRight", rPivot, new Vector3(0f, -hemH * 0.45f, 0f),
                new Vector3(0.022f, hemH, 0.195f * _buildScale), matJersey);
            _clothFlaps.Add(new ClothFlapNode { pivot = rPivot, restRot = Quaternion.identity, windAxisPitch = 0.35f, windAxisRoll = 1.15f, flutterAmp = 12f, phaseOffset = 4.1f });
        }

        private void BuildJerseyBackNumber(Transform spineParent, int number, Color trimColor)
        {
            number = Mathf.Clamp(number, 1, 99);
            Color ink = trimColor.grayscale > 0.45f ? trimColor : Color.white;
            string cacheKey = $"{number}_{ColorUtility.ToHtmlStringRGB(ink)}";
            if (!_jerseyBackNumberMatCache.TryGetValue(cacheKey, out Material numMat) || numMat == null)
            {
                Texture2D tex = BuildCrispDigitTexture(number, ink);
                Shader s = Shader.Find("Sprites/Default");
                if (s == null) s = MaterialHelper.GetUnlitShader();
                numMat = new Material(s);
                numMat.mainTexture = tex;
                if (numMat.HasProperty("_BaseMap")) numMat.SetTexture("_BaseMap", tex);
                if (numMat.HasProperty("_Color")) numMat.SetColor("_Color", Color.white);
                if (numMat.HasProperty("_BaseColor")) numMat.SetColor("_BaseColor", Color.white);
                _jerseyBackNumberMatCache[cacheKey] = numMat;
            }

            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "JerseyBackNumber_" + number;
            RemoveCollider(q);
            q.transform.SetParent(spineParent, false);
            q.transform.localPosition = new Vector3(0f, 0.31f * _heightScale, -0.138f * _buildScale);
            q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            q.transform.localScale = new Vector3(0.22f * _buildScale, 0.22f * _heightScale, 1f);
            Renderer r = q.GetComponent<Renderer>();
            r.sharedMaterial = numMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static Texture2D BuildCrispDigitTexture(int number, Color fg)
        {
            // 7-세그먼트 스포츠 폰트 스타일 고해상도 등번호 텍스처(128x128, 투명 배경 + 미세 윤곽)
            const int sz = 128;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            Color[] px = new Color[sz * sz];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);

            string s = number.ToString();
            if (s.Length == 1)
            {
                DrawBoldSportDigit(px, sz, s[0] - '0', 36, 20, 56, 88, fg);
            }
            else
            {
                DrawBoldSportDigit(px, sz, s[0] - '0', 10, 22, 48, 84, fg);
                DrawBoldSportDigit(px, sz, s[1] - '0', 68, 22, 48, 84, fg);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        private static void DrawBoldSportDigit(Color[] px, int sz, int digit, int ox, int oy, int w, int h, Color fg)
        {
            // 비트마스크: 0=Top, 1=Mid, 2=Bot, 3=TopL, 4=TopR, 5=BotL, 6=BotR
            int[] masks = { 0b1111101, 0b1010000, 0b0110111, 0b1010111, 0b1011010, 0b1001111, 0b1101111, 0b1010001, 0b1111111, 0b1011111 };
            int m = masks[Mathf.Clamp(digit, 0, 9)];
            int t = Mathf.Max(8, w / 4);
            int midY = oy + h / 2 - t / 2;

            void Fill(int x0, int y0, int rw, int rh)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(sz, y0 + rh); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(sz, x0 + rw); x++)
                        px[y * sz + x] = fg;
            }

            if ((m & (1 << 0)) != 0) Fill(ox, oy + h - t, w, t);          // Top
            if ((m & (1 << 1)) != 0) Fill(ox, midY, w, t);                // Mid
            if ((m & (1 << 2)) != 0) Fill(ox, oy, w, t);                  // Bot
            if ((m & (1 << 3)) != 0) Fill(ox, midY, t, h - (midY - oy));  // TopL
            if ((m & (1 << 4)) != 0) Fill(ox + w - t, midY, t, h - (midY - oy)); // TopR
            if ((m & (1 << 5)) != 0) Fill(ox, oy, t, midY - oy + t);      // BotL
            if ((m & (1 << 6)) != 0) Fill(ox + w - t, oy, t, midY - oy + t); // BotR
        }

        private Transform BuildArm(
            string name,
            float sideSign,
            Material matSleeve,
            Material matTrim,
            Material matSkin,
            Material matTape,
            Material matHand,
            float handScale,
            out Transform elbowPivot,
            out HandRig handRig)
        {
            // 어깨 피벗을 흉곽 바깥쪽으로 넉넉하게 배치해 세레머니·달리기 시 팔 뚫림(클리핑) 원천 차단!
            Transform shoulder = CreateNode(name + "Shoulder", _spine,
                new Vector3(sideSign * 0.262f * _buildScale, 0.455f * _heightScale, 0.006f));

            // 삼각근 어깨 캡 & 반팔 소매 + 바람에 살짝 흔들리는 소매 끝단 커프
            CreatePart(PrimitiveType.Sphere, "DeltoidCap", shoulder,
                Vector3.zero, new Vector3(0.132f * _buildScale, 0.132f * _heightScale, 0.132f * _buildScale), matSleeve);
            CreatePart(PrimitiveType.Capsule, "UpperSleeve", shoulder,
                new Vector3(0f, -0.090f * _heightScale, 0f),
                new Vector3(0.118f * _buildScale, 0.100f * _heightScale, 0.118f * _buildScale), matSleeve);

            Transform sleeveCuffPivot = CreateNode(name + "SleeveCuffPivot", shoulder, new Vector3(0f, -0.155f * _heightScale, 0f));
            CreatePart(PrimitiveType.Cylinder, "SleeveFlap", sleeveCuffPivot,
                new Vector3(0f, -0.015f * _heightScale, 0f),
                new Vector3(0.124f * _buildScale, 0.020f * _heightScale, 0.124f * _buildScale), matSleeve);
            CreatePart(PrimitiveType.Cylinder, "SleeveCuffTrim", sleeveCuffPivot,
                new Vector3(0f, -0.030f * _heightScale, 0f),
                new Vector3(0.122f * _buildScale, 0.010f * _heightScale, 0.122f * _buildScale), matTrim);
            _clothFlaps.Add(new ClothFlapNode
            {
                pivot = sleeveCuffPivot,
                restRot = Quaternion.identity,
                windAxisPitch = 0.65f,
                windAxisRoll = sideSign * 0.55f,
                flutterAmp = 9f,
                phaseOffset = sideSign < 0f ? 0.8f : 3.2f
            });

            CreatePart(PrimitiveType.Capsule, "BicepSkin", shoulder,
                new Vector3(0f, -0.20f * _heightScale, 0f),
                new Vector3(0.098f * _buildScale, 0.064f * _heightScale, 0.098f * _buildScale), matSkin);

            elbowPivot = CreateNode(name + "Elbow", shoulder, new Vector3(0f, -0.242f * _heightScale, 0f));
            CreatePart(PrimitiveType.Sphere, "ElbowJoint", elbowPivot,
                Vector3.zero, new Vector3(0.084f * _buildScale, 0.084f * _heightScale, 0.084f * _buildScale), matSkin);
            CreatePart(PrimitiveType.Capsule, "Forearm", elbowPivot,
                new Vector3(0f, -0.105f * _heightScale, 0.008f),
                new Vector3(0.084f * _buildScale, 0.118f * _heightScale, 0.084f * _buildScale), matSkin);
            CreatePart(PrimitiveType.Cylinder, "WristTape", elbowPivot,
                new Vector3(0f, -0.195f * _heightScale, 0.014f),
                new Vector3(0.074f * _buildScale, 0.018f * _heightScale, 0.074f * _buildScale), matTape);

            // FC27 정밀 5손가락 관절 손 (손바닥 + 너클 + 엄지 + 검지 + 중지·약지·소지 개별 조형 & 실시간 제스처 구동!)
            handRig = BuildArticulatedFiveFingerHand(name, sideSign, elbowPivot, matHand, handScale);
            return shoulder;
        }

        private HandRig BuildArticulatedFiveFingerHand(string armName, float sideSign, Transform elbowPivot, Material matHand, float handScale)
        {
            Transform handRoot = CreateNode(armName + "HandRoot", elbowPivot, new Vector3(0f, -0.218f * _heightScale, 0.016f));
            float hs = handScale * Mathf.Lerp(0.92f, 1.08f, (_heightScale - 0.88f) * 2.5f);

            // 해부학적 손바닥(Palm) + 너클 라인
            CreatePart(PrimitiveType.Cube, "Palm", handRoot,
                new Vector3(0f, -0.032f * hs, 0f),
                new Vector3(0.028f * hs, 0.068f * hs, 0.064f * hs), matHand);
            CreatePart(PrimitiveType.Sphere, "KnuckleRidge", handRoot,
                new Vector3(0f, -0.064f * hs, 0f),
                new Vector3(0.028f * hs, 0.022f * hs, 0.064f * hs), matHand);

            // 1) 엄지(Thumb) — 앞쪽(+Z)·안쪽으로 42° 벌어진 대향 엄지 관절
            Transform thumbPivot = CreateNode("ThumbPivot", handRoot, new Vector3(-sideSign * 0.006f * hs, -0.026f * hs, 0.030f * hs));
            thumbPivot.localRotation = Quaternion.Euler(-38f, 0f, -sideSign * 18f);
            CreatePart(PrimitiveType.Capsule, "ThumbProx", thumbPivot,
                new Vector3(0f, -0.022f * hs, 0.004f * hs),
                new Vector3(0.017f * hs, 0.022f * hs, 0.017f * hs), matHand);
            CreatePart(PrimitiveType.Capsule, "ThumbDist", thumbPivot,
                new Vector3(0f, -0.044f * hs, 0.008f * hs),
                new Vector3(0.014f * hs, 0.016f * hs, 0.014f * hs), matHand);

            // 2) 검지(Index) — 독립 피벗 (메시 하늘 가리키기 / R9 핑거왜그 시 단독으로 곧게 펴짐!)
            Transform indexPivot = CreateNode("IndexPivot", handRoot, new Vector3(0f, -0.066f * hs, 0.023f * hs));
            CreatePart(PrimitiveType.Capsule, "IndexProx", indexPivot,
                new Vector3(0f, -0.022f * hs, 0f),
                new Vector3(0.014f * hs, 0.024f * hs, 0.014f * hs), matHand);
            CreatePart(PrimitiveType.Capsule, "IndexDist", indexPivot,
                new Vector3(0f, -0.048f * hs, 0.002f * hs),
                new Vector3(0.012f * hs, 0.018f * hs, 0.012f * hs), matHand);

            // 3) 중지·약지·소지(Middle / Ring / Pinky) — 실제 손가락 길이 비율 + 자연스러운 아치 배열!
            Transform otherPivot = CreateNode("OtherFingersPivot", handRoot, new Vector3(0f, -0.066f * hs, -0.004f * hs));
            float[] zOffsets = { 0.010f, -0.008f, -0.024f };
            float[] lengths = { 0.056f, 0.050f, 0.040f };
            float[] widths = { 0.014f, 0.0135f, 0.012f };
            string[] names = { "Middle", "Ring", "Pinky" };
            for (int f = 0; f < 3; f++)
            {
                float len = lengths[f] * hs;
                float wid = widths[f] * hs;
                float zOff = zOffsets[f] * hs;
                CreatePart(PrimitiveType.Capsule, names[f] + "Prox", otherPivot,
                    new Vector3(0f, -len * 0.42f, zOff),
                    new Vector3(wid, len * 0.45f, wid), matHand);
                GameObject tip = CreatePart(PrimitiveType.Capsule, names[f] + "Dist", otherPivot,
                    new Vector3(-sideSign * 0.003f * hs, -len * 0.85f, zOff),
                    new Vector3(wid * 0.86f, len * 0.34f, wid * 0.86f), matHand);
                tip.transform.localRotation = Quaternion.Euler(0f, 0f, -sideSign * 14f);
            }

            return new HandRig
            {
                thumbPivot = thumbPivot,
                indexPivot = indexPivot,
                otherFingersPivot = otherPivot,
                sideSign = sideSign
            };
        }

        private Transform BuildLeg(
            string name,
            float sideSign,
            Material matShorts,
            Material matSkin,
            Material matSocks,
            Material matTrim,
            Material matBoot,
            Material matSole,
            Material matStud,
            bool isPreferredFoot,
            out Transform kneePivot,
            out Transform footTip)
        {
            Transform hip = CreateNode(name + "Hip", _pelvis,
                new Vector3(sideSign * 0.114f * _buildScale, -0.035f * _heightScale, 0f));

            // 반바지 통 + 측면 스트라이프 + 동적 흔들림 반바지 밑단 + 탄탄한 대퇴사두근
            CreatePart(PrimitiveType.Capsule, "ShortsLeg", hip,
                new Vector3(0f, -0.120f * _heightScale, 0f),
                new Vector3(0.172f * _buildScale, 0.132f * _heightScale, 0.172f * _buildScale), matShorts);
            CreatePart(PrimitiveType.Cube, "ShortsStripe", hip,
                new Vector3(sideSign * 0.088f * _buildScale, -0.115f * _heightScale, 0f),
                new Vector3(0.012f, 0.18f * _heightScale, 0.028f * _buildScale), matTrim);

            Transform shortsHemPivot = CreateNode(name + "ShortsHemPivot", hip, new Vector3(0f, -0.185f * _heightScale, 0f));
            CreatePart(PrimitiveType.Cylinder, "ShortsHemFlap", shortsHemPivot,
                new Vector3(0f, -0.018f * _heightScale, 0f),
                new Vector3(0.182f * _buildScale, 0.026f * _heightScale, 0.182f * _buildScale), matShorts);
            CreatePart(PrimitiveType.Cylinder, "ShortsHemTrim", shortsHemPivot,
                new Vector3(0f, -0.038f * _heightScale, 0f),
                new Vector3(0.180f * _buildScale, 0.008f * _heightScale, 0.180f * _buildScale), matTrim);
            _clothFlaps.Add(new ClothFlapNode
            {
                pivot = shortsHemPivot,
                restRot = Quaternion.identity,
                windAxisPitch = 0.85f,
                windAxisRoll = sideSign * 0.40f,
                flutterAmp = 8.5f,
                phaseOffset = sideSign < 0f ? 1.9f : 4.7f
            });

            CreatePart(PrimitiveType.Capsule, "QuadThigh", hip,
                new Vector3(0f, -0.275f * _heightScale, 0.006f),
                new Vector3(0.142f * _buildScale, 0.125f * _heightScale, 0.148f * _buildScale), matSkin);

            kneePivot = CreateNode(name + "Knee", hip, new Vector3(0f, -0.40f * _heightScale, 0f));
            CreatePart(PrimitiveType.Sphere, "Kneecap", kneePivot,
                new Vector3(0f, 0f, 0.012f),
                new Vector3(0.122f * _buildScale, 0.112f * _heightScale, 0.124f * _buildScale), matSkin);

            // 축구 스타킹 & 2중 스트라이프 커프 + 종아리 비복근 볼륨
            CreatePart(PrimitiveType.Cylinder, "SockTopCuff1", kneePivot,
                new Vector3(0f, -0.056f * _heightScale, 0f),
                new Vector3(0.128f * _buildScale, 0.014f * _heightScale, 0.128f * _buildScale), matTrim);
            CreatePart(PrimitiveType.Cylinder, "SockTopCuff2", kneePivot,
                new Vector3(0f, -0.082f * _heightScale, 0f),
                new Vector3(0.127f * _buildScale, 0.010f * _heightScale, 0.127f * _buildScale), matTrim);
            CreatePart(PrimitiveType.Capsule, "CalfSock", kneePivot,
                new Vector3(0f, -0.22f * _heightScale, -0.005f),
                new Vector3(0.118f * _buildScale, 0.195f * _heightScale, 0.126f * _buildScale), matSocks);
            CreatePart(PrimitiveType.Sphere, "CalfMuscle", kneePivot,
                new Vector3(0f, -0.155f * _heightScale, -0.028f * _buildScale),
                new Vector3(0.112f * _buildScale, 0.125f * _heightScale, 0.104f * _buildScale), matSocks);

            // FC27 유선형 스피드 축구화 (토박스 + 힐 카운터 + 설포 + 측면 스우시 라인 + 카본 솔플레이트 + 6개 메탈 스터드!)
            GameObject bootRoot = new GameObject("CleatRoot");
            bootRoot.transform.SetParent(kneePivot, false);
            bootRoot.transform.localPosition = new Vector3(0f, -0.43f * _heightScale, 0.045f);

            GameObject vamp = CreatePart(PrimitiveType.Capsule, "CleatUpper", bootRoot.transform,
                new Vector3(0f, 0.006f, 0.022f), new Vector3(0.112f, 0.138f, 0.082f), matBoot);
            vamp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart(PrimitiveType.Sphere, "HeelCounter", bootRoot.transform,
                new Vector3(0f, 0.022f, -0.068f), new Vector3(0.102f, 0.088f, 0.095f), matBoot);
            GameObject tongue = CreatePart(PrimitiveType.Cube, "LaceTongue", bootRoot.transform,
                new Vector3(0f, 0.036f, 0.018f), new Vector3(0.058f, 0.018f, 0.105f), matTrim);
            tongue.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            CreatePart(PrimitiveType.Cube, "BootSideStripe", bootRoot.transform,
                new Vector3(sideSign * 0.056f, 0.006f, 0.018f), new Vector3(0.010f, 0.022f, 0.145f), matTrim);
            CreatePart(PrimitiveType.Cube, "SolePlate", bootRoot.transform,
                new Vector3(0f, -0.034f, 0.02f), new Vector3(0.102f, 0.018f, 0.252f), matSole);

            // 바닥 6개 메탈릭 스터드 (전족부 4개 + 뒤꿈치 2개)
            float[] studZ = { 0.105f, 0.045f, -0.072f };
            for (int sz = 0; sz < studZ.Length; sz++)
            {
                CreatePart(PrimitiveType.Cylinder, "StudL_" + sz, bootRoot.transform,
                    new Vector3(-0.034f, -0.046f, studZ[sz]), new Vector3(0.016f, 0.010f, 0.016f), matStud);
                CreatePart(PrimitiveType.Cylinder, "StudR_" + sz, bootRoot.transform,
                    new Vector3(0.034f, -0.046f, studZ[sz]), new Vector3(0.016f, 0.010f, 0.016f), matStud);
            }

            // 주발 발목 골드 네온 앵클 밴드
            if (isPreferredFoot)
            {
                Material goldGlow = MaterialHelper.CreateHdrUnlitMaterial(new Color(1f, 0.85f, 0.18f), 2.5f);
                CreatePart(PrimitiveType.Cylinder, "PreferredFootBand", kneePivot,
                    new Vector3(0f, -0.365f * _heightScale, 0f),
                    new Vector3(0.136f * _buildScale, 0.016f, 0.136f * _buildScale), goldGlow);
            }

            footTip = CreateNode(name + "FootTip", bootRoot.transform, new Vector3(0f, 0f, 0.15f));
            return hip;
        }

        private void AddDynamicHairStrand(string name, Vector3 pivotPos, Quaternion restRot, Vector3 meshOffset, Vector3 meshScale, PrimitiveType prim, Material mat, float flexWeight, float phase)
        {
            Transform p = CreateNode(name + "Pivot", _hairRoot, pivotPos);
            p.localRotation = restRot;
            CreatePart(prim, name, p, meshOffset, meshScale, mat);
            _hairStrands.Add(new HairStrandNode
            {
                pivot = p,
                restRot = restRot,
                flexWeight = flexWeight,
                phaseOffset = phase
            });
        }

        private void BuildHairStyle(HairStyleType style, Material matHair, Material matBand)
        {
            switch (style)
            {
                case HairStyleType.ShortCrop:
                    CreatePart(PrimitiveType.Sphere, "HairCap", _hairRoot,
                        new Vector3(0f, 0.044f, -0.012f), new Vector3(0.256f, 0.205f, 0.266f), matHair);
                    // 앞머리·정수리 미세 흔들림 가닥 3개 추가
                    for (int i = -1; i <= 1; i++)
                    {
                        AddDynamicHairStrand("CropTuft_" + i,
                            new Vector3(i * 0.045f, 0.125f, 0.072f),
                            Quaternion.Euler(-18f, i * 10f, -i * 6f),
                            new Vector3(0f, 0.018f, 0.018f), new Vector3(0.056f, 0.038f, 0.072f),
                            PrimitiveType.Capsule, matHair, flexWeight: 0.45f, phase: i * 0.8f);
                    }
                    break;

                case HairStyleType.SpikyCrest:
                    CreatePart(PrimitiveType.Sphere, "HairBase", _hairRoot,
                        new Vector3(0f, 0.038f, -0.01f), new Vector3(0.254f, 0.188f, 0.258f), matHair);
                    for (int i = 0; i < 5; i++)
                    {
                        AddDynamicHairStrand("Spike_" + i,
                            new Vector3(0f, 0.128f - i * 0.008f, 0.070f - i * 0.038f),
                            Quaternion.Euler(-24f + i * 10f, 0f, 12f - i * 3f),
                            new Vector3(0f, 0.042f, 0f), new Vector3(0.068f, 0.088f, 0.054f),
                            PrimitiveType.Capsule, matHair, flexWeight: 0.65f, phase: i * 0.55f);
                    }
                    break;

                case HairStyleType.BigAfro:
                    CreatePart(PrimitiveType.Sphere, "AfroCore", _hairRoot,
                        new Vector3(0f, 0.075f, -0.015f), new Vector3(0.36f, 0.34f, 0.36f), matHair);
                    // 외곽 6개 볼륨 컬 클러스터가 점프·질주 시 탄력 있게 바운스!
                    Vector3[] afroOffs =
                    {
                        new Vector3(0f, 0.16f, 0.06f), new Vector3(0f, 0.15f, -0.11f),
                        new Vector3(-0.14f, 0.10f, -0.01f), new Vector3(0.14f, 0.10f, -0.01f),
                        new Vector3(-0.10f, 0.14f, 0.08f), new Vector3(0.10f, 0.14f, 0.08f)
                    };
                    for (int i = 0; i < afroOffs.Length; i++)
                    {
                        AddDynamicHairStrand("AfroPuff_" + i,
                            afroOffs[i] * 0.72f, Quaternion.identity,
                            afroOffs[i] * 0.35f, new Vector3(0.18f, 0.17f, 0.18f),
                            PrimitiveType.Sphere, matHair, flexWeight: 0.72f, phase: i * 0.9f);
                    }
                    break;

                case HairStyleType.TopKnotPonytail:
                    CreatePart(PrimitiveType.Sphere, "HairTight", _hairRoot,
                        new Vector3(0f, 0.038f, -0.01f), new Vector3(0.256f, 0.198f, 0.264f), matHair);
                    CreatePart(PrimitiveType.Sphere, "TopBun", _hairRoot,
                        new Vector3(0f, 0.155f, -0.082f), new Vector3(0.105f, 0.105f, 0.105f), matHair);
                    // 3가닥 찰랑거리는 포니테일 (질주 시 바람에 크게 휘날림!)
                    for (int i = -1; i <= 1; i++)
                    {
                        AddDynamicHairStrand("Ponytail_" + i,
                            new Vector3(i * 0.022f, 0.140f, -0.118f),
                            Quaternion.Euler(36f, i * 10f, -i * 8f),
                            new Vector3(0f, -0.085f, -0.025f), new Vector3(0.052f, 0.145f, 0.052f),
                            PrimitiveType.Capsule, matHair, flexWeight: 1.45f, phase: i * 0.7f);
                    }
                    break;

                case HairStyleType.LongDreads:
                    CreatePart(PrimitiveType.Sphere, "DreadTop", _hairRoot,
                        new Vector3(0f, 0.05f, -0.01f), new Vector3(0.278f, 0.215f, 0.282f), matHair);
                    for (int i = -3; i <= 3; i++)
                    {
                        AddDynamicHairStrand("Dread_" + i,
                            new Vector3(i * 0.038f, 0.045f, -0.105f + Mathf.Abs(i) * 0.024f),
                            Quaternion.Euler(14f, 0f, -i * 6f),
                            new Vector3(0f, -0.115f, -0.012f), new Vector3(0.042f, 0.165f, 0.042f),
                            PrimitiveType.Capsule, matHair, flexWeight: 1.35f, phase: i * 0.65f);
                    }
                    break;

                case HairStyleType.Mohawk:
                    for (int i = 0; i < 6; i++)
                    {
                        float t = i / 5f;
                        float ang = Mathf.Lerp(-32f, 52f, t);
                        Quaternion rot = Quaternion.Euler(ang, 0f, 0f);
                        Vector3 pos = rot * new Vector3(0f, 0.132f, 0f);
                        AddDynamicHairStrand("Mohawk_" + i,
                            pos, rot,
                            new Vector3(0f, 0.042f, 0f), new Vector3(0.046f, 0.108f, 0.064f),
                            PrimitiveType.Capsule, matHair, flexWeight: 0.78f, phase: i * 0.45f);
                    }
                    break;

                case HairStyleType.SidePart:
                    CreatePart(PrimitiveType.Sphere, "SideBase", _hairRoot,
                        new Vector3(0f, 0.045f, -0.005f), new Vector3(0.262f, 0.205f, 0.268f), matHair);
                    // 자연스럽게 흘러내리는 가르마 앞머리 3가닥
                    for (int i = 0; i < 3; i++)
                    {
                        AddDynamicHairStrand("SideFringe_" + i,
                            new Vector3(0.015f + i * 0.034f, 0.125f - i * 0.008f, 0.088f - i * 0.014f),
                            Quaternion.Euler(14f, -18f - i * 6f, -14f - i * 4f),
                            new Vector3(0.012f, -0.016f, 0.026f), new Vector3(0.068f, 0.046f, 0.085f),
                            PrimitiveType.Capsule, matHair, flexWeight: 0.85f, phase: i * 0.75f);
                    }
                    break;

                case HairStyleType.HeadbandLong:
                    CreatePart(PrimitiveType.Sphere, "LongTop", _hairRoot,
                        new Vector3(0f, 0.05f, -0.018f), new Vector3(0.282f, 0.230f, 0.292f), matHair);
                    CreatePart(PrimitiveType.Cylinder, "Headband", _hairRoot,
                        new Vector3(0f, 0.048f, 0.004f), new Vector3(0.278f, 0.022f, 0.278f), matBand);
                    // 뒤로 찰랑이는 5가닥 장발 스트랜드!
                    for (int i = -2; i <= 2; i++)
                    {
                        AddDynamicHairStrand("LongFlow_" + i,
                            new Vector3(i * 0.046f, 0.032f, -0.118f + Mathf.Abs(i) * 0.018f),
                            Quaternion.Euler(16f, 0f, -i * 5f),
                            new Vector3(0f, -0.105f, -0.016f), new Vector3(0.062f, 0.160f, 0.056f),
                            PrimitiveType.Capsule, matHair, flexWeight: 1.40f, phase: i * 0.6f);
                    }
                    break;
            }
        }

        public Vector3 GetFootWorldPosition(PreferredFoot foot)
        {
            Transform tip = foot == PreferredFoot.Right ? _rightFootTip : _leftFootTip;
            return tip != null ? tip.position : transform.position + Vector3.up * 0.35f;
        }

        public void GetLegWorldSegments(
            out Vector3 rightKneePos, out Vector3 rightFootPos,
            out Vector3 leftKneePos, out Vector3 leftFootPos)
        {
            Vector3 p = transform.position;
            Vector3 r = transform.right;
            rightKneePos = _rightKnee != null ? _rightKnee.position : (p + r * 0.14f + Vector3.up * 0.48f);
            rightFootPos = _rightFootTip != null ? _rightFootTip.position : (p + r * 0.14f + Vector3.up * 0.12f);
            leftKneePos = _leftKnee != null ? _leftKnee.position : (p - r * 0.14f + Vector3.up * 0.48f);
            leftFootPos = _leftFootTip != null ? _leftFootTip.position : (p - r * 0.14f + Vector3.up * 0.12f);
        }

        /// <summary>
        /// 두 선수의 실제 3D 양다리 정강이~발끝 선분 간 최단 거리를 계산한다.
        /// 허공 태클로 넘어지는 현상을 막고 실제로 다리가 닿았을 때만 접촉/반칙이 발생하도록 보장!
        /// </summary>
        public float ComputeMinimumLegDistanceTo(PlayerVisualRig otherRig, out Vector3 contactWorldPos)
        {
            contactWorldPos = transform.position + Vector3.up * 0.25f;
            if (otherRig == null) return float.MaxValue;

            GetLegWorldSegments(out Vector3 rkA, out Vector3 rfA, out Vector3 lkA, out Vector3 lfA);
            otherRig.GetLegWorldSegments(out Vector3 rkB, out Vector3 rfB, out Vector3 lkB, out Vector3 lfB);

            float best = float.MaxValue;
            Vector3 bestMid = contactWorldPos;

            CheckSegPair(rkA, rfA, rkB, rfB, ref best, ref bestMid);
            CheckSegPair(rkA, rfA, lkB, lfB, ref best, ref bestMid);
            CheckSegPair(lkA, lfA, rkB, rfB, ref best, ref bestMid);
            CheckSegPair(lkA, lfA, lkB, lfB, ref best, ref bestMid);

            contactWorldPos = bestMid;
            return best;
        }

        private static void CheckSegPair(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, ref float bestDist, ref Vector3 bestMid)
        {
            float d = SegmentToSegmentDistance(a0, a1, b0, b1, out Vector3 pA, out Vector3 pB);
            if (d < bestDist)
            {
                bestDist = d;
                bestMid = (pA + pB) * 0.5f;
            }
        }

        private static float SegmentToSegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s, t;

            if (a <= 1e-6f && e <= 1e-6f)
            {
                c1 = p1; c2 = p2;
                return Vector3.Distance(c1, c2);
            }
            if (a <= 1e-6f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }

            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
            return Vector3.Distance(c1, c2);
        }

        public void SetChargingFootAura(bool active, PreferredFoot foot)
        {
            if (_chargeFootAura == null) return;
            Transform tip = foot == PreferredFoot.Right ? _rightFootTip : _leftFootTip;
            if (tip != null && _chargeFootAura.transform.parent != tip)
            {
                _chargeFootAura.transform.SetParent(tip, false);
                _chargeFootAura.transform.localPosition = Vector3.zero;
            }
            if (_chargeFootAura.activeSelf != active)
                _chargeFootAura.SetActive(active);
        }

        public void TriggerNormalKick(PreferredFoot foot, bool finesse)
        {
            _currentAction = AnimAction.NormalKick;
            _animKickFoot = foot;
            _isFinessePose = finesse;
            _actionTimer = 0f;
            _actionDuration = 0.42f;
        }

        public void TriggerOverheadKick(PreferredFoot foot, float totalDuration = 0.78f)
        {
            _currentAction = AnimAction.OverheadKick;
            _animKickFoot = foot;
            _actionTimer = 0f;
            _actionDuration = totalDuration;
            SetChargingFootAura(true, foot);
        }

        public void TriggerScissorsVolley(PreferredFoot foot, float totalDuration = 0.68f)
        {
            _currentAction = AnimAction.ScissorsVolley;
            _animKickFoot = foot;
            _actionTimer = 0f;
            _actionDuration = totalDuration;
            SetChargingFootAura(true, foot);
        }

        public void TriggerFireTornado(PreferredFoot foot, float totalDuration = 1.48f)
        {
            _currentAction = AnimAction.FireTornado;
            _animKickFoot = foot;
            _actionTimer = 0f;
            _actionDuration = totalDuration;
            SetChargingFootAura(true, foot);
        }

        public void TriggerCloneStrike(PreferredFoot foot, float totalDuration = 0.54f, float laneSign = 0f)
        {
            _currentAction = AnimAction.CloneStrike;
            _animKickFoot = foot;
            _diveDirSign = laneSign;
            _actionTimer = 0f;
            _actionDuration = totalDuration;
            SetChargingFootAura(true, foot);
        }

        private PlayerHissatsuType _activeHissatsuAnim = PlayerHissatsuType.None;
        private HissatsuHitReactionType _activeHitReaction = HissatsuHitReactionType.None;

        /// <summary>
        /// 필살기 수비·슛·드리블에 피격된 상대 선수의 극적인 반응 모션(벽 충돌 날아감·빙결 경직·고압 감전·태풍 회전)을 재생!
        /// </summary>
        public void TriggerHissatsuHitReaction(HissatsuHitReactionType reaction, float duration = 1.45f)
        {
            if (reaction == HissatsuHitReactionType.None) return;
            _currentAction = AnimAction.HissatsuHitReact;
            _activeHitReaction = reaction;
            _actionTimer = 0f;
            _actionDuration = Mathf.Max(0.65f, duration);
            SetChargingFootAura(false, _animKickFoot);
        }

        /// <summary>
        /// 억울한 판정/불합리한 경고·퇴장에 심판 앞으로 다가가 양팔을 펼치고 고개를 저으며 강하게 항의하는 컷씬 전용 모션!
        /// </summary>
        public void TriggerRefereeProtest(float duration = 3.2f)
        {
            _currentAction = AnimAction.RefereeProtest;
            _actionTimer = 0f;
            _actionDuration = Mathf.Max(1.2f, duration);
            SetChargingFootAura(false, _animKickFoot);
        }

        /// <summary>
        /// 22인 고유 썬더일레븐 필살기별 다단계 풀바디 시그니처 모션(도약·회전·지면 강타·방패 전개·어뢰 슬라이드·시간 정지 등)을 구동한다.
        /// </summary>
        public void TriggerHissatsuSkillMotion(PlayerHissatsuType skill, PreferredFoot foot, float totalDuration = 0.95f)
        {
            if (skill == PlayerHissatsuType.FireTornado)
            {
                TriggerFireTornado(foot, totalDuration);
                return;
            }
            _currentAction = AnimAction.HissatsuSignature;
            _activeHissatsuAnim = skill;
            _animKickFoot = foot;
            _actionTimer = 0f;
            _actionDuration = Mathf.Max(0.42f, totalDuration);
            bool isShotOrPass = skill == PlayerHissatsuType.GodKnows
                             || skill == PlayerHissatsuType.TenkuuOtoshi
                             || skill == PlayerHissatsuType.EternalBlizzard
                             || skill == PlayerHissatsuType.BakunetsuStorm
                             || skill == PlayerHissatsuType.TigerDrive
                             || skill == PlayerHissatsuType.EmperorPenguin2
                             || skill == PlayerHissatsuType.WolfLegend
                             || skill == PlayerHissatsuType.BananaShot;
            SetChargingFootAura(isShotOrPass, foot);
        }

        public void TriggerGodHand(float totalDuration = 2.25f)
        {
            _currentAction = AnimAction.GodHand;
            _actionTimer = 0f;
            _actionDuration = totalDuration;
        }

        public void SetKeeperHoldingBall(bool holding)
        {
            _isHoldingBall = holding;
        }

        public void TriggerKeeperThrow(float duration = 0.48f)
        {
            _isHoldingBall = false;
            _currentAction = AnimAction.KeeperThrow;
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public Vector3 GetKeeperBallHoldWorldPosition()
        {
            return transform.position
                 + transform.forward * (0.44f * _buildScale)
                 + Vector3.up * (1.16f * _heightScale);
        }

        public void TriggerTackle(bool isSlide = false)
        {
            _currentAction = AnimAction.Tackle;
            _isSlideTacklePose = isSlide;
            _actionTimer = 0f;
            _actionDuration = isSlide ? 0.74f : 0.34f;
        }

        public void TriggerFoulFall(float duration = 1.25f)
        {
            _currentAction = AnimAction.FoulFall;
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void TriggerWallJump(float duration = 0.60f)
        {
            _currentAction = AnimAction.WallJump;
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void TriggerKeeperDive(float dirSign, float duration = 0.62f)
        {
            _currentAction = AnimAction.KeeperDive;
            _diveDirSign = Mathf.Sign(dirSign == 0f ? 1f : dirSign);
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void TriggerCelebration(float duration = 3.0f, SignatureCelebration style = SignatureCelebration.BellinghamStand)
        {
            _currentAction = AnimAction.Celebrate;
            _currentCelebrationStyle = style;
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void TriggerGoalDisappointed(float duration = 3.8f)
        {
            _currentAction = AnimAction.GoalDisappointed;
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void TriggerStumble(float duration = 0.42f, float severity01 = 0.55f)
        {
            if (_currentAction == AnimAction.FoulFall || _currentAction == AnimAction.Celebrate) return;
            _currentAction = AnimAction.Stumble;
            _stumbleSeverity01 = Mathf.Clamp01(severity01);
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void SetShieldingStance(bool active, float pressure01 = 0f)
        {
            _isShieldingStance = active;
            _shieldPressure01 = active ? Mathf.Clamp01(pressure01) : 0f;
        }

        public void TriggerShieldBraceImpact(float intensity01 = 0.7f)
        {
            _shieldBraceRecoilTimer = 0.26f;
            _shieldBraceIntensity = Mathf.Clamp(intensity01, 0.25f, 1.0f);
        }

        public void TriggerTrapping(PreferredFoot foot, float duration = 0.36f, float ballHeight = 0.25f)
        {
            _currentAction = AnimAction.TrapBall;
            _animKickFoot = foot;
            _trapBallHeight = ballHeight;
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void TriggerHeader(float duration = 0.58f)
        {
            _currentAction = AnimAction.Header;
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void TriggerBlitzDash(float duration = 0.28f)
        {
            _currentAction = AnimAction.BlitzDash;
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void TriggerShoulderBarge(float sideSign = 1f, float duration = 0.40f)
        {
            _currentAction = AnimAction.ShoulderBarge;
            _diveDirSign = Mathf.Sign(sideSign == 0f ? 1f : sideSign);
            _actionTimer = 0f;
            _actionDuration = duration;
        }

        public void SetPhysicalDuelContact(bool active, float sideSign, float frontBack, float intensity01, bool isCarrier)
        {
            _duelContactActive = active && intensity01 > 0.02f;
            if (_duelContactActive)
            {
                _duelContactSideSign = Mathf.Clamp(sideSign, -1f, 1f);
                _duelContactFrontBack = Mathf.Clamp(frontBack, -1f, 1f);
                _duelTargetIntensity01 = Mathf.Clamp01(intensity01);
                _duelIsCarrier = isCarrier;
            }
            else
            {
                _duelTargetIntensity01 = 0f;
            }
        }

        public void TriggerPhysicalDuelPulse(float intensity01 = 0.78f)
        {
            _duelPulseTimer = 0.24f;
            _duelPulseIntensity = Mathf.Clamp(intensity01, 0.25f, 1.0f);
        }

        public void TriggerSharpTurnLean(float turnDirSign, float intensity01 = 1.0f)
        {
            _sharpTurnLeanTimer = 0.28f;
            _sharpTurnLeanSign = turnDirSign >= 0f ? 1f : -1f;
            _sharpTurnLeanIntensity = Mathf.Clamp01(intensity01);
        }

        private bool _isThrowInHolding;
        private bool _isFreeKickStance;
        private bool _fkStanceIsRonaldoPower;
        private PreferredFoot _fkStanceFoot = PreferredFoot.Right;
        private Vector2 _fkStrikeSpinPoint;
        private float _wallShuffleCycle;
        private float _stumbleSeverity01 = 0.55f;
        private bool _isShieldingStance;
        private float _shieldPressure01;
        private float _shieldBraceRecoilTimer;
        private float _shieldBraceIntensity;
        private float _shieldShuffleCycle;
        private bool _duelContactActive;
        private float _duelContactSideSign;
        private float _duelContactFrontBack;
        private float _duelTargetIntensity01;
        private float _duelSmoothedIntensity01;
        private bool _duelIsCarrier;
        private float _duelPulseTimer;
        private float _duelPulseIntensity;
        private float _duelStruggleCycle;
        private float _sharpTurnLeanTimer;
        private float _sharpTurnLeanSign = 1f;
        private float _sharpTurnLeanIntensity;
        private float _prevForwardSpeed;
        private float _smoothedForwardAccelNorm;
        private Quaternion _smoothedBodyLeanRot = Quaternion.identity;

        /// <summary>
        /// FIFA / EA FC 스타일 프리킥 수비벽 자세 및 천천히 발을 내디디며 좌우/전진 이동하는 셔플 스텝 애니메이션!
        /// </summary>
        public void UpdateFreeKickWallShuffle(Vector3 planarVelocity, float dt, float phaseOffset = 0f)
        {
            if (_bodyRoot == null || IsReplayPoseOverride) return;
            if (_currentAction != AnimAction.None || _jumpHeightOffset > 0.05f) return;

            _lastRigAnimFrame = Time.frameCount;

            float baseRootY = 0.92f * _heightScale + _jumpHeightOffset;
            float speed = new Vector2(planarVelocity.x, planarVelocity.z).magnitude;
            float localRight = Vector3.Dot(planarVelocity, transform.right);
            float localFwd = Vector3.Dot(planarVelocity, transform.forward);

            float moveWeight = Mathf.Clamp01(speed / 0.45f);
            if (speed > 0.05f)
            {
                float cadence = Mathf.Lerp(5.8f, 8.8f, Mathf.Clamp01(speed / 1.65f)) / Mathf.Sqrt(_heightScale);
                _wallShuffleCycle += dt * cadence;
            }

            float phase = _wallShuffleCycle + phaseOffset;
            float stepSin = Mathf.Sin(phase);
            float leftLift = Mathf.Max(0f, stepSin) * moveWeight;
            float rightLift = Mathf.Max(0f, -stepSin) * moveWeight;
            float breath = Mathf.Sin(Time.time * 2.5f + phaseOffset) * 0.008f * _heightScale;
            float stepBob = Mathf.Abs(Mathf.Cos(phase)) * 0.032f * moveWeight * _heightScale;
            float blend = 1f - Mathf.Exp(-14f * dt);

            // 수비벽 대기 + 느린 셔플 시 살짝 낮춘 긴장 자세와 리드미컬한 상체/골반 반동
            float latSign = localRight >= 0f ? 1f : -1f;
            float latFactor = Mathf.Clamp01(Mathf.Abs(localRight) / 0.55f);
            float fwdFactor = Mathf.Clamp01(Mathf.Abs(localFwd) / 0.45f);
            float fwdSign = localFwd >= 0f ? 1f : -1f;

            Vector3 targetRootPos = new Vector3(0f, baseRootY - 0.034f * _heightScale + breath + stepBob, 0f);
            _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, targetRootPos, blend);

            Quaternion targetRootRot = Quaternion.Euler(
                4.5f + moveWeight * 3.0f,
                stepSin * 4.5f * moveWeight,
                -Mathf.Clamp(localRight, -1.6f, 1.6f) * 3.2f);
            _bodyRoot.localRotation = Quaternion.Slerp(_bodyRoot.localRotation, targetRootRot, blend);

            _spine.localRotation = Quaternion.Slerp(
                _spine.localRotation,
                Quaternion.Euler(6.5f + moveWeight * 2.5f, -stepSin * 3.5f * moveWeight, Mathf.Clamp(localRight, -1.6f, 1.6f) * 2.2f),
                blend);

            if (_head != null)
            {
                _head.localRotation = Quaternion.Slerp(
                    _head.localRotation,
                    Quaternion.Euler(-4.0f, 0f, 0f),
                    blend);
            }

            // 발을 번갈아 들며 옆으로(게걸음 셔플) / 앞으로(종종걸음 전진) 디디는 자연스러운 하체 모션!
            float leftHipZ = -3.8f + (stepSin * 13.5f * latSign) * latFactor * moveWeight;
            float rightHipZ = 3.8f + (stepSin * 13.5f * latSign) * latFactor * moveWeight;
            float leftHipX = -leftLift * (18.0f * latFactor + 20.0f * fwdFactor) + stepSin * 11.0f * fwdSign * fwdFactor * moveWeight;
            float rightHipX = -rightLift * (18.0f * latFactor + 20.0f * fwdFactor) - stepSin * 11.0f * fwdSign * fwdFactor * moveWeight;

            _leftHip.localRotation = Quaternion.Slerp(_leftHip.localRotation, Quaternion.Euler(leftHipX, 0f, leftHipZ), blend);
            _rightHip.localRotation = Quaternion.Slerp(_rightHip.localRotation, Quaternion.Euler(rightHipX, 0f, rightHipZ), blend);

            float leftKneeX = 11.0f + leftLift * 36.0f + moveWeight * 5.0f;
            float rightKneeX = 11.0f + rightLift * 36.0f + moveWeight * 5.0f;
            _leftKnee.localRotation = Quaternion.Slerp(_leftKnee.localRotation, Quaternion.Euler(leftKneeX, 0f, 0f), blend);
            _rightKnee.localRotation = Quaternion.Slerp(_rightKnee.localRotation, Quaternion.Euler(rightKneeX, 0f, 0f), blend);

            // FIFA 수비벽 정석 팔 가드 포즈 (양손을 앞쪽으로 모아 급소/복부 보호, 정식 Unity LH 외전 준수!)
            _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(-24f, 18f, -12f), blend);
            _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(-24f, -18f, 12f), blend);
            if (_leftElbow != null)
                _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(-68f, 0f, 0f), blend);
            if (_rightElbow != null)
                _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(-68f, 0f, 0f), blend);

            ApplyProceduralHandGesture(HandGesture.RelaxedFlat, dt);
            UpdateSecondaryHairAndClothPhysics(planarVelocity, false, dt);

            if (_skinnedMixamoRig != null)
            {
                _skinnedMixamoRig.ApplyFromProceduralPose(
                    _spine, _head,
                    _leftHip, _leftKnee,
                    _rightHip, _rightKnee,
                    _leftShoulder, _leftElbow,
                    _rightShoulder, _rightElbow,
                    Mathf.Clamp01(dt * 16f),
                    HandGesture.RelaxedFlat,
                    _hairSwayPitch * 0.08f,
                    _hairSwayRoll * 0.08f);
            }
        }

        public void SetFreeKickStance(bool active, PreferredFoot foot = PreferredFoot.Right, bool isRonaldoPowerStance = false)
        {
            _isFreeKickStance = active;
            _fkStanceFoot = foot;
            _fkStanceIsRonaldoPower = isRonaldoPowerStance;
            if (active)
            {
                _isThrowInHolding = false;
                _currentAction = AnimAction.None;
                _actionTimer = 0f;
            }
        }

        public void TriggerFreeKickStrike(PreferredFoot foot, Vector2 spinPoint, float duration = 0.56f)
        {
            _isFreeKickStance = false;
            _isThrowInHolding = false;
            _currentAction = AnimAction.FreeKickStrike;
            _animKickFoot = foot;
            _fkStrikeSpinPoint = spinPoint;
            _actionTimer = 0f;
            _actionDuration = Mathf.Max(0.42f, duration);
            SetChargingFootAura(false, _animKickFoot);
        }

        public void SetThrowInHolding(bool holding)
        {
            _isThrowInHolding = holding;
            if (holding)
            {
                _isFreeKickStance = false;
                _currentAction = AnimAction.None;
                _actionTimer = 0f;
                SetChargingFootAura(false, _animKickFoot);
            }
        }

        public void TriggerThrowInThrow(float duration = 0.48f)
        {
            _isThrowInHolding = false;
            _isFreeKickStance = false;
            _currentAction = AnimAction.ThrowInThrow;
            _actionTimer = 0f;
            _actionDuration = Mathf.Max(0.32f, duration);
            SetChargingFootAura(false, _animKickFoot);
        }

        public Vector3 GetThrowInHandsWorldPosition()
        {
            if (_leftElbow != null && _rightElbow != null)
            {
                Vector3 leftHand = _leftElbow.TransformPoint(new Vector3(0.02f, -0.255f * _heightScale, 0.03f));
                Vector3 rightHand = _rightElbow.TransformPoint(new Vector3(-0.02f, -0.255f * _heightScale, 0.03f));
                Vector3 mid = (leftHand + rightHand) * 0.5f;
                // 머리와 겹치지 않도록 양손 중앙에서 공 반지름만큼 자연스럽게 위/앞 여유 확보
                return mid + Vector3.up * 0.08f + transform.forward * 0.06f;
            }
            return transform.position + Vector3.up * (1.88f * _heightScale) + transform.forward * 0.08f;
        }

        public void ResetToIdle()
        {
            _isThrowInHolding = false;
            _isFreeKickStance = false;
            _isShieldingStance = false;
            _shieldPressure01 = 0f;
            _shieldBraceRecoilTimer = 0f;
            _duelContactActive = false;
            _duelTargetIntensity01 = 0f;
            _duelSmoothedIntensity01 = 0f;
            _duelPulseTimer = 0f;
            _currentAction = AnimAction.None;
            _actionTimer = 0f;
            _jumpHeightOffset = 0f;
            _hasPrevTurnYaw = false;
            _smoothedTurnNorm = 0f;
            _smoothedTurnIntensity = 0f;
            _turnPivotStepPhase = 0f;
            _dribbleTouchTimer = 0f;
            _sharpTurnLeanTimer = 0f;
            _sharpTurnLeanIntensity = 0f;
            _prevForwardSpeed = 0f;
            _smoothedForwardAccelNorm = 0f;
            _smoothedBodyLeanRot = Quaternion.identity;
            _isDribblingAnimState = false;
            _inputSignedTurnAngleDeg = 0f;
            _dampedBlendSpeed01 = 0f;
            _dampedBlendSpeedVel = 0f;
            _dampedBlendTurnAngleDeg = 0f;
            _dampedBlendTurnAngleVel = 0f;
            SetChargingFootAura(false, _animKickFoot);
            if (_bodyRoot != null)
            {
                _bodyRoot.localPosition = new Vector3(0f, 0.92f * _heightScale, 0f);
                _bodyRoot.localRotation = Quaternion.identity;
            }
            if (_head != null)
                _head.localRotation = Quaternion.identity;
            if (_skinnedMixamoRig != null)
                _skinnedMixamoRig.ApplyIdlePose(Time.time, 1f);
        }

        public struct RigPoseSnapshot
        {
            public bool valid;
            public Vector3 bodyRootPos;
            public Quaternion bodyRootRot;
            public Quaternion spineRot;
            public Quaternion headRot;
            public Quaternion leftHipRot;
            public Quaternion leftKneeRot;
            public Quaternion rightHipRot;
            public Quaternion rightKneeRot;
            public Quaternion leftShoulderRot;
            public Quaternion leftElbowRot;
            public Quaternion rightShoulderRot;
            public Quaternion rightElbowRot;
            public HandGesture gesture;
        }

        public bool IsReplayPoseOverride { get; set; }

        public RigPoseSnapshot CaptureRigPose()
        {
            if (_bodyRoot == null) return default;
            return new RigPoseSnapshot
            {
                valid = true,
                bodyRootPos = _bodyRoot.localPosition,
                bodyRootRot = _bodyRoot.localRotation,
                spineRot = _spine != null ? _spine.localRotation : Quaternion.identity,
                headRot = _head != null ? _head.localRotation : Quaternion.identity,
                leftHipRot = _leftHip != null ? _leftHip.localRotation : Quaternion.identity,
                leftKneeRot = _leftKnee != null ? _leftKnee.localRotation : Quaternion.identity,
                rightHipRot = _rightHip != null ? _rightHip.localRotation : Quaternion.identity,
                rightKneeRot = _rightKnee != null ? _rightKnee.localRotation : Quaternion.identity,
                leftShoulderRot = _leftShoulder != null ? _leftShoulder.localRotation : Quaternion.identity,
                leftElbowRot = _leftElbow != null ? _leftElbow.localRotation : Quaternion.identity,
                rightShoulderRot = _rightShoulder != null ? _rightShoulder.localRotation : Quaternion.identity,
                rightElbowRot = _rightElbow != null ? _rightElbow.localRotation : Quaternion.identity,
                gesture = ResolveCurrentHandGesture()
            };
        }

        public void ApplyRigPoseInterpolated(RigPoseSnapshot a, RigPoseSnapshot b, float t)
        {
            if (_bodyRoot == null || !a.valid) return;
            if (!b.valid) b = a;
            _lastRigAnimFrame = Time.frameCount;

            _bodyRoot.localPosition = Vector3.Lerp(a.bodyRootPos, b.bodyRootPos, t);
            _bodyRoot.localRotation = Quaternion.Slerp(a.bodyRootRot, b.bodyRootRot, t);
            if (_spine != null) _spine.localRotation = Quaternion.Slerp(a.spineRot, b.spineRot, t);
            if (_head != null) _head.localRotation = Quaternion.Slerp(a.headRot, b.headRot, t);
            if (_leftHip != null) _leftHip.localRotation = Quaternion.Slerp(a.leftHipRot, b.leftHipRot, t);
            if (_leftKnee != null) _leftKnee.localRotation = Quaternion.Slerp(a.leftKneeRot, b.leftKneeRot, t);
            if (_rightHip != null) _rightHip.localRotation = Quaternion.Slerp(a.rightHipRot, b.rightHipRot, t);
            if (_rightKnee != null) _rightKnee.localRotation = Quaternion.Slerp(a.rightKneeRot, b.rightKneeRot, t);
            if (_leftShoulder != null) _leftShoulder.localRotation = Quaternion.Slerp(a.leftShoulderRot, b.leftShoulderRot, t);
            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Slerp(a.leftElbowRot, b.leftElbowRot, t);
            if (_rightShoulder != null) _rightShoulder.localRotation = Quaternion.Slerp(a.rightShoulderRot, b.rightShoulderRot, t);
            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Slerp(a.rightElbowRot, b.rightElbowRot, t);

            ApplyProceduralHandGesture(a.gesture, 0.1f);
            if (_skinnedMixamoRig != null)
            {
                _skinnedMixamoRig.ApplyFromProceduralPose(
                    _spine, _head,
                    _leftHip, _leftKnee,
                    _rightHip, _rightKnee,
                    _leftShoulder, _leftElbow,
                    _rightShoulder, _rightElbow,
                    1f,
                    a.gesture,
                    0f, 0f);
            }
        }

        private void LateUpdate()
        {
            if (IsReplayPoseOverride) return;
            // 경기 전 라인업 소개 등 UpdateProceduralAnimation이 호출되지 않는 상태에서도
            // 리깅된 호날두가 T-포즈로 굳지 않고 자연스러운 대기·호흡 자세를 유지하도록 보장!
            // (단, 필살기·히트스톱 등 액션 재생 중에는 현재 타격 포즈를 그대로 유지)
            if (_skinnedMixamoRig != null && _currentAction == AnimAction.None && !_isThrowInHolding && !_isFreeKickStance && !_isShieldingStance && _lastRigAnimFrame != Time.frameCount)
            {
                _skinnedMixamoRig.ApplyIdlePose(Time.time, Mathf.Clamp01(Time.unscaledDeltaTime * 10f));
            }
        }

        public void UpdateProceduralAnimation(Vector3 planarVelocity, bool isSprinting, float dt)
        {
            if (_bodyRoot == null || IsReplayPoseOverride) return;
            _lastRigAnimFrame = Time.frameCount;

            float baseRootY = 0.92f * _heightScale + _jumpHeightOffset;
            float speed = planarVelocity.magnitude;
            HandGesture activeGesture = ResolveCurrentHandGesture();

            // 실시간 몸싸움(어깨 경합·등 뒤 밀치기·팔 막기) 접촉 강도 부드럽게 보간
            float duelRate = _duelTargetIntensity01 > _duelSmoothedIntensity01 ? 16.0f : 9.5f;
            _duelSmoothedIntensity01 = Mathf.Lerp(_duelSmoothedIntensity01, _duelTargetIntensity01, 1f - Mathf.Exp(-duelRate * dt));
            if (_duelPulseTimer > 0f)
                _duelPulseTimer = Mathf.Max(0f, _duelPulseTimer - dt);
            if (_duelSmoothedIntensity01 > 0.04f)
                _duelStruggleCycle += dt * Mathf.Lerp(8.5f, 13.5f, _duelSmoothedIntensity01);

            if (_currentAction != AnimAction.None)
            {
                float actionDt = (_currentAction == AnimAction.HissatsuSignature)
                    ? Mathf.Max(dt, Time.unscaledDeltaTime * 0.78f)
                    : dt;
                _actionTimer += actionDt;
                float t = Mathf.Clamp01(_actionTimer / Mathf.Max(0.01f, _actionDuration));
                ApplyActionPose(_currentAction, t, baseRootY);
                if (_currentAction != AnimAction.ThrowInThrow)
                    FinalizeActionArmAntiClipAndLH();
                ApplyProceduralHandGesture(activeGesture, actionDt);
                UpdateSecondaryHairAndClothPhysics(planarVelocity, isSprinting, actionDt);

                if (_skinnedMixamoRig != null)
                {
                    if (_currentAction == AnimAction.Celebrate && _currentCelebrationStyle == SignatureCelebration.RonaldoSiu)
                    {
                        _skinnedMixamoRig.ApplyRonaldoSiuCelebrationPose(t, actionDt);
                    }
                    else
                    {
                        _skinnedMixamoRig.ApplyFromProceduralPose(
                            _spine, _head,
                            _leftHip, _leftKnee,
                            _rightHip, _rightKnee,
                            _leftShoulder, _leftElbow,
                            _rightShoulder, _rightElbow,
                            Mathf.Clamp01(actionDt * 24f),
                            activeGesture,
                            _hairSwayPitch * 0.14f,
                            _hairSwayRoll * 0.14f);
                    }
                }

                if (_actionTimer >= _actionDuration)
                {
                    _currentAction = AnimAction.None;
                    SetChargingFootAura(false, _animKickFoot);
                }
                return;
            }

            if (_isThrowInHolding)
            {
                // FIFA Law 15 자연스러운 양손 오버헤드 스로인 대기 자세:
                // 짐벌 플립이 없는 AngleAxis 회전으로 양팔을 이마·머리 위로 자연스럽게 올리고 팔꿈치를 살짝 벌려 공을 감싸쥠!
                float aimBob = Mathf.Sin(Time.time * 2.8f) * 0.010f * _heightScale;
                float blend = Mathf.Clamp01(dt * 18f);
                _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, new Vector3(0f, baseRootY - 0.02f + aimBob, 0f), blend);
                _bodyRoot.localRotation = Quaternion.Lerp(_bodyRoot.localRotation, Quaternion.Euler(-3f, 0f, 0f), blend);
                _spine.localRotation = Quaternion.Lerp(_spine.localRotation, Quaternion.Euler(-10f, 0f, 0f), blend);
                if (_head != null)
                    _head.localRotation = Quaternion.Lerp(_head.localRotation, Quaternion.Euler(8f, 0f, 0f), blend);
                _leftHip.localRotation = Quaternion.Lerp(_leftHip.localRotation, Quaternion.Euler(-10f, 0f, -4f), blend);
                _rightHip.localRotation = Quaternion.Lerp(_rightHip.localRotation, Quaternion.Euler(12f, 0f, 4f), blend);
                _leftKnee.localRotation = Quaternion.Lerp(_leftKnee.localRotation, Quaternion.Euler(16f, 0f, 0f), blend);
                _rightKnee.localRotation = Quaternion.Lerp(_rightKnee.localRotation, Quaternion.Euler(14f, 0f, 0f), blend);

                Quaternion leftUp = Quaternion.AngleAxis(-152f, Vector3.right) * Quaternion.AngleAxis(-18f, Vector3.forward);
                Quaternion rightUp = Quaternion.AngleAxis(-152f, Vector3.right) * Quaternion.AngleAxis(18f, Vector3.forward);
                _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, leftUp, blend);
                _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, rightUp, blend);
                Quaternion elbowHold = Quaternion.AngleAxis(-64f, Vector3.right);
                if (_leftElbow != null)
                    _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, elbowHold, blend);
                if (_rightElbow != null)
                    _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, elbowHold, blend);
                ApplyProceduralHandGesture(HandGesture.OpenSpread, dt);
                UpdateSecondaryHairAndClothPhysics(Vector3.zero, false, dt);

                if (_skinnedMixamoRig != null)
                {
                    _skinnedMixamoRig.ApplyFromProceduralPose(
                        _spine, _head,
                        _leftHip, _leftKnee,
                        _rightHip, _rightKnee,
                        _leftShoulder, _leftElbow,
                        _rightShoulder, _rightElbow,
                        Mathf.Clamp01(dt * 20f),
                        HandGesture.OpenSpread,
                        _hairSwayPitch * 0.10f,
                        _hairSwayRoll * 0.10f);
                }
                return;
            }

            if (_isFreeKickStance)
            {
                // FIFA / EA FC 프리킥 집중 준비 스탠스:
                // - 호날두/강슈터: 다리를 넓게 벌리고 가슴을 편 파워 스탠스 + 심호흡
                // - 테크니션/감아차기: 주발 반대쪽으로 살짝 몸을 열고 무릎을 낮춘 집중 스탠스
                float breath = Mathf.Sin(Time.time * 2.2f);
                float blend = Mathf.Clamp01(dt * 14f);
                float sideSign = _fkStanceFoot == PreferredFoot.Right ? 1f : -1f;

                if (_fkStanceIsRonaldoPower)
                {
                    _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, new Vector3(0f, baseRootY - 0.04f * _heightScale + breath * 0.008f, 0f), blend);
                    _bodyRoot.localRotation = Quaternion.Slerp(_bodyRoot.localRotation, Quaternion.Euler(-3f + breath * 1.6f, 0f, 0f), blend);
                    _spine.localRotation = Quaternion.Slerp(_spine.localRotation, Quaternion.Euler(-5f + breath * 2.0f, 0f, 0f), blend);
                    if (_head != null)
                        _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(4f, 0f, 0f), blend);
                    _leftHip.localRotation = Quaternion.Slerp(_leftHip.localRotation, Quaternion.Euler(-6f, -10f, -15f), blend);
                    _rightHip.localRotation = Quaternion.Slerp(_rightHip.localRotation, Quaternion.Euler(-6f, 10f, 15f), blend);
                    _leftKnee.localRotation = Quaternion.Slerp(_leftKnee.localRotation, Quaternion.Euler(14f, 0f, 0f), blend);
                    _rightKnee.localRotation = Quaternion.Slerp(_rightKnee.localRotation, Quaternion.Euler(14f, 0f, 0f), blend);
                    // 정식 Unity LH 외전(왼팔 -Z, 오른팔 +Z): 양팔을 허리 옆에 묵직하게 걸친 호날두 프리킥 스탠스!
                    _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(6f, 0f, -24f), blend);
                    _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(6f, 0f, 24f), blend);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(-46f, 0f, 0f), blend);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(-46f, 0f, 0f), blend);
                }
                else
                {
                    _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, new Vector3(0f, baseRootY - 0.06f * _heightScale + breath * 0.007f, 0f), blend);
                    _bodyRoot.localRotation = Quaternion.Slerp(_bodyRoot.localRotation, Quaternion.Euler(7f + breath * 1.2f, -sideSign * 14f, 0f), blend);
                    _spine.localRotation = Quaternion.Slerp(_spine.localRotation, Quaternion.Euler(6f, sideSign * 10f, 0f), blend);
                    if (_head != null)
                        _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(-4f, sideSign * 6f, 0f), blend);
                    _leftHip.localRotation = Quaternion.Slerp(_leftHip.localRotation, Quaternion.Euler(-12f, -6f, -8f), blend);
                    _rightHip.localRotation = Quaternion.Slerp(_rightHip.localRotation, Quaternion.Euler(8f, 6f, 8f), blend);
                    _leftKnee.localRotation = Quaternion.Slerp(_leftKnee.localRotation, Quaternion.Euler(20f, 0f, 0f), blend);
                    _rightKnee.localRotation = Quaternion.Slerp(_rightKnee.localRotation, Quaternion.Euler(18f, 0f, 0f), blend);
                    _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(-10f, 0f, -14f), blend);
                    _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(-10f, 0f, 14f), blend);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(-24f, 0f, 0f), blend);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(-24f, 0f, 0f), blend);
                }

                ApplyProceduralHandGesture(HandGesture.RelaxedFlat, dt);
                UpdateSecondaryHairAndClothPhysics(Vector3.zero, false, dt);

                if (_skinnedMixamoRig != null)
                {
                    _skinnedMixamoRig.ApplyFromProceduralPose(
                        _spine, _head,
                        _leftHip, _leftKnee,
                        _rightHip, _rightKnee,
                        _leftShoulder, _leftElbow,
                        _rightShoulder, _rightElbow,
                        Mathf.Clamp01(dt * 16f),
                        HandGesture.RelaxedFlat,
                        _hairSwayPitch * 0.08f,
                        _hairSwayRoll * 0.08f);
                }
                return;
            }

            if (_isShieldingStance)
            {
                // FIFA / EA FC 정석 등지기(Shielding) 포즈:
                // 무게중심을 낮추고 양팔을 뒤·옆으로 넓게 벌려 상대를 막아내며, 상대가 돌아나갈 때 발을 빠르게 셔플해 차단!
                if (_shieldBraceRecoilTimer > 0f)
                    _shieldBraceRecoilTimer = Mathf.Max(0f, _shieldBraceRecoilTimer - dt);

                float bracePhase = _shieldBraceRecoilTimer > 0f ? (_shieldBraceRecoilTimer / 0.26f) : 0f;
                float braceKick = Mathf.Sin(bracePhase * Mathf.PI) * _shieldBraceIntensity;

                float localRight = Vector3.Dot(planarVelocity, transform.right);
                float localFwd = Vector3.Dot(planarVelocity, transform.forward);
                float moveW = Mathf.Clamp01(speed / 0.55f);
                if (speed > 0.06f)
                    _shieldShuffleCycle += dt * Mathf.Lerp(7.2f, 11.2f, Mathf.Clamp01(speed / 2.2f));

                float shufSin = Mathf.Sin(_shieldShuffleCycle);
                float leftLift = Mathf.Max(0f, shufSin) * moveW;
                float rightLift = Mathf.Max(0f, -shufSin) * moveW;
                float pressure = Mathf.Clamp01(_shieldPressure01 + braceKick * 0.55f);
                float blend = 1f - Mathf.Exp(-18f * dt);

                float crouchDrop = (0.11f + pressure * 0.055f + braceKick * 0.03f) * _heightScale;
                float stepBob = Mathf.Abs(Mathf.Cos(_shieldShuffleCycle)) * 0.022f * moveW * _heightScale;
                float recoilZ = braceKick * 0.09f * _heightScale;

                _bodyRoot.localPosition = Vector3.Lerp(
                    _bodyRoot.localPosition,
                    new Vector3(0f, baseRootY - crouchDrop + stepBob, recoilZ),
                    blend);

                float rootPitch = 15f + pressure * 10f + braceKick * 12f;
                float contactBias = _duelContactActive ? _duelContactSideSign * _duelSmoothedIntensity01 : 0f;
                float rootYaw = Mathf.Clamp(localRight * 7f, -14f, 14f) + Mathf.Sin(_shieldShuffleCycle) * 4f * moveW - contactBias * 14f;
                float rootRoll = -Mathf.Clamp(localRight * 4.5f, -10f, 10f) - contactBias * 10f + braceKick * 6f * Mathf.Sin(Time.time * 38f);
                _bodyRoot.localRotation = Quaternion.Slerp(_bodyRoot.localRotation, Quaternion.Euler(rootPitch, rootYaw, rootRoll), blend);

                _spine.localRotation = Quaternion.Slerp(
                    _spine.localRotation,
                    Quaternion.Euler(12f + pressure * 11f + braceKick * 9f, -rootYaw * 0.45f - contactBias * 10f, -contactBias * 6f),
                    blend);

                if (_head != null)
                {
                    _head.localRotation = Quaternion.Slerp(
                        _head.localRotation,
                        Quaternion.Euler(-16f - pressure * 6f, Mathf.Clamp(localRight * 12f + contactBias * 18f, -28f, 28f), 0f),
                        blend);
                }

                // 넓고 묵직하게 버티는 하체 + 상대 움직임에 맞춰 발을 빠르게 셔플링
                float strideX = Mathf.Clamp(localFwd * 10f, -16f, 16f);
                float leftHipX = -18f - pressure * 8f - leftLift * 18f + shufSin * strideX * moveW;
                float rightHipX = -14f - pressure * 8f - rightLift * 18f - shufSin * strideX * moveW;
                float leftHipZ = -13f - pressure * 4f + shufSin * 8f * moveW;
                float rightHipZ = 13f + pressure * 4f + shufSin * 8f * moveW;

                _leftHip.localRotation = Quaternion.Slerp(_leftHip.localRotation, Quaternion.Euler(leftHipX, -8f, leftHipZ), blend);
                _rightHip.localRotation = Quaternion.Slerp(_rightHip.localRotation, Quaternion.Euler(rightHipX, 8f, rightHipZ), blend);
                _leftKnee.localRotation = Quaternion.Slerp(_leftKnee.localRotation, Quaternion.Euler(30f + pressure * 14f + leftLift * 26f, 0f, 0f), blend);
                _rightKnee.localRotation = Quaternion.Slerp(_rightKnee.localRotation, Quaternion.Euler(30f + pressure * 14f + rightLift * 26f, 0f, 0f), blend);

                // 정식 Unity LH 외전(왼팔 -Z, 오른팔 +Z): 양팔을 넓게 뒤·옆으로 벌려 등 뒤 수비수를 팔로 밀어내며, 상대가 붙은 쪽 팔로 더 강하게 견제!
                float armSpread = 48f + pressure * 14f + braceKick * 12f;
                float leftFendBoost = Mathf.Max(0f, -contactBias) * 18f;
                float rightFendBoost = Mathf.Max(0f, contactBias) * 18f;
                float armBackPitch = 16f + pressure * 14f - braceKick * 8f;
                _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(armBackPitch + leftFendBoost * 0.65f, 0f, -(armSpread + leftFendBoost)), blend);
                _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(armBackPitch + rightFendBoost * 0.65f, 0f, armSpread + rightFendBoost), blend);
                if (_leftElbow != null)
                    _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(-44f - pressure * 16f + leftFendBoost * 0.8f, 0f, 0f), blend);
                if (_rightElbow != null)
                    _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(-44f - pressure * 16f + rightFendBoost * 0.8f, 0f, 0f), blend);

                ApplyProceduralHandGesture(HandGesture.OpenSpread, dt);
                UpdateSecondaryHairAndClothPhysics(planarVelocity, false, dt);

                if (_skinnedMixamoRig != null)
                {
                    _skinnedMixamoRig.ApplyFromProceduralPose(
                        _spine, _head,
                        _leftHip, _leftKnee,
                        _rightHip, _rightKnee,
                        _leftShoulder, _leftElbow,
                        _rightShoulder, _rightElbow,
                        Mathf.Clamp01(dt * 18f),
                        HandGesture.OpenSpread,
                        _hairSwayPitch * 0.12f,
                        _hairSwayRoll * 0.12f);
                }
                return;
            }

            if (_jumpHeightOffset > 0.05f)
            {
                float jumpBlend = Mathf.Clamp01(_jumpHeightOffset / 0.65f);
                _bodyRoot.localPosition = new Vector3(0f, baseRootY, 0f);
                _bodyRoot.localRotation = Quaternion.Lerp(_bodyRoot.localRotation, Quaternion.Euler(-6f * jumpBlend, 0f, 0f), dt * 14f);
                _spine.localRotation = Quaternion.Lerp(_spine.localRotation, Quaternion.Euler(-8f * jumpBlend, 0f, 0f), dt * 14f);
                _leftHip.localRotation = Quaternion.Lerp(_leftHip.localRotation, Quaternion.Euler(26f * jumpBlend, 0f, -5f), dt * 14f);
                _rightHip.localRotation = Quaternion.Lerp(_rightHip.localRotation, Quaternion.Euler(-16f * jumpBlend, 0f, 5f), dt * 14f);
                _leftKnee.localRotation = Quaternion.Lerp(_leftKnee.localRotation, Quaternion.Euler(52f * jumpBlend + 8f, 0f, 0f), dt * 14f);
                _rightKnee.localRotation = Quaternion.Lerp(_rightKnee.localRotation, Quaternion.Euler(36f * jumpBlend + 8f, 0f, 0f), dt * 14f);
                // 정식 Unity LH 외전(왼팔 -Z, 오른팔 +Z)
                _leftShoulder.localRotation = Quaternion.Lerp(_leftShoulder.localRotation, Quaternion.Euler(-48f * jumpBlend, 0f, -32f * jumpBlend), dt * 14f);
                _rightShoulder.localRotation = Quaternion.Lerp(_rightShoulder.localRotation, Quaternion.Euler(-48f * jumpBlend, 0f, 32f * jumpBlend), dt * 14f);
                ApplyProceduralHandGesture(HandGesture.OpenSpread, dt);
                UpdateSecondaryHairAndClothPhysics(planarVelocity, true, dt);

                if (_skinnedMixamoRig != null)
                {
                    _skinnedMixamoRig.ApplyFromProceduralPose(
                        _spine, _head,
                        _leftHip, _leftKnee,
                        _rightHip, _rightKnee,
                        _leftShoulder, _leftElbow,
                        _rightShoulder, _rightElbow,
                        Mathf.Clamp01(dt * 18f),
                        HandGesture.OpenSpread,
                        _hairSwayPitch * 0.16f,
                        _hairSwayRoll * 0.16f);
                }
                return;
            }

            // 실시간 회전 각속도 + 측면 드리프트 + 급턴 관성 감속/재가속을 결합해
            // Visual Mesh(_bodyRoot)의 Z축(좌우) & X축(앞뒤) 상체 기울기(최대 15~20도)를 Quaternion.Slerp로 부드럽게 제어!
            float currentWorldYaw = transform.eulerAngles.y;
            float rawTurnNorm = 0f;
            float liveYawRateDeg = 0f;
            float curFwdSpeed = Vector3.Dot(planarVelocity, transform.forward);
            float rawAccelNorm = 0f;

            if (_hasPrevTurnYaw && dt > 0.0005f)
            {
                float yawDelta = Mathf.DeltaAngle(_prevTurnWorldYaw, currentWorldYaw);
                float yawRateDeg = yawDelta / dt;
                // 급격한 텔레포트(프레임당 85도 이상 점프)는 뱅킹 노이즈 방지
                if (Mathf.Abs(yawDelta) < 85f)
                {
                    liveYawRateDeg = yawRateDeg;
                    float lateralSpeed = Vector3.Dot(planarVelocity, transform.right);
                    float maxYawRef = Mathf.Max(60f, yawRateForMaxLean);
                    rawTurnNorm = Mathf.Clamp((yawRateDeg / maxYawRef) + (lateralSpeed / 6.8f) * 0.42f, -1.0f, 1.0f);
                }

                float fwdAccel = (curFwdSpeed - _prevForwardSpeed) / dt;
                rawAccelNorm = Mathf.Clamp(fwdAccel / 16.0f, -1.0f, 1.0f);
            }
            _prevTurnWorldYaw = currentWorldYaw;
            _prevForwardSpeed = curFwdSpeed;
            _hasPrevTurnYaw = true;

            // Animator Blend Tree (Speed & TurnAngle with DampTime) 실시간 동기화 및 내부 3단계 풋워크 가중치 산출!
            UpdateAnimatorBlendTreeParameters(speed, isSprinting, liveYawRateDeg, dt);

            // 90도 이상 급턴 순간의 안쪽 기울기/무게중심 침강 펄스
            float sharpTurnPulse = 0f;
            if (_sharpTurnLeanTimer > 0f)
            {
                _sharpTurnLeanTimer = Mathf.Max(0f, _sharpTurnLeanTimer - dt);
                float stPhase = _sharpTurnLeanTimer / 0.28f;
                sharpTurnPulse = Mathf.Sin(stPhase * Mathf.PI) * _sharpTurnLeanIntensity;
                // 회전 각속도가 잠깐 0에 가까워도 급턴 펄스 동안 안쪽 기울기를 선명하게 유지
                rawTurnNorm = Mathf.Clamp(rawTurnNorm + _sharpTurnLeanSign * sharpTurnPulse * 0.72f, -1.0f, 1.0f);
            }

            float turnFilterRate = Mathf.Abs(rawTurnNorm) > Mathf.Abs(_smoothedTurnNorm) ? bodyLeanInRate : bodyLeanReturnRate;
            _smoothedTurnNorm = Mathf.Lerp(_smoothedTurnNorm, rawTurnNorm, 1f - Mathf.Exp(-turnFilterRate * dt));
            float targetTurnIntensity = Mathf.Clamp01(Mathf.Abs(_smoothedTurnNorm));
            _smoothedTurnIntensity = Mathf.Lerp(_smoothedTurnIntensity, targetTurnIntensity, 1f - Mathf.Exp(-14f * dt));
            _smoothedForwardAccelNorm = Mathf.Lerp(_smoothedForwardAccelNorm, rawAccelNorm, 1f - Mathf.Exp(-11f * dt));

            float speedFactor = Mathf.InverseLerp(0.35f, 7.6f, speed);
            // Z축(좌우): 회전 안쪽 방향으로 각속도에 비례해 최대 15~20도(maxBodyLeanRollDeg) 기울임 -> 직진 시 0도로 복귀!
            float targetLeanRollZ = -_smoothedTurnNorm * Mathf.Lerp(maxBodyLeanRollDeg * 0.35f, maxBodyLeanRollDeg, Mathf.Clamp01(speedFactor + sharpTurnPulse * 0.55f));
            // X축(앞뒤): 회전/코너링 안쪽 전경 + 가속 시 앞으로 기울임, 급감속 시 미세하게 무게중심 버팀 (최대 maxBodyLeanPitchDeg)
            float turnPitchX = _smoothedTurnIntensity * Mathf.Lerp(maxBodyLeanPitchDeg * 0.32f, maxBodyLeanPitchDeg * 0.88f, Mathf.Clamp01(speedFactor + sharpTurnPulse * 0.5f));
            float accelPitchX = _smoothedForwardAccelNorm * (maxBodyLeanPitchDeg * 0.34f);
            float sprintPitchX = (isSprinting && speed > 2.2f) ? (maxBodyLeanPitchDeg * 0.24f) : 0f;
            float targetLeanPitchX = Mathf.Clamp(turnPitchX + accelPitchX + sprintPitchX, -maxBodyLeanPitchDeg * 0.45f, maxBodyLeanPitchDeg);

            Quaternion targetBodyLeanRot = Quaternion.Euler(targetLeanPitchX, 0f, targetLeanRollZ);
            bool leaningOutToStraight = targetTurnIntensity < 0.08f && Mathf.Abs(_smoothedForwardAccelNorm) < 0.12f;
            float leanSlerpRate = leaningOutToStraight ? bodyLeanReturnRate : bodyLeanInRate;
            _smoothedBodyLeanRot = Quaternion.Slerp(_smoothedBodyLeanRot, targetBodyLeanRot, 1f - Mathf.Exp(-leanSlerpRate * dt));

            float pelvisTrailYaw = -_smoothedTurnNorm * Mathf.Lerp(7.5f, 12.0f, speedFactor);
            float cutCrouchDrop = (_smoothedTurnIntensity * Mathf.Lerp(0.020f, 0.068f, speedFactor) + sharpTurnPulse * 0.045f) * _heightScale;
            float limbBlend = 1f - Mathf.Exp(-22f * dt);

            if (_overheadCursorObj != null && _overheadCursorObj.activeSelf)
                _overheadCursorObj.transform.Rotate(0f, 95f * dt, 0f, Space.Self);

            if (speed > 0.18f)
            {
                // 3단계 블렌드 트리 보간 가중치: 걷기 드리블(0~0.33) <-> 조깅 드리블(0.33~0.66) <-> 전력 질주 드리블(0.66~1.0)!
                float bSpd = _dampedBlendSpeed01;
                float walkToJogT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 0.56f, bSpd));
                float jogToSprintT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.92f, bSpd));
                float turnFootwork01 = Mathf.Clamp01(Mathf.Abs(_dampedBlendTurnAngleDeg) / 75f);

                // 보폭 빈도(Cadence): 걷기(7.0) -> 조깅(10.8) -> 질주(15.6) + 방향 전환 시 잔발 풋워크 가속!
                float baseFreq = Mathf.Lerp(Mathf.Lerp(7.0f, 10.8f, walkToJogT), 15.6f, jogToSprintT);
                float dribbleChopBoost = _isDribblingAnimState ? (1f + turnFootwork01 * 0.18f) : (1f + _smoothedTurnIntensity * 0.12f);
                float strideFreq = (baseFreq / Mathf.Sqrt(_heightScale)) * dribbleChopBoost;
                _walkCycle += dt * strideFreq;

                float swing = Mathf.Sin(_walkCycle);
                // 고관절 보폭: 걷기(19°) -> 조깅(34°) -> 질주(53°), 급회전 시 발을 짧고 빠르게 디뎌 풋워크 정밀도 향상!
                float hipAmp = Mathf.Lerp(Mathf.Lerp(19f, 34f, walkToJogT), 53f, jogToSprintT) * (1f - turnFootwork01 * 0.16f);
                float hipAngle = swing * hipAmp;
                // 상하 바운스: 걷기(0.022) -> 조깅(0.044) -> 질주(0.056)
                float bobAmp = Mathf.Lerp(Mathf.Lerp(0.022f, 0.044f, walkToJogT), 0.056f, jogToSprintT);
                float bob = Mathf.Abs(Mathf.Cos(_walkCycle)) * bobAmp * _heightScale * (1f - _smoothedTurnIntensity * 0.32f);

                Vector3 targetRootPos = new Vector3(0f, baseRootY + bob - cutCrouchDrop, 0f);
                _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, targetRootPos, limbBlend);

                Quaternion strideYawRot = (_hasCustomModel && _skinnedMixamoRig == null)
                    ? Quaternion.Euler(Mathf.Lerp(1.5f, 4.5f, jogToSprintT), -swing * Mathf.Lerp(3.5f, 7.0f, jogToSprintT) + pelvisTrailYaw, swing * Mathf.Lerp(2.0f, 4.2f, jogToSprintT))
                    : Quaternion.Euler(0f, pelvisTrailYaw, 0f);
                Quaternion targetRootRot = _smoothedBodyLeanRot * strideYawRot;
                _bodyRoot.localRotation = Quaternion.Slerp(_bodyRoot.localRotation, targetRootRot, limbBlend);

                // 상체(척추): 걷기(4°) -> 조깅(9.5°) -> 전력 질주(16.5°) 부드럽게 전경 전환 + 회전 방향 선행 트위스트!
                float spineDrivePitch = Mathf.Lerp(Mathf.Lerp(4.0f, 9.5f, walkToJogT), 16.5f, jogToSprintT);
                Quaternion targetSpineRot = Quaternion.Euler(
                    spineDrivePitch + Mathf.Max(0f, targetLeanPitchX) * 0.28f,
                    -swing * Mathf.Lerp(4.5f, 9.5f, jogToSprintT) + _smoothedTurnNorm * 16.5f,
                    -_smoothedTurnNorm * 5.5f);
                _spine.localRotation = Quaternion.Slerp(_spine.localRotation, targetSpineRot, limbBlend);

                if (_head != null)
                {
                    Quaternion targetHeadRot = Quaternion.Euler(
                        -Mathf.Max(0f, targetLeanPitchX) * 0.42f,
                        _smoothedTurnNorm * 20.0f,
                        _smoothedTurnNorm * 6.5f);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, targetHeadRot, limbBlend);
                }

                // 급턴 시 디딤발·안쪽 다리 피벗 회전 및 무릎 완충 굴곡 + 드리블 터치 순간 발등 툭 차기(Boot Tap Flick) 반영!
                float touchEnv = 0f;
                if (_dribbleTouchTimer > 0f)
                {
                    _dribbleTouchTimer = Mathf.Max(0f, _dribbleTouchTimer - dt);
                    float u = 1f - (_dribbleTouchTimer / Mathf.Max(0.02f, _dribbleTouchDuration));
                    touchEnv = Mathf.Sin(u * Mathf.PI) * _dribbleTouchIntensity;
                }
                float leftTouchHipDelta = (!_dribbleTouchRightFoot ? -31.0f * touchEnv : 0f);
                float rightTouchHipDelta = (_dribbleTouchRightFoot ? -31.0f * touchEnv : 0f);
                float leftTouchKneeDelta = (!_dribbleTouchRightFoot ? -22.0f * touchEnv : 0f);
                float rightTouchKneeDelta = (_dribbleTouchRightFoot ? -22.0f * touchEnv : 0f);

                float pivotHipYaw = _smoothedTurnNorm * 10.0f + Mathf.Clamp(_dampedBlendTurnAngleDeg * 0.08f, -8f, 8f);
                float kneeLiftAmp = Mathf.Lerp(Mathf.Lerp(24f, 40f, walkToJogT), 56f, jogToSprintT);
                float turnKneeBoost = _smoothedTurnIntensity * 11.0f + turnFootwork01 * 7.0f;
                _leftHip.localRotation = Quaternion.Slerp(_leftHip.localRotation, Quaternion.Euler(hipAngle + leftTouchHipDelta, pivotHipYaw, -_smoothedTurnNorm * 5.5f), limbBlend);
                _rightHip.localRotation = Quaternion.Slerp(_rightHip.localRotation, Quaternion.Euler(-hipAngle + rightTouchHipDelta, pivotHipYaw, -_smoothedTurnNorm * 5.5f), limbBlend);

                _leftKnee.localRotation = Quaternion.Slerp(_leftKnee.localRotation, Quaternion.Euler(Mathf.Max(2f, Mathf.Max(0f, -swing) * kneeLiftAmp + 7f + turnKneeBoost + leftTouchKneeDelta), 0f, 0f), limbBlend);
                _rightKnee.localRotation = Quaternion.Slerp(_rightKnee.localRotation, Quaternion.Euler(Mathf.Max(2f, Mathf.Max(0f, swing) * kneeLiftAmp + 7f + turnKneeBoost + rightTouchKneeDelta), 0f, 0f), limbBlend);

                if (_isHoldingBall)
                {
                    // 정식 Unity LH 외전(왼팔 -Z, 오른팔 +Z) + 흉부 여유 확보
                    _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(-56f, 18f, -18f), limbBlend);
                    _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(-56f, -18f, 18f), limbBlend);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(-66f, 0f, 0f), limbBlend);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(-66f, 0f, 0f), limbBlend);
                }
                else
                {
                    // 걷기(느긋한 팔) -> 조깅(경쾌한 밸런스 팔) -> 질주(강한 펌핑 팔) 부드러운 3단계 보간!
                    float armSwingScale = Mathf.Lerp(Mathf.Lerp(0.52f, 0.78f, walkToJogT), 0.96f, jogToSprintT);
                    float leftAbduct = -10f - Mathf.Max(0f, _smoothedTurnNorm) * 15.0f - _smoothedTurnIntensity * 3.0f - (_isDribblingAnimState ? 3.5f : 0f);
                    float rightAbduct = 10f + Mathf.Max(0f, -_smoothedTurnNorm) * 15.0f + _smoothedTurnIntensity * 3.0f + (_isDribblingAnimState ? 3.5f : 0f);
                    _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(-hipAngle * armSwingScale, _smoothedTurnNorm * 8f, leftAbduct), limbBlend);
                    _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(hipAngle * armSwingScale, _smoothedTurnNorm * 8f, rightAbduct), limbBlend);
                    float elbowBend = Mathf.Lerp(Mathf.Lerp(-24f, -46f, walkToJogT), -72f, jogToSprintT) - _smoothedTurnIntensity * 8f;
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(elbowBend, 0f, 0f), limbBlend);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(elbowBend, 0f, 0f), limbBlend);
                }

                HandGesture moveGesture = HandGesture.RelaxedRun;
                if (!_isHoldingBall && _duelSmoothedIntensity01 > 0.04f)
                    ApplyPhysicalDuelContactOverlay(baseRootY, dt, isStanding: false, ref moveGesture);

                ApplyProceduralHandGesture(moveGesture, dt);
                UpdateSecondaryHairAndClothPhysics(planarVelocity, isSprinting, dt);

                // 호날두·메시·마테우스·콜파머 3D 모델도 동일한 전신 턴 뱅킹 + 상체 선행 회전 + 실시간 몸싸움 팔/어깨 포즈 구동!
                if (_skinnedMixamoRig != null)
                {
                    _skinnedMixamoRig.ApplyFromProceduralPose(
                        _spine, _head,
                        _leftHip, _leftKnee,
                        _rightHip, _rightKnee,
                        _leftShoulder, _leftElbow,
                        _rightShoulder, _rightElbow,
                        Mathf.Clamp01(dt * 20f),
                        moveGesture,
                        _hairSwayPitch * 0.14f,
                        _hairSwayRoll * 0.14f);
                }
            }
            else
            {
                bool pivotingInPlace = _smoothedTurnIntensity > 0.12f;
                if (pivotingInPlace)
                    _turnPivotStepPhase += dt * Mathf.Lerp(9.5f, 15.5f, _smoothedTurnIntensity);
                float pivotSwing = pivotingInPlace ? Mathf.Sin(_turnPivotStepPhase) * _smoothedTurnIntensity : 0f;

                float idleBlend = 1f - Mathf.Exp(-14f * dt);
                float breathe = Mathf.Sin(Time.time * 3.2f) * 0.016f * _heightScale;
                _bodyRoot.localPosition = Vector3.Lerp(
                    _bodyRoot.localPosition,
                    new Vector3(0f, baseRootY + (_skinnedMixamoRig != null ? 0f : breathe) - cutCrouchDrop, 0f),
                    idleBlend);
                _bodyRoot.localRotation = Quaternion.Slerp(
                    _bodyRoot.localRotation,
                    _smoothedBodyLeanRot * Quaternion.Euler(0f, pelvisTrailYaw, 0f),
                    idleBlend);

                _spine.localRotation = Quaternion.Slerp(
                    _spine.localRotation,
                    Quaternion.Euler((_isHoldingBall ? 6f : 3f) + Mathf.Max(0f, targetLeanPitchX) * 0.35f, _smoothedTurnNorm * 14f, -_smoothedTurnNorm * 5f),
                    idleBlend);
                if (_head != null)
                {
                    _head.localRotation = Quaternion.Slerp(
                        _head.localRotation,
                        Quaternion.Euler(0f, _smoothedTurnNorm * 18f, _smoothedTurnNorm * 4f),
                        idleBlend);
                }

                _leftHip.localRotation = Quaternion.Slerp(_leftHip.localRotation, Quaternion.Euler(pivotSwing * 16f, _smoothedTurnNorm * 8f, -3f - _smoothedTurnNorm * 3f), idleBlend);
                _rightHip.localRotation = Quaternion.Slerp(_rightHip.localRotation, Quaternion.Euler(-pivotSwing * 16f, _smoothedTurnNorm * 8f, 3f - _smoothedTurnNorm * 3f), idleBlend);
                _leftKnee.localRotation = Quaternion.Slerp(_leftKnee.localRotation, Quaternion.Euler(5f + Mathf.Max(0f, -pivotSwing) * 20f + _smoothedTurnIntensity * 9f, 0f, 0f), idleBlend);
                _rightKnee.localRotation = Quaternion.Slerp(_rightKnee.localRotation, Quaternion.Euler(5f + Mathf.Max(0f, pivotSwing) * 20f + _smoothedTurnIntensity * 9f, 0f, 0f), idleBlend);

                if (_isHoldingBall)
                {
                    _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(-58f, 18f, -18f), idleBlend);
                    _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(-58f, -18f, 18f), idleBlend);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(-66f, 0f, 0f), idleBlend);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(-66f, 0f, 0f), idleBlend);
                }
                else
                {
                    float leftIdleOut = -10f - Mathf.Max(0f, _smoothedTurnNorm) * 10f;
                    float rightIdleOut = 10f + Mathf.Max(0f, -_smoothedTurnNorm) * 10f;
                    _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(-pivotSwing * 10f, 0f, leftIdleOut), idleBlend);
                    _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(pivotSwing * 10f, 0f, rightIdleOut), idleBlend);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(-18f - _smoothedTurnIntensity * 12f, 0f, 0f), idleBlend);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(-18f - _smoothedTurnIntensity * 12f, 0f, 0f), idleBlend);
                }

                HandGesture idleGesture = HandGesture.RelaxedRun;
                bool activeStandingDuel = !_isHoldingBall && _duelSmoothedIntensity01 > 0.05f;
                if (activeStandingDuel)
                    ApplyPhysicalDuelContactOverlay(baseRootY, dt, isStanding: true, ref idleGesture);

                if (_skinnedMixamoRig != null)
                {
                    if (pivotingInPlace || activeStandingDuel)
                    {
                        _skinnedMixamoRig.ApplyFromProceduralPose(
                            _spine, _head,
                            _leftHip, _leftKnee,
                            _rightHip, _rightKnee,
                            _leftShoulder, _leftElbow,
                            _rightShoulder, _rightElbow,
                            Mathf.Clamp01(dt * 18f),
                            idleGesture,
                            _hairSwayPitch * 0.10f,
                            _hairSwayRoll * 0.10f);
                    }
                    else
                    {
                        _skinnedMixamoRig.ApplyIdlePose(Time.time, Mathf.Clamp01(dt * 12f));
                    }
                }
                ApplyProceduralHandGesture(idleGesture, dt);
                UpdateSecondaryHairAndClothPhysics(Vector3.zero, false, dt);
            }
        }

        /// <summary>
        /// FIFA / EA FC 스타일 실시간 몸싸움(어깨 경합·등 뒤 밀치기·팔 벌려 막기·유니폼 잡아당기기) 연속 포즈 오버레이!
        /// 주행 중이든 제자리 경합이든 두 선수가 밀착하면 어깨를 기대고 팔을 뻗어 서로 밀고 버티는 모습이 확실히 보이게 함.
        /// </summary>
        private void ApplyPhysicalDuelContactOverlay(float baseRootY, float dt, bool isStanding, ref HandGesture outGesture)
        {
            float w = Mathf.Clamp01(_duelSmoothedIntensity01);
            if (w <= 0.03f) return;

            float pulsePhase = _duelPulseTimer > 0f ? (_duelPulseTimer / 0.24f) : 0f;
            float pulseKick = Mathf.Sin(pulsePhase * Mathf.PI) * _duelPulseIntensity;
            float heave = Mathf.Sin(_duelStruggleCycle) * w;
            float effort = Mathf.Clamp01(w + pulseKick * 0.45f);

            float side = _duelContactSideSign; // -1 상대가 왼쪽, +1 상대가 오른쪽
            float fb = _duelContactFrontBack;  // +1 상대가 내 정면(등 뒤에서 밀기), -1 상대가 내 등 뒤
            float absSide = Mathf.Abs(side);
            float pushFromBehindW = (!_duelIsCarrier && fb > 0.25f) ? Mathf.InverseLerp(0.25f, 0.85f, fb) : 0f;
            float fendRearW = (_duelIsCarrier && fb < -0.25f) ? Mathf.InverseLerp(-0.25f, -0.85f, fb) : 0f;
            float sideLockW = Mathf.Clamp01(1f - Mathf.Max(pushFromBehindW, fendRearW) * 0.72f);

            // 1) 무게중심 낮추기 + 어깨 충돌 반동(좌우/전후 미세 쏠림)
            float crouchDrop = (0.085f + 0.065f * effort) * _heightScale;
            float latShift = (side * (0.09f * sideLockW + 0.08f * pulseKick) + heave * 0.025f * side) * _heightScale;
            float fwdShift = (pushFromBehindW * (0.11f * effort + 0.07f * pulseKick) - fendRearW * 0.05f * effort) * _heightScale;
            Vector3 targetPos = new Vector3(
                _bodyRoot.localPosition.x + latShift,
                Mathf.Min(_bodyRoot.localPosition.y, baseRootY - crouchDrop),
                _bodyRoot.localPosition.z + fwdShift);
            _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, targetPos, Mathf.Clamp01(w * 0.90f));

            // 2) 상체 기울임: 상대 쪽으로 어깨를 묵직하게 들이밀거나(sideLock), 등 뒤에서 강하게 밀어붙임(pushFromBehind)
            float leanPitch = (11f + 13f * pushFromBehindW + 8f * pulseKick) * effort;
            float leanRoll = -side * (16f * sideLockW + 10f * pulseKick + 4f * heave) * effort;
            float twistYaw = -side * (16f * sideLockW + 8f * fendRearW) * effort + heave * 5f;
            Quaternion duelRootRot = Quaternion.Euler(leanPitch, twistYaw, leanRoll);
            _bodyRoot.localRotation = Quaternion.Slerp(_bodyRoot.localRotation, duelRootRot, Mathf.Clamp01(w * 0.82f));

            Quaternion duelSpineRot = Quaternion.Euler(
                (14f + 12f * pushFromBehindW + 7f * pulseKick) * effort,
                -side * (18f * sideLockW + 8f * heave) * effort,
                -side * (10f * sideLockW + 5f * pulseKick) * effort);
            _spine.localRotation = Quaternion.Slerp(_spine.localRotation, duelSpineRot, Mathf.Clamp01(w * 0.85f));

            if (_head != null)
            {
                Quaternion duelHeadRot = Quaternion.Euler(
                    -8f * effort,
                    Mathf.Clamp(side * 22f * effort, -26f, 26f),
                    side * 6f * effort);
                _head.localRotation = Quaternion.Slerp(_head.localRotation, duelHeadRot, Mathf.Clamp01(w * 0.72f));
            }

            // 3) 하체: 제자리 밀착 경합 시 스탠스를 넓히고 무릎을 깊게 굽혀 힘겨루기 발버둥 표현
            if (isStanding)
            {
                float stepPump = Mathf.Sin(_duelStruggleCycle * 0.85f) * effort;
                _leftHip.localRotation = Quaternion.Slerp(_leftHip.localRotation, Quaternion.Euler(-16f * effort + stepPump * 14f, -6f, -12f * effort), w * 0.85f);
                _rightHip.localRotation = Quaternion.Slerp(_rightHip.localRotation, Quaternion.Euler(-12f * effort - stepPump * 14f, 6f, 12f * effort), w * 0.85f);
                _leftKnee.localRotation = Quaternion.Slerp(_leftKnee.localRotation, Quaternion.Euler(28f + 18f * effort + Mathf.Max(0f, stepPump) * 16f, 0f, 0f), w * 0.85f);
                _rightKnee.localRotation = Quaternion.Slerp(_rightKnee.localRotation, Quaternion.Euler(28f + 18f * effort + Mathf.Max(0f, -stepPump) * 16f, 0f, 0f), w * 0.85f);
            }
            else
            {
                // 달리며 어깨 경합 중에도 무릎을 더 낮춰 버티는 스텝
                Vector3 lkE = _leftKnee.localRotation.eulerAngles;
                Vector3 rkE = _rightKnee.localRotation.eulerAngles;
                float lkX = Mathf.Clamp(NormalizeSignedAngleDeg(lkE.x) + 14f * effort, 8f, 88f);
                float rkX = Mathf.Clamp(NormalizeSignedAngleDeg(rkE.x) + 14f * effort, 8f, 88f);
                _leftKnee.localRotation = Quaternion.Euler(lkX, 0f, 0f);
                _rightKnee.localRotation = Quaternion.Euler(rkX, 0f, 0f);
            }

            // 4) 팔/전완근 몸싸움 모션 (정식 Unity LH 외전: 왼팔 -Z, 오른팔 +Z!)
            //    - 수비수가 등 뒤에서 밀 때: 양팔(또는 근접 팔)을 앞으로 뻗어 상대 등/어깨를 밀치고 잡아당김!
            //    - 측면 어깨 경합 시: 상대 쪽 팔을 옆/앞으로 뻗어 암바(Arm-bar) 밀어내기 + 반대팔은 균형 잡기!
            //    - 공격수가 뒤 수비수를 막을 때: 근접 팔을 뒤·옆으로 활짝 뻗어 견제!
            float leftNearW = Mathf.Clamp01(Mathf.Max(0f, -side) * 1.15f + (absSide < 0.25f ? 0.55f : 0f));
            float rightNearW = Mathf.Clamp01(Mathf.Max(0f, side) * 1.15f + (absSide < 0.25f ? 0.55f : 0f));

            float leftPitch, leftOut, leftElbowX;
            float rightPitch, rightOut, rightElbowX;

            if (pushFromBehindW > 0.35f)
            {
                // 수비수가 등 뒤에서 두 팔로 밀어붙이며 어깨/유니폼을 잡는 자세!
                float shoveOsc = heave * 10f + pulseKick * 18f;
                leftPitch = -56f - 16f * effort - shoveOsc * 0.7f;
                rightPitch = -56f - 16f * effort + shoveOsc * 0.4f - pulseKick * 14f;
                leftOut = 24f + 14f * leftNearW + 10f * effort;
                rightOut = 24f + 14f * rightNearW + 10f * effort;
                leftElbowX = -46f + pulseKick * 22f;
                rightElbowX = -46f + pulseKick * 22f;
                outGesture = HandGesture.PowerFist;
            }
            else if (fendRearW > 0.35f)
            {
                // 볼 소유자가 드리블 중 뒤에서 붙는 수비수를 팔을 뒤·옆으로 뻗어 막아내는 자세!
                float fendBoost = 16f * pulseKick + 6f * heave;
                leftPitch = 14f + 14f * leftNearW;
                rightPitch = 14f + 14f * rightNearW;
                leftOut = 32f + 28f * leftNearW + fendBoost * leftNearW;
                rightOut = 32f + 28f * rightNearW + fendBoost * rightNearW;
                leftElbowX = -32f - 14f * leftNearW;
                rightElbowX = -32f - 14f * rightNearW;
                outGesture = HandGesture.OpenSpread;
            }
            else
            {
                // 측면 어깨 대 어깨 경합! 상대 쪽 팔은 쭉 뻗어 어깨/가슴을 밀어내고(Fend/Grapple), 반대팔은 밸런스!
                float shoveAmt = 14f * pulseKick + 7f * heave;
                float nearPitch = _duelIsCarrier ? (-36f - shoveAmt * 0.6f) : (-54f - shoveAmt);
                float nearOut = (_duelIsCarrier ? 54f : 44f) + 12f * effort + shoveAmt * 0.5f;
                float nearElbow = _duelIsCarrier ? (-26f + pulseKick * 14f) : (-44f + pulseKick * 18f);

                float farPitch = -14f + heave * 12f;
                float farOut = 26f + 12f * effort;
                float farElbow = -54f;

                leftPitch = Mathf.Lerp(farPitch, nearPitch, leftNearW);
                leftOut = Mathf.Lerp(farOut, nearOut, leftNearW);
                leftElbowX = Mathf.Lerp(farElbow, nearElbow, leftNearW);

                rightPitch = Mathf.Lerp(farPitch, nearPitch, rightNearW);
                rightOut = Mathf.Lerp(farOut, nearOut, rightNearW);
                rightElbowX = Mathf.Lerp(farElbow, nearElbow, rightNearW);

                outGesture = _duelIsCarrier ? HandGesture.OpenSpread : HandGesture.PowerFist;
            }

            float armBlend = Mathf.Clamp01(w * 0.92f);
            _leftShoulder.localRotation = Quaternion.Slerp(_leftShoulder.localRotation, Quaternion.Euler(leftPitch, 0f, -leftOut), armBlend);
            _rightShoulder.localRotation = Quaternion.Slerp(_rightShoulder.localRotation, Quaternion.Euler(rightPitch, 0f, rightOut), armBlend);
            if (_leftElbow != null)
                _leftElbow.localRotation = Quaternion.Slerp(_leftElbow.localRotation, Quaternion.Euler(leftElbowX, 0f, 0f), armBlend);
            if (_rightElbow != null)
                _rightElbow.localRotation = Quaternion.Slerp(_rightElbow.localRotation, Quaternion.Euler(rightElbowX, 0f, 0f), armBlend);
        }

        private void FinalizeActionArmAntiClipAndLH()
        {
            // ApplyActionPose 내부의 논리적 외전 규약(왼팔 +Z 외전 / 오른팔 -Z 외전)을
            // 실제 Unity 왼손 좌표계(왼팔 -Z 외전 / 오른팔 +Z 외전)로 변환하고,
            // 세레머니·킥·태클 시 팔뚝이 몸통/흉곽을 뚫고 들어가는 클리핑을 원천 차단!
            if (_leftShoulder != null)
            {
                Vector3 e = _leftShoulder.localRotation.eulerAngles;
                float x = NormalizeSignedAngleDeg(e.x);
                float y = NormalizeSignedAngleDeg(e.y);
                float outwardZ = NormalizeSignedAngleDeg(e.z); // 논리 외전(+가 바깥쪽)
                float minOut = x < -25f ? 14f : 6f;
                if (outwardZ < minOut) outwardZ = minOut;
                y = Mathf.Clamp(y, -34f, 28f);
                _leftShoulder.localRotation = Quaternion.Euler(x, y, -outwardZ);
            }
            if (_rightShoulder != null)
            {
                Vector3 e = _rightShoulder.localRotation.eulerAngles;
                float x = NormalizeSignedAngleDeg(e.x);
                float y = NormalizeSignedAngleDeg(e.y);
                float outwardZ = -NormalizeSignedAngleDeg(e.z); // 논리 외전(+가 바깥쪽)
                float minOut = x < -25f ? 14f : 6f;
                if (outwardZ < minOut) outwardZ = minOut;
                y = Mathf.Clamp(y, -28f, 34f);
                _rightShoulder.localRotation = Quaternion.Euler(x, y, outwardZ);
            }
            if (_leftElbow != null)
            {
                float ex = Mathf.Clamp(NormalizeSignedAngleDeg(_leftElbow.localRotation.eulerAngles.x), -92f, 5f);
                _leftElbow.localRotation = Quaternion.Euler(ex, 0f, 0f);
            }
            if (_rightElbow != null)
            {
                float ex = Mathf.Clamp(NormalizeSignedAngleDeg(_rightElbow.localRotation.eulerAngles.x), -92f, 5f);
                _rightElbow.localRotation = Quaternion.Euler(ex, 0f, 0f);
            }
        }

        private static float NormalizeSignedAngleDeg(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            if (deg < -180f) deg += 360f;
            return deg;
        }

        private HandGesture ResolveCurrentHandGesture()
        {
            if (_currentAction == AnimAction.Celebrate)
            {
                switch (_currentCelebrationStyle)
                {
                    case SignatureCelebration.MessiSkyPoint:
                    case SignatureCelebration.R9FingerWag:
                        return HandGesture.SkyPoint;
                    case SignatureCelebration.RonaldoSiu:
                        return (_actionTimer / Mathf.Max(0.01f, _actionDuration)) >= 0.45f
                            ? HandGesture.OpenSpread
                            : HandGesture.PowerFist;
                    case SignatureCelebration.BellinghamStand:
                    case SignatureCelebration.KneeSlide:
                    case SignatureCelebration.BackflipJump:
                        return HandGesture.OpenSpread;
                    case SignatureCelebration.PeleFistJump:
                    case SignatureCelebration.FistPumpRoar:
                    case SignatureCelebration.MaradonaCameraRoar:
                        return HandGesture.PowerFist;
                    default:
                        return HandGesture.RelaxedFlat;
                }
            }
            if (_currentAction == AnimAction.HissatsuSignature)
            {
                switch (_activeHissatsuAnim)
                {
                    case PlayerHissatsuType.HeavensTime:
                    case PlayerHissatsuType.TenkuuOtoshi:
                    case PlayerHissatsuType.EmperorPenguin2:
                        return HandGesture.SkyPoint;
                    case PlayerHissatsuType.TheWall:
                    case PlayerHissatsuType.BakunetsuStorm:
                    case PlayerHissatsuType.TigerDrive:
                    case PlayerHissatsuType.IgniteSteal:
                    case PlayerHissatsuType.WolfLegend:
                        return HandGesture.PowerFist;
                    default:
                        return HandGesture.OpenSpread;
                }
            }
            if (_currentAction == AnimAction.ShoulderBarge)
                return HandGesture.PowerFist;
            if (_currentAction == AnimAction.FireTornado || _currentAction == AnimAction.GodHand || _currentAction == AnimAction.KeeperDive || _currentAction == AnimAction.RefereeProtest || _currentAction == AnimAction.GoalDisappointed || _currentAction == AnimAction.ThrowInThrow || _currentAction == AnimAction.Stumble)
                return HandGesture.OpenSpread;
            return HandGesture.RelaxedRun;
        }

        private void ApplyProceduralHandGesture(HandGesture gesture, float dt)
        {
            float blend = Mathf.Clamp01(dt * 18f);
            ApplySingleHandGesture(_leftHandRig, gesture, blend);
            ApplySingleHandGesture(_rightHandRig, gesture, blend);
        }

        private static void ApplySingleHandGesture(HandRig rig, HandGesture gesture, float blend)
        {
            if (rig.indexPivot == null || rig.otherFingersPivot == null || rig.thumbPivot == null)
                return;

            float s = rig.sideSign; // -1 left, +1 right -> 안쪽 말림은 -s*Z
            float idxCurl, othCurl, thmCurl;
            switch (gesture)
            {
                case HandGesture.OpenSpread:
                    idxCurl = -8f; othCurl = -6f; thmCurl = -10f;
                    break;
                case HandGesture.SkyPoint:
                    idxCurl = -4f; othCurl = 78f; thmCurl = 42f;
                    break;
                case HandGesture.PowerFist:
                    idxCurl = 82f; othCurl = 88f; thmCurl = 52f;
                    break;
                case HandGesture.RelaxedFlat:
                    idxCurl = 8f; othCurl = 10f; thmCurl = 6f;
                    break;
                default: // RelaxedRun
                    idxCurl = 28f; othCurl = 36f; thmCurl = 18f;
                    break;
            }

            Quaternion idxTarget = Quaternion.Euler(0f, 0f, -s * idxCurl);
            Quaternion othTarget = Quaternion.Euler(0f, 0f, -s * othCurl);
            Quaternion thmTarget = Quaternion.Euler(-36f + thmCurl * 0.45f, 0f, -s * (16f + thmCurl * 0.65f));

            rig.indexPivot.localRotation = Quaternion.Slerp(rig.indexPivot.localRotation, idxTarget, blend);
            rig.otherFingersPivot.localRotation = Quaternion.Slerp(rig.otherFingersPivot.localRotation, othTarget, blend);
            rig.thumbPivot.localRotation = Quaternion.Slerp(rig.thumbPivot.localRotation, thmTarget, blend);
        }

        private void UpdateSecondaryHairAndClothPhysics(Vector3 planarVelocity, bool isSprinting, float dt)
        {
            if (dt <= 0.0001f) return;
            float safeDt = Mathf.Min(dt, 0.05f);

            float speed = planarVelocity.magnitude;
            float curYaw = transform.eulerAngles.y;
            float curBodyY = _bodyRoot != null ? _bodyRoot.localPosition.y : 0f;

            float yawDelta = _hasSecondaryPrevState ? Mathf.DeltaAngle(_prevWorldYaw, curYaw) : 0f;
            float vertVel = _hasSecondaryPrevState ? (curBodyY - _prevBodyLocalY) / safeDt : 0f;
            _prevWorldYaw = curYaw;
            _prevBodyLocalY = curBodyY;
            _hasSecondaryPrevState = true;

            // 1) 머리카락 2축 스프링-댐퍼 진자 물리 (질주 바람 뒤로 날림 + 점프/착지 바운스 + 급선회 휩쓸림!)
            float speedNorm = Mathf.Clamp01(speed / 9.2f);
            float targetPitch = Mathf.Clamp(speedNorm * (isSprinting ? 22f : 13f) - vertVel * 4.5f, -18f, 34f);
            float targetRoll = Mathf.Clamp(-yawDelta * 1.45f, -26f, 26f);

            const float stiffness = 135f;
            const float damping = 13.5f;
            _hairSwayPitchVel += ((targetPitch - _hairSwayPitch) * stiffness - _hairSwayPitchVel * damping) * safeDt;
            _hairSwayPitch = Mathf.Clamp(_hairSwayPitch + _hairSwayPitchVel * safeDt, -26f, 40f);
            _hairSwayRollVel += ((targetRoll - _hairSwayRoll) * stiffness - _hairSwayRollVel * damping) * safeDt;
            _hairSwayRoll = Mathf.Clamp(_hairSwayRoll + _hairSwayRollVel * safeDt, -30f, 30f);

            float timeNow = Time.time;
            for (int i = 0; i < _hairStrands.Count; i++)
            {
                HairStrandNode hs = _hairStrands[i];
                if (hs.pivot == null) continue;
                float flutter = Mathf.Sin(timeNow * (9.5f + speedNorm * 11f) + hs.phaseOffset) * (1.2f + speedNorm * 4.8f);
                float p = (_hairSwayPitch + flutter) * hs.flexWeight;
                float r = (_hairSwayRoll + flutter * 0.45f) * hs.flexWeight;
                hs.pivot.localRotation = hs.restRot * Quaternion.Euler(p, 0f, r);
            }

            // 2) 유니폼 옷자락·소매·반바지 밑단 실시간 천 흔들림 물리!
            float targetWind = Mathf.Clamp01(speedNorm + Mathf.Abs(vertVel) * 0.25f + (isSprinting ? 0.22f : 0f));
            _clothWindBlend = Mathf.Lerp(_clothWindBlend, targetWind, Mathf.Clamp01(safeDt * 12f));
            _clothFlutterPhase += safeDt * Mathf.Lerp(5.5f, 21.0f, _clothWindBlend);

            for (int i = 0; i < _clothFlaps.Count; i++)
            {
                ClothFlapNode cf = _clothFlaps[i];
                if (cf.pivot == null) continue;
                float wave = Mathf.Sin(_clothFlutterPhase + cf.phaseOffset);
                float jumpFlare = Mathf.Clamp(-vertVel * 3.8f, -6f, 18f);
                float drag = _clothWindBlend * cf.flutterAmp;
                float pitch = cf.windAxisPitch * (drag * (0.65f + 0.45f * wave) + jumpFlare);
                float roll = cf.windAxisRoll * (drag * 0.45f * wave + _hairSwayRoll * 0.35f + jumpFlare * 0.55f);
                cf.pivot.localRotation = cf.restRot * Quaternion.Euler(pitch, 0f, roll);
            }
        }

        private void ApplyActionPose(AnimAction action, float t, float baseRootY)
        {
            Transform kickHip = _animKickFoot == PreferredFoot.Right ? _rightHip : _leftHip;
            Transform kickKnee = _animKickFoot == PreferredFoot.Right ? _rightKnee : _leftKnee;
            Transform plantHip = _animKickFoot == PreferredFoot.Right ? _leftHip : _rightHip;
            Transform plantKnee = _animKickFoot == PreferredFoot.Right ? _leftKnee : _rightKnee;
            float sideSign = _animKickFoot == PreferredFoot.Right ? 1f : -1f;

            switch (action)
            {
                case AnimAction.FreeKickStrike:
                {
                    // EA FC / FIFA 전용 프리킥 타격 & 팔로우스루 모션:
                    // 타점(_fkStrikeSpinPoint)에 따라 베컴/메시 감아차기 · 트리벨라 아웃프런트 · 호날두 너클볼 폼을 차별화!
                    bool isRight = _animKickFoot == PreferredFoot.Right;
                    bool isTrivela = (isRight && _fkStrikeSpinPoint.x < -0.22f) || (!isRight && _fkStrikeSpinPoint.x > 0.22f);
                    bool isCurlWhip = Mathf.Abs(_fkStrikeSpinPoint.x) >= 0.22f && !isTrivela;
                    bool isTopspin = _fkStrikeSpinPoint.y < -0.26f;

                    float hipPitch;
                    float kneePitch;
                    if (t < 0.26f)
                    {
                        float p = SmoothStep01(t / 0.26f);
                        hipPitch = Mathf.Lerp(10f, 68f, p);
                        kneePitch = Mathf.Lerp(16f, 88f, p);
                    }
                    else if (t < 0.64f)
                    {
                        float p = SmoothStep01((t - 0.26f) / 0.38f);
                        float peakSwing = isCurlWhip ? -98f : (isTopspin ? -92f : -84f);
                        hipPitch = Mathf.Lerp(68f, peakSwing, p);
                        kneePitch = Mathf.Lerp(88f, isCurlWhip ? 6f : 12f, p);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.64f) / 0.36f);
                        float peakSwing = isCurlWhip ? -98f : (isTopspin ? -92f : -84f);
                        hipPitch = Mathf.Lerp(peakSwing, 0f, p);
                        kneePitch = Mathf.Lerp(10f, 8f, p);
                    }

                    float arc = Mathf.Sin(t * Mathf.PI);
                    float leanRoll = isCurlWhip ? -sideSign * 36f : (isTrivela ? sideSign * 22f : -sideSign * 14f);
                    float twistYaw = isCurlWhip
                        ? Mathf.Lerp(-sideSign * 32f, sideSign * 52f, SmoothStep01(t))
                        : (isTrivela
                            ? Mathf.Lerp(sideSign * 18f, -sideSign * 36f, SmoothStep01(t))
                            : Mathf.Lerp(-sideSign * 16f, sideSign * 26f, SmoothStep01(t)));
                    float hipYaw = isCurlWhip ? -sideSign * 42f * arc : (isTrivela ? sideSign * 28f * arc : -sideSign * 10f * arc);
                    float hipRoll = isCurlWhip ? sideSign * 24f * arc : (isTrivela ? -sideSign * 16f * arc : sideSign * 8f * arc);

                    _bodyRoot.localPosition = new Vector3(
                        -sideSign * (isCurlWhip ? 0.14f : 0.06f) * arc,
                        baseRootY - (isCurlWhip ? 0.09f : 0.05f) * arc * _heightScale,
                        0.12f * arc);
                    _bodyRoot.localRotation = Quaternion.Euler((isTopspin ? 8f : -16f) * arc, twistYaw, leanRoll * arc);
                    _spine.localRotation = Quaternion.Euler((isTopspin ? 10f : -10f) * arc, twistYaw * 0.42f, leanRoll * 0.38f * arc);
                    kickHip.localRotation = Quaternion.Euler(hipPitch, hipYaw, hipRoll);
                    kickKnee.localRotation = Quaternion.Euler(kneePitch, 0f, 0f);
                    plantHip.localRotation = Quaternion.Euler(26f * arc, 0f, -sideSign * 12f * arc);
                    plantKnee.localRotation = Quaternion.Euler(34f * arc + 8f, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-38f * arc, 0f, 64f * arc);
                    _rightShoulder.localRotation = Quaternion.Euler(-26f * arc, 0f, -64f * arc);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-24f * arc, 0f, 0f);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-24f * arc, 0f, 0f);
                    break;
                }

                case AnimAction.NormalKick:
                {
                    float hipPitch;
                    float kneePitch;
                    if (_isFinessePose)
                    {
                        // 손흥민/앙리 스타일 감아차기: 상체를 바깥쪽으로 깊게 기울이고 고관절을 활짝 열어 인사이드 풀스윙!
                        if (t < 0.30f)
                        {
                            float p = SmoothStep01(t / 0.30f);
                            hipPitch = Mathf.Lerp(0f, 56f, p);
                            kneePitch = Mathf.Lerp(10f, 76f, p);
                        }
                        else if (t < 0.70f)
                        {
                            float p = SmoothStep01((t - 0.30f) / 0.40f);
                            hipPitch = Mathf.Lerp(56f, -84f, p);
                            kneePitch = Mathf.Lerp(76f, 8f, p);
                        }
                        else
                        {
                            float p = SmoothStep01((t - 0.70f) / 0.30f);
                            hipPitch = Mathf.Lerp(-84f, 0f, p);
                            kneePitch = Mathf.Lerp(8f, 8f, p);
                        }

                        float arc = Mathf.Sin(t * Mathf.PI);
                        float followTwist = Mathf.Lerp(-sideSign * 26f, sideSign * 44f, SmoothStep01(t));
                        _bodyRoot.localPosition = new Vector3(-sideSign * 0.10f * arc, baseRootY - 0.06f * arc * _heightScale, 0.08f * arc);
                        _bodyRoot.localRotation = Quaternion.Euler(-14f * arc, followTwist, -sideSign * 30f * arc);
                        _spine.localRotation = Quaternion.Euler(-8f * arc, followTwist * 0.45f, -sideSign * 12f * arc);
                        kickHip.localRotation = Quaternion.Euler(hipPitch, -sideSign * 38f * arc, sideSign * 20f * arc);
                        kickKnee.localRotation = Quaternion.Euler(kneePitch, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(22f * arc, 0f, -sideSign * 10f * arc);
                        plantKnee.localRotation = Quaternion.Euler(28f * arc + 8f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-52f * arc, 0f, 62f * arc);
                        _rightShoulder.localRotation = Quaternion.Euler(34f * arc, 0f, -58f * arc);
                    }
                    else
                    {
                        if (t < 0.32f)
                        {
                            float p = t / 0.32f;
                            hipPitch = Mathf.Lerp(0f, 54f, p);
                            kneePitch = Mathf.Lerp(10f, 72f, p);
                        }
                        else if (t < 0.68f)
                        {
                            float p = (t - 0.32f) / 0.36f;
                            hipPitch = Mathf.Lerp(54f, -76f, p);
                            kneePitch = Mathf.Lerp(72f, 5f, p);
                        }
                        else
                        {
                            float p = (t - 0.68f) / 0.32f;
                            hipPitch = Mathf.Lerp(-76f, 0f, p);
                            kneePitch = Mathf.Lerp(5f, 8f, p);
                        }

                        float arc = Mathf.Sin(t * Mathf.PI);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY, 0.06f * arc);
                        _bodyRoot.localRotation = Quaternion.Euler(-14f * arc, -sideSign * 22f * arc, -sideSign * 12f * arc);
                        kickHip.localRotation = Quaternion.Euler(hipPitch, 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(kneePitch, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(18f * arc, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(20f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-40f * arc, 0f, 34f * arc);
                        _rightShoulder.localRotation = Quaternion.Euler(30f * arc, 0f, -34f * arc);
                    }
                    break;
                }

                case AnimAction.OverheadKick:
                {
                    // 교과서적 공중 더블 시저스 바이시클 오버헤드킥!
                    // 1) 압축 도약(0~0.16) -> 2) 축발 선행 킥업 + 공중 완전 역회전(0.16~0.50) -> 3) 주발 초고속 오버헤드 강타(0.50~0.76) -> 4) 아크로바틱 착지(0.76~1.00)
                    float jumpArc = t < 0.14f
                        ? -Mathf.Sin((t / 0.14f) * Mathf.PI) * 0.10f
                        : Mathf.Sin(Mathf.Clamp01((t - 0.14f) / 0.86f) * Mathf.PI);
                    float jumpHeight = jumpArc * (IsFirstPersonMode ? 1.32f : 1.64f) * _heightScale;

                    float bodyPitch;
                    if (IsFirstPersonMode)
                    {
                        bodyPitch = -48f * Mathf.Max(0f, jumpArc);
                    }
                    else if (t < 0.14f)
                        bodyPitch = Mathf.Lerp(0f, 18f, SmoothStep01(t / 0.14f));
                    else if (t < 0.48f)
                        bodyPitch = Mathf.Lerp(18f, -168f, SmoothStep01((t - 0.14f) / 0.34f));
                    else if (t < 0.82f)
                        bodyPitch = Mathf.Lerp(-168f, -328f, SmoothStep01((t - 0.48f) / 0.34f));
                    else
                        bodyPitch = Mathf.Lerp(-328f, -360f, SmoothStep01((t - 0.82f) / 0.18f));

                    float airFactor = Mathf.Max(0f, jumpArc);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + jumpHeight, 0f);
                    _bodyRoot.localRotation = Quaternion.Euler(bodyPitch, sideSign * 12f * airFactor, sideSign * 16f * airFactor);
                    _spine.localRotation = Quaternion.Euler(-20f * airFactor, 0f, 0f);

                    float strikePeakHip = IsFirstPersonMode ? -136f : -132f;
                    if (t < 0.46f)
                    {
                        float p = SmoothStep01(t / 0.46f);
                        // 축발이 먼저 하늘로 높게 솟구쳐 공중 가위질(시저스) 추진력 생성!
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -104f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(12f, 18f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 66f, p), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 92f, p), 0f, 0f);
                    }
                    else if (t < 0.74f)
                    {
                        float p = SmoothStep01((t - 0.46f) / 0.28f);
                        // 가위질 반전! 축발은 아래로 채고 주발이 하늘 끝까지 채찍처럼 뻗어 공을 강타!
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-104f, 52f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(18f, 62f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(66f, strikePeakHip, Mathf.Min(1f, p * 1.45f)), 0f, sideSign * 10f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(92f, 2f, Mathf.Min(1f, p * 1.45f)), 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.74f) / 0.26f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(52f, 0f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(62f, 12f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(strikePeakHip, 0f, p), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(16f, 0f, 0f);
                    }

                    _leftShoulder.localRotation = Quaternion.Euler(-82f * airFactor, 0f, 66f * airFactor);
                    _rightShoulder.localRotation = Quaternion.Euler(-82f * airFactor, 0f, -66f * airFactor);
                    break;
                }

                case AnimAction.ScissorsVolley:
                {
                    // 공중 완전 수평 레이아웃 시저스 발리킥!
                    float arc = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 1.24f * _heightScale, 0.14f * arc);
                    _bodyRoot.localRotation = Quaternion.Euler(-26f * arc, -sideSign * 44f * arc, -sideSign * 84f * arc);
                    _spine.localRotation = Quaternion.Euler(-14f * arc, -sideSign * 18f * arc, 0f);

                    float kickSweep = t < 0.44f
                        ? Mathf.Lerp(58f, -108f, SmoothStep01(t / 0.44f))
                        : Mathf.Lerp(-108f, 0f, SmoothStep01((t - 0.44f) / 0.56f));

                    kickHip.localRotation = Quaternion.Euler(kickSweep, -sideSign * 16f * arc, sideSign * 24f * arc);
                    kickKnee.localRotation = Quaternion.Euler(t < 0.36f ? 52f : 4f, 0f, 0f);
                    plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-36f, 48f, SmoothStep01(t)) * arc, 0f, -sideSign * 18f * arc);
                    plantKnee.localRotation = Quaternion.Euler(58f * arc, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-28f * arc, 0f, 78f * arc);
                    _rightShoulder.localRotation = Quaternion.Euler(-28f * arc, 0f, -78f * arc);
                    break;
                }

                case AnimAction.Tackle:
                {
                    if (_isSlideTacklePose)
                    {
                        // [A] 풀 슬라이딩 태클: 잔디에 몸을 완전히 눕혀 측면으로 미끄러지며 앞발 스터드를 길게 뻗는 과격한 모션!
                        float slideCurve = t < 0.18f
                            ? SmoothStep01(t / 0.18f)
                            : (t < 0.78f ? 1f : 1f - SmoothStep01((t - 0.78f) / 0.22f));
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.74f * slideCurve * _heightScale, 0.56f * slideCurve);
                        _bodyRoot.localRotation = Quaternion.Euler(-78f * slideCurve, 22f * slideCurve, -28f * slideCurve);
                        _spine.localRotation = Quaternion.Euler(-18f * slideCurve, -12f * slideCurve, 14f * slideCurve);
                        _head.localRotation = Quaternion.Euler(28f * slideCurve, -10f * slideCurve, 10f * slideCurve);
                        _rightHip.localRotation = Quaternion.Euler(-92f * slideCurve, 0f, -8f * slideCurve);
                        _rightKnee.localRotation = Quaternion.Euler(3f, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(34f * slideCurve, 18f * slideCurve, 20f * slideCurve);
                        _leftKnee.localRotation = Quaternion.Euler(118f * slideCurve, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(44f * slideCurve, 0f, 58f * slideCurve);
                        _leftElbow.localRotation = Quaternion.Euler(-22f * slideCurve, 0f, 0f);
                        _rightShoulder.localRotation = Quaternion.Euler(-42f * slideCurve, 0f, -64f * slideCurve);
                        _rightElbow.localRotation = Quaternion.Euler(-38f * slideCurve, 0f, 0f);
                    }
                    else
                    {
                        // [Space / D] 스탠딩 태클: 절대 눕지 않고 선 자세를 유지한 채 앞발만 빠르고 간결하게 톡 뻗어 공을 빼내는 스텝 포크!
                        float lunge = Mathf.Sin(t * Mathf.PI);
                        float quickSnap = t < 0.45f ? SmoothStep01(t / 0.45f) : 1f - SmoothStep01((t - 0.45f) / 0.55f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.13f * lunge * _heightScale, 0.16f * quickSnap);
                        _bodyRoot.localRotation = Quaternion.Euler(14f * lunge, -14f * quickSnap, 4f * lunge);
                        _spine.localRotation = Quaternion.Euler(10f * lunge, 10f * quickSnap, 0f);
                        _rightHip.localRotation = Quaternion.Euler(-56f * quickSnap, -12f * quickSnap, 8f * quickSnap);
                        _rightKnee.localRotation = Quaternion.Euler(22f * quickSnap, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(20f * lunge, 0f, -4f * lunge);
                        _leftKnee.localRotation = Quaternion.Euler(24f * lunge, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-18f * lunge, 0f, 24f * lunge);
                        _leftElbow.localRotation = Quaternion.Euler(-42f * lunge, 0f, 0f);
                        _rightShoulder.localRotation = Quaternion.Euler(22f * lunge, 0f, -22f * lunge);
                        _rightElbow.localRotation = Quaternion.Euler(-36f * lunge, 0f, 0f);
                    }
                    break;
                }

                case AnimAction.FoulFall:
                {
                    if (t < 0.22f)
                    {
                        float p = SmoothStep01(t / 0.22f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + Mathf.Sin(p * Mathf.PI) * 0.08f * _heightScale, 0.12f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(28f * p, 12f * p, 16f * p);
                        _spine.localRotation = Quaternion.Euler(18f * p, 8f * p, 12f * p);
                        _leftHip.localRotation = Quaternion.Euler(-22f * p, 0f, -8f);
                        _rightHip.localRotation = Quaternion.Euler(28f * p, 0f, 10f);
                        _leftKnee.localRotation = Quaternion.Euler(35f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(48f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-45f * p, 0f, 38f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-60f * p, 0f, -46f * p);
                    }
                    else if (t < 0.48f)
                    {
                        float p = SmoothStep01((t - 0.22f) / 0.26f);
                        _bodyRoot.localPosition = new Vector3(0f, Mathf.Lerp(baseRootY, 0.21f * _heightScale, p), 0.12f + 0.18f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(28f, 76f, p), Mathf.Lerp(12f, 22f, p), Mathf.Lerp(16f, 46f, p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(18f, 12f, p), 10f, 14f);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, -34f, p), 0f, -14f);
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(28f, -14f, p), 0f, 16f);
                        _leftKnee.localRotation = Quaternion.Euler(Mathf.Lerp(35f, 72f, p), 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(Mathf.Lerp(48f, 44f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-65f, 0f, 52f);
                        _rightShoulder.localRotation = Quaternion.Euler(-82f, 0f, -26f);
                    }
                    else if (t < 0.72f)
                    {
                        float p = SmoothStep01((t - 0.48f) / 0.24f);
                        _bodyRoot.localPosition = new Vector3(0f, 0.21f * _heightScale, 0.30f - 0.06f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(76f, 64f, p), Mathf.Lerp(22f, 14f, p), Mathf.Lerp(46f, 32f, p));
                        _spine.localRotation = Quaternion.Euler(14f, 6f, 8f);
                        _leftHip.localRotation = Quaternion.Euler(-42f, 0f, -12f);
                        _rightHip.localRotation = Quaternion.Euler(-18f, 0f, 14f);
                        _leftKnee.localRotation = Quaternion.Euler(78f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(52f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-78f, 0f, 34f);
                        _rightShoulder.localRotation = Quaternion.Euler(-62f, 0f, -20f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.72f) / 0.28f);
                        _bodyRoot.localPosition = new Vector3(0f, Mathf.Lerp(0.21f * _heightScale, baseRootY, p), Mathf.Lerp(0.24f, 0f, p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(64f, 0f, p), Mathf.Lerp(14f, 0f, p), Mathf.Lerp(32f, 0f, p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(24f, 0f, p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-42f, 0f, p), 0f, Mathf.Lerp(-10f, 0f, p));
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(-18f, 0f, p), 0f, Mathf.Lerp(10f, 0f, p));
                        _leftKnee.localRotation = Quaternion.Euler(Mathf.Lerp(78f, 8f, p), 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(Mathf.Lerp(52f, 8f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-72f, 0f, p), 0f, Mathf.Lerp(28f, 4f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-52f, 0f, p), 0f, Mathf.Lerp(-20f, -4f, p));
                    }
                    break;
                }

                case AnimAction.Stumble:
                {
                    float sev = Mathf.Lerp(0.68f, 1.48f, _stumbleSeverity01);
                    float w = Mathf.Sin(t * Mathf.PI);
                    float wobble = Mathf.Sin(t * Mathf.PI * 3f);
                    float lurchZ = (0.08f + 0.14f * _stumbleSeverity01) * w * _heightScale;
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY - (0.09f * sev) * w * _heightScale, lurchZ);
                    _bodyRoot.localRotation = Quaternion.Euler(20f * sev * w, 12f * sev * wobble, 15f * sev * wobble);
                    _spine.localRotation = Quaternion.Euler(16f * sev * w, 6f * wobble, 8f * wobble);
                    _leftHip.localRotation = Quaternion.Euler(-24f * sev * w, 0f, -10f);
                    _rightHip.localRotation = Quaternion.Euler(28f * sev * w, 0f, 10f);
                    _leftKnee.localRotation = Quaternion.Euler(34f * sev * w + 10f, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(30f * sev * w + 10f, 0f, 0f);
                    // ApplyActionPose 논리 외전(왼팔 +Z, 오른팔 -Z -> FinalizeActionArmAntiClipAndLH가 LH로 변환):
                    // 중심을 잃고 양팔을 넓게 휘저으며 휘청임!
                    float flailOut = (46f + 26f * _stumbleSeverity01) * w;
                    _leftShoulder.localRotation = Quaternion.Euler(-38f * sev * w, 0f, flailOut);
                    _rightShoulder.localRotation = Quaternion.Euler(-38f * sev * w, 0f, -flailOut);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-28f * w, 0f, 0f);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-28f * w, 0f, 0f);
                    break;
                }

                case AnimAction.TrapBall:
                {
                    float trapArc = Mathf.Sin(t * Mathf.PI);
                    if (_trapBallHeight >= 0.92f)
                    {
                        // 공중볼 가슴(흉부) 쿠션 트래핑: 상체를 뒤로 젖히며 충격을 흡수하고 양팔로 밸런스 유지
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.09f * trapArc * _heightScale, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(-8f * trapArc, 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(-22f * trapArc, 0f, 0f);
                        _head.localRotation = Quaternion.Euler(-14f * trapArc, 0f, 0f);

                        kickHip.localRotation = Quaternion.Euler(-14f * trapArc, 0f, sideSign * 6f * trapArc);
                        kickKnee.localRotation = Quaternion.Euler(26f * trapArc + 10f, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(12f * trapArc, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(24f * trapArc + 8f, 0f, 0f);

                        _leftShoulder.localRotation = Quaternion.Euler(12f * trapArc, 0f, 34f * trapArc);
                        _rightShoulder.localRotation = Quaternion.Euler(12f * trapArc, 0f, -34f * trapArc);
                    }
                    else if (_trapBallHeight >= 0.48f)
                    {
                        // 허벅지/골반 높이 공중볼 트래핑: 무릎과 허벅지를 들어 올려 공을 부드럽게 낙하 컨트롤
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.05f * trapArc * _heightScale, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(-6f * trapArc, -sideSign * 8f * trapArc, 0f);
                        _spine.localRotation = Quaternion.Euler(-6f * trapArc, 0f, 0f);

                        kickHip.localRotation = Quaternion.Euler(-58f * trapArc, -sideSign * 10f * trapArc, 0f);
                        kickKnee.localRotation = Quaternion.Euler(82f * trapArc + 8f, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(10f * trapArc, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(18f * trapArc + 8f, 0f, 0f);

                        _leftShoulder.localRotation = Quaternion.Euler(-14f * trapArc, 0f, 24f * trapArc);
                        _rightShoulder.localRotation = Quaternion.Euler(-14f * trapArc, 0f, -24f * trapArc);
                    }
                    else
                    {
                        // 낙하하거나 굴러오는 공을 발바닥/인사이드로 부드럽게 완충(Cushion) 트래핑하는 프로 선수 모션!
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.08f * trapArc * _heightScale, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(6f * trapArc, -sideSign * 12f * trapArc, 0f);
                        _spine.localRotation = Quaternion.Euler(8f * trapArc, 0f, 0f);

                        kickHip.localRotation = Quaternion.Euler(-18f * trapArc, -sideSign * 24f * trapArc, 0f);
                        kickKnee.localRotation = Quaternion.Euler(32f * trapArc + 8f, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(8f * trapArc, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(16f * trapArc + 6f, 0f, 0f);

                        _leftShoulder.localRotation = Quaternion.Euler(-12f * trapArc, 0f, 18f * trapArc);
                        _rightShoulder.localRotation = Quaternion.Euler(-12f * trapArc, 0f, -18f * trapArc);
                    }
                    break;
                }

                case AnimAction.Header:
                {
                    // 크로스 낙하 타이밍에 공중으로 솟구치며 이마로 강하게 내리꽂는 점프 파워 헤딩 모션!
                    float jumpArc = Mathf.Sin(t * Mathf.PI);
                    float jumpY = jumpArc * 0.85f * _heightScale;
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + jumpY, 0.18f * jumpArc);

                    float spineSnap;
                    if (t < 0.38f)
                    {
                        float p = t / 0.38f;
                        spineSnap = Mathf.Lerp(0f, -28f, SmoothStep01(p));
                    }
                    else if (t < 0.65f)
                    {
                        float p = (t - 0.38f) / 0.27f;
                        spineSnap = Mathf.Lerp(-28f, 32f, SmoothStep01(p));
                    }
                    else
                    {
                        float p = (t - 0.65f) / 0.35f;
                        spineSnap = Mathf.Lerp(32f, 0f, SmoothStep01(p));
                    }

                    _bodyRoot.localRotation = Quaternion.Euler(spineSnap * 0.75f, 0f, 0f);
                    _spine.localRotation = Quaternion.Euler(spineSnap, 0f, 0f);

                    _leftHip.localRotation = Quaternion.Euler(18f * jumpArc, 0f, -6f);
                    _rightHip.localRotation = Quaternion.Euler(18f * jumpArc, 0f, 6f);
                    _leftKnee.localRotation = Quaternion.Euler(42f * jumpArc, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(42f * jumpArc, 0f, 0f);

                    _leftShoulder.localRotation = Quaternion.Euler(-45f * jumpArc, 0f, 35f * jumpArc);
                    _rightShoulder.localRotation = Quaternion.Euler(-45f * jumpArc, 0f, -35f * jumpArc);
                    break;
                }

                case AnimAction.WallJump:
                {
                    float jump = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + jump * 0.72f * _heightScale, 0f);
                    _bodyRoot.localRotation = Quaternion.identity;
                    _leftShoulder.localRotation = Quaternion.Euler(-15f * jump, 0f, -8f);
                    _rightShoulder.localRotation = Quaternion.Euler(-15f * jump, 0f, 8f);
                    _leftKnee.localRotation = Quaternion.Euler(22f * jump, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(22f * jump, 0f, 0f);
                    break;
                }

                case AnimAction.KeeperDive:
                {
                    float arc = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(_diveDirSign * 0.55f * arc, baseRootY + 0.32f * arc, 0f);
                    _bodyRoot.localRotation = Quaternion.Euler(0f, 0f, -_diveDirSign * 78f * arc);
                    _leftShoulder.localRotation = Quaternion.Euler(-145f * arc, 0f, 20f);
                    _rightShoulder.localRotation = Quaternion.Euler(-145f * arc, 0f, -20f);
                    break;
                }

                case AnimAction.Celebrate:
                {
                    switch (_currentCelebrationStyle)
                    {
                        case SignatureCelebration.MbappeArmsCrossed:
                        {
                            // 킬리안 음바페: 점프 착지 후 양팔을 가슴 앞쪽(충분한 외전·전방 여유 확보 — 흉부 관통 ZERO!)으로 교차하는 '크로스암'!
                            float hop = t < 0.24f ? Mathf.Sin((t / 0.24f) * Mathf.PI) : 0f;
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.26f));
                            float swagger = Mathf.Sin(t * Mathf.PI * 2.5f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY + hop * 0.28f * _heightScale - 0.03f * pose, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(-5f * pose, 10f * swagger * pose, 0f);
                            _spine.localRotation = Quaternion.Euler(-8f * pose, 0f, 3f * swagger);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-6f * pose, -8f * swagger, 5f * pose);
                            _leftShoulder.localRotation = Quaternion.Euler(-74f * pose, 24f * pose, 22f * pose);
                            _rightShoulder.localRotation = Quaternion.Euler(-74f * pose, -24f * pose, -22f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-74f * pose, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-74f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-8f * pose, 0f, -10f * pose);
                            _rightHip.localRotation = Quaternion.Euler(8f * pose, 0f, 10f * pose);
                            _leftKnee.localRotation = Quaternion.Euler(14f * pose, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(14f * pose, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.DembeleSleep:
                        {
                            // 우스만 뎀벨레: 양손을 오른쪽 뺨 바깥쪽으로 깔끔하게 모아 기울이는 '나잇 나잇' 수면 세레머니 (얼굴/흉부 관통 ZERO!)
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.25f));
                            float gentleRock = Mathf.Sin(t * Mathf.PI * 2f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.04f * pose * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(4f * pose, 6f * gentleRock, 8f * pose);
                            _spine.localRotation = Quaternion.Euler(6f * pose, 0f, 10f * pose);
                            if (_head != null) _head.localRotation = Quaternion.Euler(10f * pose, 12f * pose, 24f * pose);
                            _leftShoulder.localRotation = Quaternion.Euler(-96f * pose, 24f * pose, 20f * pose);
                            _rightShoulder.localRotation = Quaternion.Euler(-98f * pose, -10f * pose, -28f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-78f * pose, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-82f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-6f * pose, 0f, -6f);
                            _rightHip.localRotation = Quaternion.Euler(6f * pose, 0f, 6f);
                            _leftKnee.localRotation = Quaternion.Euler(16f * pose, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(16f * pose, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.Yamal304:
                        {
                            // 라민 야말: 가슴 앞 충분한 여유 공간에서 '304' 핸드 사인 리듬 댄스!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.20f));
                            float beat = Mathf.Sin(t * Mathf.PI * 6f);
                            float bounce = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f));
                            _bodyRoot.localPosition = new Vector3(0.06f * beat, baseRootY + bounce * 0.09f * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(4f * pose, 14f * beat, 5f * beat);
                            _spine.localRotation = Quaternion.Euler(6f * pose, -8f * beat, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(4f * bounce, 0f, 6f * beat);
                            _leftShoulder.localRotation = Quaternion.Euler(-84f * pose - 10f * beat, 22f * pose, 24f * pose);
                            _rightShoulder.localRotation = Quaternion.Euler(-84f * pose + 10f * beat, -22f * pose, -24f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-72f * pose, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-72f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-18f * bounce, 0f, -10f);
                            _rightHip.localRotation = Quaternion.Euler(14f * bounce, 0f, 10f);
                            _leftKnee.localRotation = Quaternion.Euler(28f * bounce + 8f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(24f * bounce + 8f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.PalmerCold:
                        {
                            // 콜 파머: 양팔을 몸통 앞쪽 여유 공간에서 교차해 쓱쓱 문지르는 '콜드 파머(Ice Cold)' (팔 관통 ZERO!)
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.22f));
                            float rub = Mathf.Sin(t * Mathf.PI * 10f);
                            float shiver = Mathf.Sin(t * Mathf.PI * 18f);
                            _bodyRoot.localPosition = new Vector3(0.02f * shiver, baseRootY - 0.05f * pose * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(8f * pose, 4f * shiver, 3f * shiver);
                            _spine.localRotation = Quaternion.Euler(10f * pose, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(6f * pose, 6f * rub, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-72f * pose + 10f * rub, 26f * pose, 22f * pose);
                            _rightShoulder.localRotation = Quaternion.Euler(-72f * pose - 10f * rub, -26f * pose, -22f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-76f * pose + 12f * rub, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-76f * pose - 12f * rub, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-6f * pose, 0f, -6f);
                            _rightHip.localRotation = Quaternion.Euler(6f * pose, 0f, 6f);
                            _leftKnee.localRotation = Quaternion.Euler(16f * pose, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(16f * pose, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.PedriGlasses:
                        {
                            // 페드리: 양손을 눈 앞쪽 여유 공간에 동그랗게 들어 좌우를 둘러보는 '안경 세레머니'!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.24f));
                            float lookAround = Mathf.Sin(t * Mathf.PI * 2.5f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.03f * pose * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(2f * pose, 18f * lookAround * pose, 0f);
                            _spine.localRotation = Quaternion.Euler(4f * pose, 8f * lookAround * pose, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-4f * pose, 14f * lookAround * pose, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-116f * pose, 16f * pose, 26f * pose);
                            _rightShoulder.localRotation = Quaternion.Euler(-116f * pose, -16f * pose, -26f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-84f * pose, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-84f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-8f * pose, 0f, -6f);
                            _rightHip.localRotation = Quaternion.Euler(8f * pose, 0f, 6f);
                            _leftKnee.localRotation = Quaternion.Euler(12f * pose, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(12f * pose, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.VanDijkChinStroke:
                        {
                            // 버질 반 다이크: 오른손을 턱 앞쪽에 깔끔하게 대고 당당하게 고개를 드는 '턱 쓰다듬기'!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.26f));
                            float nod = Mathf.Sin(t * Mathf.PI * 3f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(-6f * pose, -10f * pose + 6f * nod, 0f);
                            _spine.localRotation = Quaternion.Euler(-8f * pose, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-14f * pose + 4f * nod, 0f, 0f);
                            _rightShoulder.localRotation = Quaternion.Euler(-104f * pose, -20f * pose, -26f * pose);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-84f * pose, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(12f * pose, 0f, 32f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-60f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(0f, 0f, -10f * pose);
                            _rightHip.localRotation = Quaternion.Euler(0f, 0f, 10f * pose);
                            _leftKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.HakimiPenguin:
                        {
                            // 아슈라프 하키미: 양팔을 지느러미처럼 옆으로 벌리고 좌우로 뒤뚱뒤뚱 걷는 '펭귄 댄스'!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.18f));
                            float waddle = Mathf.Sin(t * Mathf.PI * 8f);
                            float step = Mathf.Abs(Mathf.Cos(t * Mathf.PI * 8f));
                            _bodyRoot.localPosition = new Vector3(0.08f * waddle, baseRootY + step * 0.05f * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(4f * pose, 12f * waddle, 16f * waddle);
                            _spine.localRotation = Quaternion.Euler(4f * pose, 0f, 8f * waddle);
                            _leftShoulder.localRotation = Quaternion.Euler(6f * pose, 0f, 38f * pose + 10f * waddle);
                            _rightShoulder.localRotation = Quaternion.Euler(6f * pose, 0f, -38f * pose + 10f * waddle);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(22f * waddle, 0f, -10f);
                            _rightHip.localRotation = Quaternion.Euler(-22f * waddle, 0f, 10f);
                            _leftKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -waddle) * 28f + 10f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, waddle) * 28f + 10f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.R9FingerWag:
                        {
                            // 호나우두(R9): 오른팔을 들고 검지를 좌우로 흔들며 환하게 달리는 전설의 '핑거 왜그' 세레머니!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.22f));
                            float wag = Mathf.Sin(t * Mathf.PI * 12f);
                            float jog = Mathf.Sin(t * Mathf.PI * 6f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY + Mathf.Abs(jog) * 0.08f * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(6f * pose, 12f * pose + 6f * wag, 0f);
                            _spine.localRotation = Quaternion.Euler(4f * pose, 8f * pose, 0f);
                            _rightShoulder.localRotation = Quaternion.Euler(-118f * pose, -18f * pose + 24f * wag, -28f * pose);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-26f * pose, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(22f * jog, 0f, 44f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-38f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(26f * jog, 0f, -6f);
                            _rightHip.localRotation = Quaternion.Euler(-26f * jog, 0f, 6f);
                            _leftKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -jog) * 34f + 10f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, jog) * 34f + 10f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.MessiSkyPoint:
                        {
                            // 리오넬 메시: 고개를 하늘로 들고 양손 검지를 하늘 높이 가리키는 영원한 시그니처!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.28f));
                            float step = Mathf.Sin(t * Mathf.PI * 3f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY + Mathf.Abs(step) * 0.03f * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(-8f * pose, 0f, 0f);
                            _spine.localRotation = Quaternion.Euler(-14f * pose, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-28f * pose, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-168f * pose, 0f, 16f * pose);
                            _rightShoulder.localRotation = Quaternion.Euler(-168f * pose, 0f, -16f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-8f * pose, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-8f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(14f * step, 0f, -5f);
                            _rightHip.localRotation = Quaternion.Euler(-14f * step, 0f, 5f);
                            _leftKnee.localRotation = Quaternion.Euler(14f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(14f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.MaradonaCameraRoar:
                        {
                            // 디에고 마라도나: 1994 월드컵 카메라를 향해 상체를 숙이고 두 주먹 쥐며 야성적으로 포효!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.22f));
                            float roarShake = Mathf.Sin(t * Mathf.PI * 16f);
                            _bodyRoot.localPosition = new Vector3(0.03f * roarShake, baseRootY - 0.10f * pose * _heightScale, 0.16f * pose);
                            _bodyRoot.localRotation = Quaternion.Euler(22f * pose, 5f * roarShake, 4f * roarShake);
                            _spine.localRotation = Quaternion.Euler(16f * pose, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-22f * pose, 0f, 6f * roarShake);
                            _leftShoulder.localRotation = Quaternion.Euler(-66f * pose + 12f * roarShake, 0f, 44f * pose);
                            _rightShoulder.localRotation = Quaternion.Euler(-66f * pose - 12f * roarShake, 0f, -44f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-96f * pose, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-96f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-24f * pose, 0f, -12f * pose);
                            _rightHip.localRotation = Quaternion.Euler(22f * pose, 0f, 12f * pose);
                            _leftKnee.localRotation = Quaternion.Euler(38f * pose, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(34f * pose, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.PeleFistJump:
                        {
                            // 펠레: 1970 멕시코 월드컵 오른주먹 하늘 펀치 수직 점프 세레머니!!
                            float jumpPhase = Mathf.Repeat(t * 1.45f, 1f);
                            float jump = Mathf.Sin(jumpPhase * Mathf.PI);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY + jump * 0.78f * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(-10f * jump, 14f * jump, 0f);
                            _spine.localRotation = Quaternion.Euler(-10f * jump, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-16f * jump, 0f, 0f);
                            _rightShoulder.localRotation = Quaternion.Euler(-172f * Mathf.Clamp01(jump * 1.35f + 0.25f), 0f, -14f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(28f * jump, 0f, 48f * jump);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-52f * jump, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-48f * jump, 0f, -8f);
                            _rightHip.localRotation = Quaternion.Euler(-38f * jump, 0f, 8f);
                            _leftKnee.localRotation = Quaternion.Euler(84f * jump, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(76f * jump, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.XaviKissBadge:
                        {
                            // 사비 에르난데스: 가슴 엠블럼을 두 손으로 가리키고 키스한 뒤 관중에게 박수 환호!
                            if (t < 0.55f)
                            {
                                float p = SmoothStep01(t / 0.30f);
                                _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.04f * p * _heightScale, 0f);
                                _bodyRoot.localRotation = Quaternion.Euler(10f * p, 0f, 0f);
                                _spine.localRotation = Quaternion.Euler(12f * p, 0f, 0f);
                                if (_head != null) _head.localRotation = Quaternion.Euler(24f * p, -8f * p, 0f);
                                _leftShoulder.localRotation = Quaternion.Euler(-76f * p, 22f * p, 24f * p);
                                _rightShoulder.localRotation = Quaternion.Euler(-76f * p, -22f * p, -24f * p);
                                if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-78f * p, 0f, 0f);
                                if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-78f * p, 0f, 0f);
                            }
                            else
                            {
                                float p = SmoothStep01((t - 0.55f) / 0.25f);
                                float clap = Mathf.Sin(t * Mathf.PI * 14f);
                                _bodyRoot.localPosition = new Vector3(0f, baseRootY, 0f);
                                _bodyRoot.localRotation = Quaternion.Euler(-6f * p, 0f, 0f);
                                _spine.localRotation = Quaternion.Euler(-6f * p, 0f, 0f);
                                if (_head != null) _head.localRotation = Quaternion.Euler(-10f * p, 0f, 0f);
                                _leftShoulder.localRotation = Quaternion.Euler(-122f * p, 16f * clap, 28f * p);
                                _rightShoulder.localRotation = Quaternion.Euler(-122f * p, -16f * clap, -28f * p);
                                if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-48f * p, 0f, 0f);
                                if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-48f * p, 0f, 0f);
                            }
                            _leftHip.localRotation = Quaternion.Euler(0f, 0f, -6f);
                            _rightHip.localRotation = Quaternion.Euler(0f, 0f, 6f);
                            _leftKnee.localRotation = Quaternion.Euler(10f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(10f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.KaiserSalute:
                        {
                            // 프란츠 베켄바우어: 카이저(황제)의 품격 있는 오른팔 높이 들기 & 가슴 펴기 경례!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.26f));
                            float wave = Mathf.Sin(t * Mathf.PI * 3f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(-6f * pose, 12f * wave * pose, 0f);
                            _spine.localRotation = Quaternion.Euler(-8f * pose, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-10f * pose, 8f * wave * pose, 0f);
                            _rightShoulder.localRotation = Quaternion.Euler(-154f * pose, 0f, -24f * pose + 8f * wave);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-14f * pose, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(14f * pose, 0f, 24f * pose);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-38f * pose, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(0f, 0f, -8f * pose);
                            _rightHip.localRotation = Quaternion.Euler(0f, 0f, 8f * pose);
                            _leftKnee.localRotation = Quaternion.Euler(6f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(6f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.CafuSambaDance:
                        {
                            // 카푸: 경쾌한 브라질 삼바 숄더 셰이크 댄스!
                            float beat = Mathf.Sin(t * Mathf.PI * 10f);
                            float bounce = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 5f));
                            _bodyRoot.localPosition = new Vector3(0.08f * beat, baseRootY + bounce * 0.12f * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(4f, 18f * beat, 8f * beat);
                            _spine.localRotation = Quaternion.Euler(6f, -14f * beat, 10f * beat);
                            _leftShoulder.localRotation = Quaternion.Euler(-76f + 26f * beat, 0f, 52f + 16f * beat);
                            _rightShoulder.localRotation = Quaternion.Euler(-76f - 26f * beat, 0f, -52f + 16f * beat);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-68f, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-68f, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(24f * beat, 0f, -10f);
                            _rightHip.localRotation = Quaternion.Euler(-24f * beat, 0f, 10f);
                            _leftKnee.localRotation = Quaternion.Euler(34f * bounce + 8f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(34f * (1f - bounce) + 8f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.BackflipJump:
                        {
                            // 누누 멘데스: 공중 360도 백플립 텀블링 착지 세레머니!!
                            if (t < 0.62f)
                            {
                                float p = SmoothStep01(t / 0.62f);
                                float jump = Mathf.Sin(p * Mathf.PI);
                                _bodyRoot.localPosition = new Vector3(0f, baseRootY + jump * 1.28f * _heightScale, 0f);
                                _bodyRoot.localRotation = Quaternion.Euler(-360f * p, 0f, 0f);
                                _spine.localRotation = Quaternion.Euler(14f * jump, 0f, 0f);
                                _leftHip.localRotation = Quaternion.Euler(-72f * jump, 0f, -6f);
                                _rightHip.localRotation = Quaternion.Euler(-72f * jump, 0f, 6f);
                                _leftKnee.localRotation = Quaternion.Euler(108f * jump, 0f, 0f);
                                _rightKnee.localRotation = Quaternion.Euler(108f * jump, 0f, 0f);
                                _leftShoulder.localRotation = Quaternion.Euler(-56f * jump, 0f, 34f * jump);
                                _rightShoulder.localRotation = Quaternion.Euler(-56f * jump, 0f, -34f * jump);
                            }
                            else
                            {
                                float p = SmoothStep01((t - 0.62f) / 0.38f);
                                _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.08f * (1f - p) * _heightScale, 0f);
                                _bodyRoot.localRotation = Quaternion.Euler(-6f * p, 0f, 0f);
                                _spine.localRotation = Quaternion.Euler(-8f * p, 0f, 0f);
                                _leftShoulder.localRotation = Quaternion.Euler(-138f * p, 0f, 44f * p);
                                _rightShoulder.localRotation = Quaternion.Euler(-138f * p, 0f, -44f * p);
                                _leftHip.localRotation = Quaternion.Euler(0f, 0f, -10f);
                                _rightHip.localRotation = Quaternion.Euler(0f, 0f, 10f);
                                _leftKnee.localRotation = Quaternion.Euler(16f * (1f - p) + 6f, 0f, 0f);
                                _rightKnee.localRotation = Quaternion.Euler(16f * (1f - p) + 6f, 0f, 0f);
                            }
                            break;
                        }
                        case SignatureCelebration.FistPumpRoar:
                        {
                            // 마테우스 / 돈나룸마 / 레프 야신: 힘찬 양팔 어퍼컷 주먹 포효!
                            float pump = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f));
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY + pump * 0.16f * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(-10f * pump, 0f, 0f);
                            _spine.localRotation = Quaternion.Euler(-12f * pump, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-18f * pump, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-50f - 95f * pump, 0f, 36f + 16f * pump);
                            _rightShoulder.localRotation = Quaternion.Euler(-50f - 95f * pump, 0f, -36f - 16f * pump);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-92f + 34f * pump, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-92f + 34f * pump, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-12f * pump, 0f, -10f);
                            _rightHip.localRotation = Quaternion.Euler(12f * pump, 0f, 10f);
                            _leftKnee.localRotation = Quaternion.Euler(22f * pump + 6f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(22f * pump + 6f, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.SonCamera:
                        {
                            float poseIn = SmoothStep01(Mathf.Clamp01(t / 0.25f));
                            float sway = Mathf.Sin(t * Mathf.PI * 2f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.04f * poseIn * _heightScale, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(4f * poseIn, 8f * sway, 0f);
                            _spine.localRotation = Quaternion.Euler(6f * poseIn, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-4f * poseIn, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-104f * poseIn, 18f * poseIn, 24f * poseIn);
                            _rightShoulder.localRotation = Quaternion.Euler(-104f * poseIn, -18f * poseIn, -24f * poseIn);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-78f * poseIn, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-78f * poseIn, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-10f * poseIn, 0f, -6f);
                            _rightHip.localRotation = Quaternion.Euler(10f * poseIn, 0f, 6f);
                            _leftKnee.localRotation = Quaternion.Euler(14f * poseIn, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(14f * poseIn, 0f, 0f);
                            break;
                        }
                        case SignatureCelebration.RonaldoSiu:
                        {
                            // 크리스티아누 호날두: 압축 도약(0~0.14) -> 공중 도약 + 180도 반회전(0.14~0.48) -> 카메라 정면을 향해 양팔 쫙 펼치는 전설의 '호우(SIUUU)!!'
                            if (t < 0.14f)
                            {
                                float p = SmoothStep01(t / 0.14f);
                                _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.10f * p * _heightScale, 0f);
                                _bodyRoot.localRotation = Quaternion.Euler(10f * p, 180f, 0f);
                                _spine.localRotation = Quaternion.Euler(12f * p, 0f, 0f);
                                _leftShoulder.localRotation = Quaternion.Euler(26f * p, 0f, 14f * p);
                                _rightShoulder.localRotation = Quaternion.Euler(26f * p, 0f, -14f * p);
                                if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-38f * p, 0f, 0f);
                                if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-38f * p, 0f, 0f);
                                _leftHip.localRotation = Quaternion.Euler(-22f * p, 0f, -4f);
                                _rightHip.localRotation = Quaternion.Euler(-22f * p, 0f, 4f);
                                _leftKnee.localRotation = Quaternion.Euler(42f * p, 0f, 0f);
                                _rightKnee.localRotation = Quaternion.Euler(42f * p, 0f, 0f);
                            }
                            else if (t < 0.48f)
                            {
                                float p = SmoothStep01((t - 0.14f) / 0.34f);
                                float jump = Mathf.Sin(p * Mathf.PI);
                                _bodyRoot.localPosition = new Vector3(0f, baseRootY + jump * 0.90f * _heightScale, 0f);
                                _bodyRoot.localRotation = Quaternion.Euler(-6f * jump, Mathf.Lerp(180f, 360f, p), 0f);
                                _spine.localRotation = Quaternion.Euler(-10f * jump, 0f, 0f);
                                _leftShoulder.localRotation = Quaternion.Euler(-72f * jump, 20f * jump, 24f * jump);
                                _rightShoulder.localRotation = Quaternion.Euler(-72f * jump, -20f * jump, -24f * jump);
                                if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-66f * jump, 0f, 0f);
                                if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-66f * jump, 0f, 0f);
                                _leftHip.localRotation = Quaternion.Euler(-26f * jump, 0f, -6f);
                                _rightHip.localRotation = Quaternion.Euler(-16f * jump, 0f, 6f);
                                _leftKnee.localRotation = Quaternion.Euler(54f * jump, 0f, 0f);
                                _rightKnee.localRotation = Quaternion.Euler(44f * jump, 0f, 0f);
                            }
                            else
                            {
                                float hold = SmoothStep01(Mathf.Clamp01((t - 0.48f) / 0.14f));
                                _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.11f * hold * _heightScale, 0f);
                                _bodyRoot.localRotation = Quaternion.Euler(-6f * hold, 0f, 0f);
                                _spine.localRotation = Quaternion.Euler(-16f * hold, 0f, 0f);
                                if (_head != null) _head.localRotation = Quaternion.Euler(-14f * hold, 0f, 0f);
                                _leftShoulder.localRotation = Quaternion.Euler(28f * hold, 0f, 52f * hold);
                                _rightShoulder.localRotation = Quaternion.Euler(28f * hold, 0f, -52f * hold);
                                if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                                if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                                _leftHip.localRotation = Quaternion.Euler(-14f * hold, 0f, -20f * hold);
                                _rightHip.localRotation = Quaternion.Euler(-14f * hold, 0f, 20f * hold);
                                _leftKnee.localRotation = Quaternion.Euler(26f * hold, 0f, 0f);
                                _rightKnee.localRotation = Quaternion.Euler(26f * hold, 0f, 0f);
                            }
                            break;
                        }
                        case SignatureCelebration.KneeSlide:
                        {
                            float slide = t < 0.25f ? SmoothStep01(t / 0.25f) : (t > 0.80f ? 1f - SmoothStep01((t - 0.80f) / 0.20f) : 1f);
                            _bodyRoot.localPosition = new Vector3(0f, Mathf.Lerp(baseRootY, 0.50f * _heightScale, slide), 0.16f * slide);
                            _bodyRoot.localRotation = Quaternion.Euler(-16f * slide, 0f, 0f);
                            _spine.localRotation = Quaternion.Euler(-14f * slide, 0f, 0f);
                            _leftHip.localRotation = Quaternion.Euler(-22f * slide, 0f, -10f);
                            _rightHip.localRotation = Quaternion.Euler(-22f * slide, 0f, 10f);
                            _leftKnee.localRotation = Quaternion.Euler(96f * slide, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(96f * slide, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-24f * slide, 0f, 78f * slide);
                            _rightShoulder.localRotation = Quaternion.Euler(-24f * slide, 0f, -78f * slide);
                            break;
                        }
                        default:
                        {
                            // 주드 벨링엄: 두 팔을 수평으로 활짝 펼치고 당당히 관중을 응시하는 '벨링엄 스탠드'!
                            float pose = SmoothStep01(Mathf.Clamp01(t / 0.26f));
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY, 0f);
                            _bodyRoot.localRotation = Quaternion.Euler(-8f * pose, 0f, 0f);
                            _spine.localRotation = Quaternion.Euler(-12f * pose, 0f, 0f);
                            if (_head != null) _head.localRotation = Quaternion.Euler(-10f * pose, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-10f * pose, 0f, 92f * pose);
                            _rightShoulder.localRotation = Quaternion.Euler(-10f * pose, 0f, -92f * pose);
                            _leftHip.localRotation = Quaternion.Euler(0f, 0f, -12f * pose);
                            _rightHip.localRotation = Quaternion.Euler(0f, 0f, 12f * pose);
                            _leftKnee.localRotation = Quaternion.Euler(6f, 0f, 0f);
                            _rightKnee.localRotation = Quaternion.Euler(6f, 0f, 0f);
                            break;
                        }
                    }
                    break;
                }

                case AnimAction.BlitzDash:
                {
                    // 초저자세 전광석화 번개 돌진 모션!
                    float surge = Mathf.Sin(t * Mathf.PI);
                    float phase = t * Mathf.PI * 6.0f;
                    float stride = Mathf.Sin(phase);
                    float lift = Mathf.Abs(Mathf.Cos(phase));
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.22f * surge * _heightScale + lift * 0.06f * _heightScale, 0.18f * surge);
                    _bodyRoot.localRotation = Quaternion.Euler(32f * surge, 6f * stride, 0f);
                    _spine.localRotation = Quaternion.Euler(18f * surge, -8f * stride, 0f);
                    _leftHip.localRotation = Quaternion.Euler(62f * stride, 0f, -4f);
                    _rightHip.localRotation = Quaternion.Euler(-62f * stride, 0f, 4f);
                    _leftKnee.localRotation = Quaternion.Euler(Mathf.Clamp(-44f * stride + 28f, 6f, 84f), 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(Mathf.Clamp(44f * stride + 28f, 6f, 84f), 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(38f * surge - 26f * stride, 0f, 24f * surge);
                    _rightShoulder.localRotation = Quaternion.Euler(38f * surge + 26f * stride, 0f, -24f * surge);
                    break;
                }

                case AnimAction.ShoulderBarge:
                {
                    // FIFA / EA FC 묵직한 3단계 파워 어깨 바디체크 + 팔 밀어내기 모션!
                    // 1) 압축 예비동작(0~0.24) -> 2) 폭발적 어깨 들이받기 + 근접 팔 밀치기(0.24~0.66) -> 3) 무게중심 회수(0.66~1.00)
                    float dir = _diveDirSign; // +1 오른쪽 상대를 밀침, -1 왼쪽 상대를 밀침
                    float windup = t < 0.24f ? SmoothStep01(t / 0.24f) : 0f;
                    float slam = t < 0.24f
                        ? 0f
                        : (t < 0.66f ? Mathf.Sin(((t - 0.24f) / 0.42f) * Mathf.PI) : 0f);
                    float follow = t >= 0.66f ? (1f - SmoothStep01((t - 0.66f) / 0.34f)) : 0f;
                    float surge = t < 0.24f
                        ? -0.28f * windup
                        : (t < 0.66f ? Mathf.Lerp(0.15f, 1.0f, SmoothStep01((t - 0.24f) / 0.22f)) * (0.72f + 0.28f * slam) : follow * 0.72f);

                    float dipY = (0.12f * windup + 0.19f * Mathf.Abs(surge)) * _heightScale;
                    _bodyRoot.localPosition = new Vector3(
                        dir * 0.28f * surge * _heightScale,
                        baseRootY - dipY,
                        (0.20f * Mathf.Max(0f, surge) - 0.06f * windup) * _heightScale);

                    _bodyRoot.localRotation = Quaternion.Euler(
                        18f * Mathf.Max(0f, surge) + 10f * windup,
                        -dir * (34f * surge),
                        -dir * (30f * surge));
                    _spine.localRotation = Quaternion.Euler(
                        16f * Mathf.Max(0f, surge) + 8f * windup,
                        -dir * (24f * surge),
                        -dir * (12f * surge));
                    if (_head != null)
                        _head.localRotation = Quaternion.Euler(-10f * Mathf.Abs(surge), dir * 24f * Mathf.Max(0f, surge), 0f);

                    // 넓게 디디며 힘껏 밀어내는 하체 드라이브
                    float driveLeg = Mathf.Max(0f, surge);
                    _leftHip.localRotation = Quaternion.Euler(-28f * driveLeg - 12f * windup, -8f, -15f * driveLeg);
                    _rightHip.localRotation = Quaternion.Euler(24f * driveLeg - 12f * windup, 8f, 15f * driveLeg);
                    _leftKnee.localRotation = Quaternion.Euler(42f * driveLeg + 24f * windup + 8f, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(38f * driveLeg + 24f * windup + 8f, 0f, 0f);

                    // ApplyActionPose 논리 외전(왼팔 +Z, 오른팔 -Z -> FinalizeActionArmAntiClipAndLH가 LH 변환):
                    // 상대 쪽 팔은 전완근을 세워 강하게 밀어붙이고, 반대쪽 팔은 반동으로 뒤·옆으로 젖혀 토크 생성!
                    bool pushingRight = dir >= 0f;
                    float pushArmPitch = -56f * driveLeg - 16f * windup;
                    float pushArmOut = 64f * driveLeg + 22f * windup;
                    float pushElbow = -46f * driveLeg - 30f * windup;

                    float counterArmPitch = 24f * driveLeg - 10f * windup;
                    float counterArmOut = 42f * driveLeg + 16f * windup;
                    float counterElbow = -62f * driveLeg - 20f * windup;

                    if (pushingRight)
                    {
                        _rightShoulder.localRotation = Quaternion.Euler(pushArmPitch, 0f, -pushArmOut);
                        _leftShoulder.localRotation = Quaternion.Euler(counterArmPitch, 0f, counterArmOut);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(pushElbow, 0f, 0f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(counterElbow, 0f, 0f);
                    }
                    else
                    {
                        _leftShoulder.localRotation = Quaternion.Euler(pushArmPitch, 0f, pushArmOut);
                        _rightShoulder.localRotation = Quaternion.Euler(counterArmPitch, 0f, -counterArmOut);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(pushElbow, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(counterElbow, 0f, 0f);
                    }
                    break;
                }

                case AnimAction.FireTornado:
                {
                    // 썬더일레븐 고엔지 시그니처 '파이어 토네이도' 궁극 모션:
                    // 1) 화염 점화 압축(0~0.14) -> 2) 공중 도약 + 3회전(1080°) 화염 회오리 스핀(0.14~0.72) -> 3) 공중 화염 발리 강타(0.72~0.88) -> 4) 히어로 착지(0.88~1.00)!
                    // 주의: 클로즈업 카메라 상단 밖으로 벗어나거나 54본 리깅 모델이 역전 피벗으로 튀지 않도록 최적 높이(1.48m)와 역동적 타격 각도 유지!
                    float heightArc;
                    if (t < 0.14f)
                        heightArc = -Mathf.Sin((t / 0.14f) * Mathf.PI) * 0.08f;
                    else if (t < 0.28f)
                        heightArc = SmoothStep01((t - 0.14f) / 0.14f);
                    else if (t < 0.84f)
                        heightArc = 1.0f + Mathf.Sin(((t - 0.28f) / 0.56f) * Mathf.PI) * 0.14f;
                    else
                        heightArc = 1.0f - SmoothStep01((t - 0.84f) / 0.16f);

                    float jumpY = heightArc * 1.48f * _heightScale;
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + jumpY, 0f);
                    SetChargingFootAura(t >= 0.12f && t <= 0.90f, _animKickFoot);

                    if (t < 0.14f)
                    {
                        // 불꽃 기 모으기 압축 크라우치!
                        float p = SmoothStep01(t / 0.14f);
                        _bodyRoot.localRotation = Quaternion.Euler(20f * p, -sideSign * 35f * p, 0f);
                        _spine.localRotation = Quaternion.Euler(14f * p, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-38f * p, 0f, -8f * p);
                        plantKnee.localRotation = Quaternion.Euler(72f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(-24f * p, 0f, 8f * p);
                        kickKnee.localRotation = Quaternion.Euler(68f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-68f * p, 28f * p, -16f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-68f * p, -28f * p, 16f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-85f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-85f * p, 0f, 0f);
                    }
                    else if (t < 0.72f)
                    {
                        // 공중 1080도(3회전) 초고속 화염 토네이도 코르크스크류 스핀!!
                        float p = (t - 0.14f) / 0.58f;
                        float spinYaw = sideSign * (-35f + Mathf.Pow(p, 1.12f) * 1115f);
                        float leanPitch = Mathf.Lerp(-8f, -24f, p);
                        float leanRoll = sideSign * Mathf.Lerp(10f, 20f, p);

                        _bodyRoot.localRotation = Quaternion.Euler(leanPitch, spinYaw, leanRoll);
                        _spine.localRotation = Quaternion.Euler(-14f, 0f, 0f);

                        plantHip.localRotation = Quaternion.Euler(-66f, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(102f, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(26f, 72f, p), 0f, sideSign * 16f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(62f, 94f, p), 0f, 0f);

                        // 양팔을 불꽃 날개처럼 활짝 펼쳤다가 타격 직전 응축!
                        float wingFlare = Mathf.Lerp(78f, 48f, p);
                        _leftShoulder.localRotation = Quaternion.Euler(-34f, 0f, wingFlare);
                        _rightShoulder.localRotation = Quaternion.Euler(-34f, 0f, -wingFlare);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                    }
                    else if (t < 0.88f)
                    {
                        // 정점 공중 화염 회오리 오버헤드 강타!! (리깅 모델 전신이 화면 중앙에 선명하게 유지되는 역동적 각도)
                        float p = SmoothStep01((t - 0.72f) / 0.16f);
                        float targetStrikePitch = _skinnedMixamoRig != null ? -54f : -78f;
                        float targetStrikeRoll = _skinnedMixamoRig != null ? -32f : -48f;
                        float strikePitch = Mathf.Lerp(-24f, targetStrikePitch, p);
                        float strikeRoll = sideSign * Mathf.Lerp(20f, targetStrikeRoll, p);
                        float alignYaw = sideSign * 1080f;

                        _bodyRoot.localRotation = Quaternion.Euler(strikePitch, alignYaw, strikeRoll);
                        _spine.localRotation = Quaternion.Euler(-18f, 0f, 0f);

                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-66f, 38f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(102f, 48f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(72f, -118f, p), 0f, sideSign * 18f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(94f, 4f, p), 0f, 0f);

                        _leftShoulder.localRotation = Quaternion.Euler(-68f, 0f, 76f);
                        _rightShoulder.localRotation = Quaternion.Euler(-68f, 0f, -76f);
                    }
                    else
                    {
                        // 공중 회전 복귀 & 안정적인 히어로 착지!
                        float p = SmoothStep01((t - 0.88f) / 0.12f);
                        float startPitch = _skinnedMixamoRig != null ? -54f : -78f;
                        float startRoll = _skinnedMixamoRig != null ? -32f : -48f;
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(startPitch, 0f, p), sideSign * 1080f, sideSign * Mathf.Lerp(startRoll, 0f, p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-18f, 6f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(38f, 0f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(48f, 14f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(-118f, 0f, p), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(4f, 14f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-68f, 0f, p), 0f, Mathf.Lerp(76f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-68f, 0f, p), 0f, Mathf.Lerp(-76f, -10f, p));
                    }
                    break;
                }

                case AnimAction.CloneStrike:
                {
                    // 분신 슛 전용 강타 모션: 리깅 3D 호날두 3명이 또렷하게 보이도록 깔끔한 점프 하프발리 강타!
                    float laneTwist = _diveDirSign != 0f ? _diveDirSign : sideSign;
                    if (_skinnedMixamoRig != null)
                    {
                        if (t < 0.30f)
                        {
                            float p = SmoothStep01(t / 0.30f);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.08f * p * _heightScale, 0.08f * p);
                            _bodyRoot.localRotation = Quaternion.Euler(12f * p, -laneTwist * 20f * p, -laneTwist * 8f * p);
                            _spine.localRotation = Quaternion.Euler(10f * p, -laneTwist * 12f * p, 0f);
                            plantHip.localRotation = Quaternion.Euler(-22f * p, 0f, 0f);
                            plantKnee.localRotation = Quaternion.Euler(36f * p, 0f, 0f);
                            kickHip.localRotation = Quaternion.Euler(64f * p, 0f, 0f);
                            kickKnee.localRotation = Quaternion.Euler(86f * p, 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-28f * p, 0f, 34f * p);
                            _rightShoulder.localRotation = Quaternion.Euler(24f * p, 0f, -34f * p);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-48f * p, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-48f * p, 0f, 0f);
                        }
                        else if (t < 0.74f)
                        {
                            float p = SmoothStep01((t - 0.30f) / 0.44f);
                            float arc = Mathf.Sin(p * Mathf.PI);
                            _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 0.42f * _heightScale, 0.18f * arc);
                            _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(12f, -18f, p), Mathf.Lerp(-laneTwist * 20f, laneTwist * 28f, p), -laneTwist * 24f * arc);
                            _spine.localRotation = Quaternion.Euler(-10f * arc, laneTwist * 18f * p, 0f);
                            plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, 24f, p), 0f, 0f);
                            plantKnee.localRotation = Quaternion.Euler(32f * arc + 8f, 0f, 0f);
                            kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(64f, -94f, Mathf.Min(1f, p * 1.35f)), 0f, 0f);
                            kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(86f, 6f, Mathf.Min(1f, p * 1.35f)), 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(-38f * arc, 0f, 52f * arc);
                            _rightShoulder.localRotation = Quaternion.Euler(22f * arc, 0f, -52f * arc);
                            if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-28f * arc, 0f, 0f);
                            if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-28f * arc, 0f, 0f);
                        }
                        else
                        {
                            float p = SmoothStep01((t - 0.74f) / 0.26f);
                            _bodyRoot.localPosition = new Vector3(0f, Mathf.Lerp(baseRootY - 0.04f * _heightScale, baseRootY, p), Mathf.Lerp(0.10f, 0f, p));
                            _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 0f, p), Mathf.Lerp(laneTwist * 24f, 0f, p), 0f);
                            _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-6f, 2f, p), 0f, 0f);
                            plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 0f, p), 0f, 0f);
                            plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(20f, 8f, p), 0f, 0f);
                            kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(-44f, 0f, p), 0f, 0f);
                            kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(12f, 8f, p), 0f, 0f);
                            _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-20f, 0f, p), 0f, Mathf.Lerp(28f, 8f, p));
                            _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(12f, 0f, p), 0f, Mathf.Lerp(-28f, -8f, p));
                        }
                        break;
                    }

                    // 1) 초저자세 분신 질주 압축(0~0.26) -> 2) 공중 도약 + 회전 플라잉 발리 강타(0.26~0.76) -> 3) 착지(0.76~1.00)
                    if (t < 0.26f)
                    {
                        float p = SmoothStep01(t / 0.26f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.22f * p * _heightScale, 0.12f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(34f * p, -laneTwist * 24f * p, -laneTwist * 12f * p);
                        _spine.localRotation = Quaternion.Euler(18f * p, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-48f * p, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(78f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(54f * p, 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(86f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(46f * p, 0f, 34f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(46f * p, 0f, -34f * p);
                    }
                    else if (t < 0.76f)
                    {
                        float p = SmoothStep01((t - 0.26f) / 0.50f);
                        float arc = Mathf.Sin(p * Mathf.PI);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 0.96f * _heightScale, 0.26f * arc);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(34f, -36f, p), Mathf.Lerp(-laneTwist * 24f, laneTwist * 340f, p), -laneTwist * 58f * arc);
                        _spine.localRotation = Quaternion.Euler(-16f * arc, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-48f, 44f, p), 0f, -laneTwist * 14f * arc);
                        plantKnee.localRotation = Quaternion.Euler(68f * arc, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(54f, -112f, Mathf.Min(1f, p * 1.45f)), -laneTwist * 18f * arc, laneTwist * 18f * arc);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(86f, 4f, Mathf.Min(1f, p * 1.45f)), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-52f * arc, 0f, 72f * arc);
                        _rightShoulder.localRotation = Quaternion.Euler(-52f * arc, 0f, -72f * arc);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.76f) / 0.24f);
                        _bodyRoot.localPosition = new Vector3(0f, Mathf.Lerp(baseRootY - 0.08f * _heightScale, baseRootY, p), Mathf.Lerp(0.18f, 0f, p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-24f, 0f, p), Mathf.Lerp(laneTwist * 340f, laneTwist * 360f, p), 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-10f, 4f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(26f, 0f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(34f, 8f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(-68f, 0f, p), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(12f, 8f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-32f, 0f, p), 0f, Mathf.Lerp(42f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-32f, 0f, p), 0f, Mathf.Lerp(-42f, -10f, p));
                    }
                    break;
                }

                case AnimAction.GodHand:
                {
                    // 썬더일레븐 엔도 마모루(강수호) '갓 핸드' 시그니처 골키퍼 포즈 (여유롭고 웅장한 박자):
                    // 1) 황금 오라 기 모으기(0~0.24) -> 2) 오른손 손바닥 전방 전개 & 슈팅 완벽 저지(0.24~0.82) -> 3) 공을 두 손으로 품에 끌어안아 포구(0.82~1.00)
                    if (t < 0.24f)
                    {
                        float p = SmoothStep01(t / 0.24f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.12f * p * _heightScale, -0.10f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(8f * p, -28f * p, 0f);
                        _spine.localRotation = Quaternion.Euler(6f * p, -18f * p, 0f);
                        _rightShoulder.localRotation = Quaternion.Euler(-146f * p, 12f * p, -18f * p);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-40f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-35f * p, 0f, 28f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-72f * p, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-22f * p, 0f, -12f * p);
                        _rightHip.localRotation = Quaternion.Euler(18f * p, 0f, 12f * p);
                        _leftKnee.localRotation = Quaternion.Euler(36f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(34f * p, 0f, 0f);
                    }
                    else if (t < 0.82f)
                    {
                        float p = SmoothStep01(Mathf.Clamp01((t - 0.24f) / 0.16f));
                        float brace = Mathf.Sin(((t - 0.24f) / 0.58f) * Mathf.PI);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.10f * _heightScale, Mathf.Lerp(-0.10f, 0.24f, p) - 0.08f * brace);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(8f, 14f, p) - 6f * brace, Mathf.Lerp(-28f, 22f, p), -6f * p);
                        _spine.localRotation = Quaternion.Euler(10f, Mathf.Lerp(-18f, 16f, p), 0f);
                        // 오른팔 정면 완전 신전 (갓 핸드 손바닥 전방 전개!)
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-146f, -94f, p), Mathf.Lerp(12f, -8f, p), Mathf.Lerp(-18f, -4f, p));
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-40f, -4f, p), 0f, 0f);
                        // 왼팔 후방 균형
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-35f, 38f, p), 0f, 44f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-48f, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-26f, 0f, -14f);
                        _rightHip.localRotation = Quaternion.Euler(24f, 0f, 14f);
                        _leftKnee.localRotation = Quaternion.Euler(42f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(28f, 0f, 0f);
                    }
                    else
                    {
                        // 양손으로 공을 품에 끌어안아 완벽하게 캐치하는 마무리 동작!
                        float p = SmoothStep01((t - 0.82f) / 0.18f);
                        _bodyRoot.localPosition = new Vector3(0f, Mathf.Lerp(baseRootY - 0.10f * _heightScale, baseRootY, p), Mathf.Lerp(0.24f, 0f, p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 4f, p), Mathf.Lerp(22f, 0f, p), Mathf.Lerp(-6f, 0f, p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(10f, 6f, p), Mathf.Lerp(16f, 0f, p), 0f);
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-94f, -58f, p), Mathf.Lerp(-8f, -22f, p), Mathf.Lerp(-4f, 14f, p));
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-4f, -66f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(38f, -58f, p), Mathf.Lerp(0f, 22f, p), Mathf.Lerp(44f, -14f, p));
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-48f, -66f, p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-26f, 0f, p), 0f, -3f);
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(24f, 0f, p), 0f, 3f);
                        _leftKnee.localRotation = Quaternion.Euler(Mathf.Lerp(42f, 6f, p), 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(Mathf.Lerp(28f, 6f, p), 0f, 0f);
                    }
                    break;
                }

                case AnimAction.KeeperThrow:
                {
                    float swing = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY, 0.10f * swing);
                    _bodyRoot.localRotation = Quaternion.Euler(10f * swing, Mathf.Lerp(-24f, 26f, t), 0f);
                    _spine.localRotation = Quaternion.Euler(8f * swing, Mathf.Lerp(-16f, 20f, t), 0f);
                    _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-165f, -35f, SmoothStep01(t)), 0f, -14f);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-36f, -8f, t), 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-42f, 22f, t), 0f, 24f);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-35f, 0f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(-18f * swing, 0f, -4f);
                    _rightHip.localRotation = Quaternion.Euler(16f * swing, 0f, 4f);
                    _leftKnee.localRotation = Quaternion.Euler(22f * swing, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(18f * swing, 0f, 0f);
                    break;
                }

                case AnimAction.ThrowInThrow:
                {
                    // FIFA Law 15 자연스러운 양손 오버헤드 스로인 투척 모션 (정식 Unity LH AngleAxis — 짐벌 꼬임 원천 제거!)
                    // 0.00~0.32: 상체를 살짝 뒤로 젖히며 공을 머리 뒤로 부드럽게 와인드업
                    // 0.32~0.64: 허리와 양팔을 머리 위로 매끄럽게 전방 스윙하며 투척 릴리즈
                    // 0.64~1.00: 자연스러운 팔로우스루 및 원위치 복귀
                    float shX, shOutZ, elX, spineX, rootX, headX, rootZ, lHipX, rHipX, lKneeX, rKneeX;
                    if (t < 0.32f)
                    {
                        float p = SmoothStep01(t / 0.32f);
                        rootZ = Mathf.Lerp(0f, -0.05f, p);
                        rootX = Mathf.Lerp(-3f, -8f, p);
                        spineX = Mathf.Lerp(-10f, -20f, p);
                        headX = Mathf.Lerp(8f, 16f, p);
                        shX = Mathf.Lerp(-152f, -172f, p);
                        shOutZ = Mathf.Lerp(18f, 20f, p);
                        elX = Mathf.Lerp(-64f, -78f, p);
                        lHipX = Mathf.Lerp(-10f, -15f, p);
                        rHipX = Mathf.Lerp(12f, 16f, p);
                        lKneeX = Mathf.Lerp(16f, 22f, p);
                        rKneeX = Mathf.Lerp(14f, 20f, p);
                    }
                    else if (t < 0.64f)
                    {
                        float p = SmoothStep01((t - 0.32f) / 0.32f);
                        rootZ = Mathf.Lerp(-0.05f, 0.12f, p);
                        rootX = Mathf.Lerp(-8f, 10f, p);
                        spineX = Mathf.Lerp(-20f, 16f, p);
                        headX = Mathf.Lerp(16f, -10f, p);
                        shX = Mathf.Lerp(-172f, -76f, p);
                        shOutZ = Mathf.Lerp(20f, 14f, p);
                        elX = Mathf.Lerp(-78f, -14f, p);
                        lHipX = Mathf.Lerp(-15f, 10f, p);
                        rHipX = Mathf.Lerp(16f, -12f, p);
                        lKneeX = Mathf.Lerp(22f, 16f, p);
                        rKneeX = Mathf.Lerp(20f, 18f, p);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.64f) / 0.36f);
                        rootZ = Mathf.Lerp(0.12f, 0.02f, p);
                        rootX = Mathf.Lerp(10f, 2f, p);
                        spineX = Mathf.Lerp(16f, 4f, p);
                        headX = Mathf.Lerp(-10f, 0f, p);
                        shX = Mathf.Lerp(-76f, -22f, p);
                        shOutZ = Mathf.Lerp(14f, 11f, p);
                        elX = Mathf.Lerp(-14f, -20f, p);
                        lHipX = Mathf.Lerp(10f, 0f, p);
                        rHipX = Mathf.Lerp(-12f, 0f, p);
                        lKneeX = Mathf.Lerp(16f, 8f, p);
                        rKneeX = Mathf.Lerp(18f, 8f, p);
                    }

                    _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.02f + 0.02f * Mathf.Sin(t * Mathf.PI), rootZ);
                    _bodyRoot.localRotation = Quaternion.Euler(rootX, 0f, 0f);
                    _spine.localRotation = Quaternion.Euler(spineX, 0f, 0f);
                    if (_head != null) _head.localRotation = Quaternion.Euler(headX, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.AngleAxis(shX, Vector3.right) * Quaternion.AngleAxis(-shOutZ, Vector3.forward);
                    _rightShoulder.localRotation = Quaternion.AngleAxis(shX, Vector3.right) * Quaternion.AngleAxis(shOutZ, Vector3.forward);
                    Quaternion elRot = Quaternion.AngleAxis(elX, Vector3.right);
                    if (_leftElbow != null) _leftElbow.localRotation = elRot;
                    if (_rightElbow != null) _rightElbow.localRotation = elRot;
                    _leftHip.localRotation = Quaternion.Euler(lHipX, 0f, -4f);
                    _rightHip.localRotation = Quaternion.Euler(rHipX, 0f, 4f);
                    _leftKnee.localRotation = Quaternion.Euler(lKneeX, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(rKneeX, 0f, 0f);
                    break;
                }

                case AnimAction.HissatsuSignature:
                {
                    ApplyHissatsuSignaturePose(_activeHissatsuAnim, t, baseRootY, kickHip, kickKnee, plantHip, plantKnee, sideSign);
                    break;
                }

                case AnimAction.HissatsuHitReact:
                {
                    ApplyHissatsuHitReactionPose(_activeHitReaction, t, baseRootY);
                    break;
                }

                case AnimAction.RefereeProtest:
                {
                    // 억울한 판정에 심판에게 격렬히 항의하는 3단계 컷씬 리액션!
                    // 1) 양팔을 넓게 펼치며 "아니 왜요?!" 억울함 호소 + 고개 절레절레 (0.00~0.38)
                    // 2) 오른손으로 반칙 지점·공 가리키며 격앙된 제스처 & 상체 전진 (0.38~0.72)
                    // 3) 어이없다는 듯 양손을 머리에 감싸쥐었다가 손바닥 펼치며 탄식 (0.72~1.00)
                    float stepBounce = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 5f)) * 0.032f;
                    if (t < 0.38f)
                    {
                        float p = SmoothStep01(t / 0.38f);
                        float shake = Mathf.Sin(t * 28f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + stepBounce, 0.08f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(10f * p, shake * 7f, 0f);
                        _spine.localRotation = Quaternion.Euler(8f * p, shake * 8f, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-6f, shake * 22f, shake * 6f);
                        _leftHip.localRotation = Quaternion.Euler(-12f * p, 0f, -8f * p);
                        _rightHip.localRotation = Quaternion.Euler(10f * p, 0f, 8f * p);
                        _leftKnee.localRotation = Quaternion.Euler(18f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(16f * p, 0f, 0f);
                        // 양팔을 좌우로 활짝 펼쳐 억울함 폭발 ("공 건드렸다고요!!")
                        float wave = Mathf.Sin(t * 20f) * 14f;
                        _leftShoulder.localRotation = Quaternion.Euler(-52f * p + wave * 0.4f, 0f, 74f * p + wave);
                        _rightShoulder.localRotation = Quaternion.Euler(-52f * p - wave * 0.4f, 0f, -74f * p - wave);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-48f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-48f * p, 0f, 0f);
                    }
                    else if (t < 0.72f)
                    {
                        float p = SmoothStep01((t - 0.38f) / 0.34f);
                        float jab = Mathf.Sin((t - 0.38f) * 26f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + stepBounce, 0.14f);
                        _bodyRoot.localRotation = Quaternion.Euler(14f, -12f + jab * 8f, 0f);
                        _spine.localRotation = Quaternion.Euler(12f, -10f + jab * 6f, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-8f, jab * 14f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-18f, 0f, -10f);
                        _rightHip.localRotation = Quaternion.Euler(16f, 0f, 10f);
                        _leftKnee.localRotation = Quaternion.Euler(26f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(20f, 0f, 0f);
                        // 오른팔은 심판/공 쪽을 향해 강조 제스처, 왼팔은 넓게 흔들며 항변!
                        _rightShoulder.localRotation = Quaternion.Euler(-86f + jab * 18f, 0f, -24f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-22f - Mathf.Abs(jab) * 20f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-42f - jab * 14f, 0f, 68f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-58f, 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.72f) / 0.28f);
                        float sigh = Mathf.Sin(p * Mathf.PI);
                        float headShake = Mathf.Sin(t * 18f) * 18f * (1f - p * 0.6f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY, Mathf.Lerp(0.14f, -0.06f, p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(14f, -6f, sigh) * (1f - p * 0.5f), 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(12f, -8f, sigh) * (1f - p * 0.5f), 0f, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-14f * sigh, headShake, 0f);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-18f, 0f, p), 0f, -6f);
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(16f, 0f, p), 0f, 6f);
                        _leftKnee.localRotation = Quaternion.Euler(12f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(12f, 0f, 0f);
                        // 어이없다는 듯 양손을 머리에 감싸쥐며 고개를 젖혔다가 힘없이 내림!
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-138f, -12f, p), 0f, Mathf.Lerp(42f, 14f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-138f, -12f, p), 0f, Mathf.Lerp(-42f, -14f, p));
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-90f, -22f, p), 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-90f, -22f, p), 0f, 0f);
                    }
                    break;
                }

                case AnimAction.GoalDisappointed:
                {
                    // 오프사이드 득점 취소 시 골 넣은 선수의 3단계 리얼 실망 리액션!
                    // 1) 충격·당황 (0.00~0.30): 세레머니 도중 딱 멈추고 양손으로 머리를 감싸쥐며 부심 쪽을 바라봄
                    // 2) 깊은 실망·좌절 (0.30~0.74): 어깨가 축 처지며 상체를 숙이고 양손을 허리/무릎 쪽에 얹은 채 고개를 절레절레 흔듦
                    // 3) 한숨·체념 (0.74~1.00): 깊은 한숨과 함께 팔을 힘없이 늘어뜨리고 고개 숙인 채 천천히 일어섬
                    if (t < 0.30f)
                    {
                        float p = SmoothStep01(t / 0.30f);
                        float shockRecoil = Mathf.Sin(p * Mathf.PI) * 0.04f;
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.04f * p, -shockRecoil);
                        _bodyRoot.localRotation = Quaternion.Euler(-6f * p, -10f * p, 0f);
                        _spine.localRotation = Quaternion.Euler(-4f * p, -8f * p, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-12f * p, -20f * p, 5f * p);
                        _leftHip.localRotation = Quaternion.Euler(-10f * p, 0f, -7f * p);
                        _rightHip.localRotation = Quaternion.Euler(6f * p, 0f, 7f * p);
                        _leftKnee.localRotation = Quaternion.Euler(18f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(14f * p, 0f, 0f);
                        // 양손이 머리 위로 확 올라가 머리를 감싸쥠!
                        _leftShoulder.localRotation = Quaternion.Euler(-146f * p, 0f, 44f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-146f * p, 0f, -44f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-102f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-102f * p, 0f, 0f);
                    }
                    else if (t < 0.74f)
                    {
                        float p = SmoothStep01((t - 0.30f) / 0.44f);
                        float slowShake = Mathf.Sin((t - 0.30f) * 14f) * 20f * (1f - p * 0.25f);
                        float slumpDrop = Mathf.Lerp(0.04f, 0.14f, p) * _heightScale;
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - slumpDrop, 0.05f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-6f, 18f, p), Mathf.Lerp(-10f, 0f, p), 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-4f, 22f, p), slowShake * 0.22f, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 26f, p), slowShake, -4f * p);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-10f, -24f, p), 0f, -9f);
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(6f, -22f, p), 0f, 9f);
                        _leftKnee.localRotation = Quaternion.Euler(Mathf.Lerp(18f, 34f, p), 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 32f, p), 0f, 0f);
                        // 양손이 머리에서 힘없이 내려와 허리/무릎 쪽으로 떨어지며 좌절!
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-146f, -34f, p), 0f, Mathf.Lerp(44f, 26f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-146f, -34f, p), 0f, Mathf.Lerp(-44f, -26f, p));
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-102f, -32f, p), 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-102f, -32f, p), 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.74f) / 0.26f);
                        float sigh = Mathf.Sin(p * Mathf.PI);
                        float slumpDrop = Mathf.Lerp(0.14f, 0.03f, p) * _heightScale;
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - slumpDrop, Mathf.Lerp(0.05f, 0f, p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(18f, 6f, p) - sigh * 4f, 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(22f, 10f, p) - sigh * 5f, 0f, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(Mathf.Lerp(26f, 16f, p) - sigh * 6f, Mathf.Sin(t * 10f) * 6f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-24f, -4f, p), 0f, -6f);
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, -4f, p), 0f, 6f);
                        _leftKnee.localRotation = Quaternion.Euler(Mathf.Lerp(34f, 10f, p), 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(Mathf.Lerp(32f, 10f, p), 0f, 0f);
                        // 팔을 양옆으로 축 늘어뜨린 체념 포즈
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-34f, 4f, p), 0f, Mathf.Lerp(26f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-34f, 4f, p), 0f, Mathf.Lerp(-26f, -10f, p));
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-32f, -12f, p), 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-32f, -12f, p), 0f, 0f);
                    }
                    break;
                }
            }
        }

        private void ApplyHissatsuHitReactionPose(HissatsuHitReactionType reaction, float t, float baseRootY)
        {
            switch (reaction)
            {
                case HissatsuHitReactionType.IceFrozenStatue:
                {
                    // 절대영도 빙결: 양팔 벌린 채 깜짝 놀란 자세로 얼음 블록 안에 완전히 굳어 덜덜 떨림!
                    float shiver = Mathf.Sin(t * 75f) * 3.5f;
                    _bodyRoot.localPosition = new Vector3(Mathf.Sin(t * 65f) * 0.025f, baseRootY - 0.06f * _heightScale, 0f);
                    _bodyRoot.localRotation = Quaternion.Euler(-10f + shiver * 0.3f, shiver, 0f);
                    _spine.localRotation = Quaternion.Euler(-12f, 0f, shiver * 0.4f);
                    if (_head != null) _head.localRotation = Quaternion.Euler(-16f, shiver * 0.8f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(-18f, 0f, -14f);
                    _rightHip.localRotation = Quaternion.Euler(14f, 0f, 14f);
                    _leftKnee.localRotation = Quaternion.Euler(32f, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(26f, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-62f, 0f, 74f);
                    _rightShoulder.localRotation = Quaternion.Euler(-62f, 0f, -74f);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-52f, 0f, 0f);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-52f, 0f, 0f);
                    break;
                }

                case HissatsuHitReactionType.ElectroShock:
                {
                    // 고압 감전 경련(0~0.58) -> 힘없이 잔디 위로 풀썩 쓰러짐(0.58~0.85) -> 겨우 일어남(0.85~1.00)
                    if (t < 0.58f)
                    {
                        float jitter = Mathf.Sin(t * 140f);
                        float jitter2 = Mathf.Cos(t * 115f);
                        _bodyRoot.localPosition = new Vector3(jitter * 0.06f, baseRootY + Mathf.Abs(jitter2) * 0.14f * _heightScale, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(-22f + jitter * 12f, jitter2 * 18f, jitter * 14f);
                        _spine.localRotation = Quaternion.Euler(-24f + jitter2 * 10f, 0f, jitter * 12f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-28f, jitter * 22f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-28f + jitter * 18f, 0f, -16f);
                        _rightHip.localRotation = Quaternion.Euler(-28f - jitter * 18f, 0f, 16f);
                        _leftKnee.localRotation = Quaternion.Euler(54f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(54f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-76f + jitter * 25f, 0f, 82f);
                        _rightShoulder.localRotation = Quaternion.Euler(-76f - jitter * 25f, 0f, -82f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-64f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-64f, 0f, 0f);
                    }
                    else if (t < 0.86f)
                    {
                        float p = SmoothStep01((t - 0.58f) / 0.18f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.62f * p * _heightScale, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-16f, -78f, p), 0f, 14f * p);
                        _spine.localRotation = Quaternion.Euler(14f * p, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(22f * p, 0f, -18f * p);
                        _rightHip.localRotation = Quaternion.Euler(-16f * p, 0f, 22f * p);
                        _leftKnee.localRotation = Quaternion.Euler(48f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(36f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-28f * p, 0f, 76f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-28f * p, 0f, -76f * p);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.86f) / 0.14f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.62f * (1f - p) * _heightScale, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-78f, 0f, p), 0f, Mathf.Lerp(14f, 0f, p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 4f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(76f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-76f, -10f, p));
                    }
                    break;
                }

                case HissatsuHitReactionType.TimeFreezePause:
                {
                    // 헤븐즈 타임 정지: 당황한 자세로 완전히 정지!
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.04f * _heightScale, 0f);
                    _bodyRoot.localRotation = Quaternion.Euler(10f, -14f, 6f);
                    _spine.localRotation = Quaternion.Euler(8f, -10f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(-26f, 0f, -6f);
                    _rightHip.localRotation = Quaternion.Euler(22f, 0f, 6f);
                    _leftKnee.localRotation = Quaternion.Euler(44f, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(28f, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-38f, 0f, 42f);
                    _rightShoulder.localRotation = Quaternion.Euler(22f, 0f, -38f);
                    break;
                }

                case HissatsuHitReactionType.CycloneBlown:
                {
                    // 태풍/천공 돌풍에 공중으로 붕 떠서 720° 빙글빙글 돌며 밀려남!
                    float lift = Mathf.Sin(Mathf.Clamp01(t / 0.78f) * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + lift * 1.10f * _heightScale, 0f);
                    _bodyRoot.localRotation = Quaternion.Euler(-28f * lift, t * 720f, 34f * lift);
                    _spine.localRotation = Quaternion.Euler(-18f * lift, 0f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(-52f * lift, 0f, -24f * lift);
                    _rightHip.localRotation = Quaternion.Euler(36f * lift, 0f, 24f * lift);
                    _leftKnee.localRotation = Quaternion.Euler(78f * lift, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(64f * lift, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-118f * lift, 0f, 84f * lift + 10f);
                    _rightShoulder.localRotation = Quaternion.Euler(-118f * lift, 0f, -84f * lift - 10f);
                    break;
                }

                default: // WallSlamKnockdown & FlameBlast
                {
                    // 거대 방벽·화산 폭발에 정면으로 막혀 공중으로 날아가며 뒤로 완전히 나동그라짐(0~0.38) -> 잔디 위 넉다운(0.38~0.80) -> 일어나기(0.80~1.00)!
                    bool isFlame = reaction == HissatsuHitReactionType.FlameBlast;
                    if (t < 0.38f)
                    {
                        float p = SmoothStep01(t / 0.38f);
                        float arc = Mathf.Sin(p * Mathf.PI);
                        float spinYaw = isFlame ? p * 360f : p * 42f;
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 0.82f * _heightScale - p * 0.66f * _heightScale, -0.25f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, -86f, p), spinYaw, 18f * p);
                        _spine.localRotation = Quaternion.Euler(-24f * (1f - p * 0.5f), 0f, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-30f * (1f - p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-48f * arc - 14f, 0f, -26f * p);
                        _rightHip.localRotation = Quaternion.Euler(-34f * arc + 18f, 0f, 26f * p);
                        _leftKnee.localRotation = Quaternion.Euler(62f * arc + 24f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(46f * arc + 18f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-122f * arc - 24f, 0f, 88f);
                        _rightShoulder.localRotation = Quaternion.Euler(-122f * arc - 24f, 0f, -88f);
                    }
                    else if (t < 0.80f)
                    {
                        // 잔디 위에 대자로 뻗어 꼼짝 못함!
                        float groan = Mathf.Sin((t - 0.38f) * 26f) * 4f;
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.68f * _heightScale, -0.25f);
                        _bodyRoot.localRotation = Quaternion.Euler(-86f + groan, isFlame ? 360f : 42f, 18f);
                        _spine.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-14f, 0f, -28f);
                        _rightHip.localRotation = Quaternion.Euler(16f, 0f, 28f);
                        _leftKnee.localRotation = Quaternion.Euler(28f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(22f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-28f, 0f, 84f);
                        _rightShoulder.localRotation = Quaternion.Euler(-28f, 0f, -84f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.80f) / 0.20f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.68f * (1f - p) * _heightScale, -0.25f * (1f - p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-86f, 0f, p), isFlame ? 360f : Mathf.Lerp(42f, 0f, p), Mathf.Lerp(18f, 0f, p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 4f, p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-14f, 0f, p), 0f, Mathf.Lerp(-28f, -3f, p));
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(16f, 0f, p), 0f, Mathf.Lerp(28f, 3f, p));
                        _leftKnee.localRotation = Quaternion.Euler(Mathf.Lerp(28f, 8f, p), 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(Mathf.Lerp(22f, 8f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-28f, 0f, p), 0f, Mathf.Lerp(84f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-28f, 0f, p), 0f, Mathf.Lerp(-84f, -10f, p));
                    }
                    break;
                }
            }
        }

        private void ApplyHissatsuSignaturePose(
            PlayerHissatsuType skill,
            float t,
            float baseRootY,
            Transform kickHip,
            Transform kickKnee,
            Transform plantHip,
            Transform plantKnee,
            float sideSign)
        {
            switch (skill)
            {
                // ── 1) 메시 '갓 노우즈': 천사 강림 공중 부양(양팔 날개 전개) -> 신성 회전 -> 공중 황금 발리 채찍 강타!
                case PlayerHissatsuType.GodKnows:
                {
                    float lift = t < 0.25f ? SmoothStep01(t / 0.25f)
                        : (t < 0.84f ? 1.0f + Mathf.Sin(((t - 0.25f) / 0.59f) * Mathf.PI) * 0.16f
                        : 1.0f - SmoothStep01((t - 0.84f) / 0.16f));
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + lift * 1.65f * _heightScale, 0f);

                    if (t < 0.56f)
                    {
                        float p = SmoothStep01(t / 0.56f);
                        float wingBreath = Mathf.Sin(p * Mathf.PI * 2f) * 10f;
                        _bodyRoot.localRotation = Quaternion.Euler(-16f * p, sideSign * p * 360f, 0f);
                        _spine.localRotation = Quaternion.Euler(-18f * p, 0f, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-22f * p, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-22f * p, 0f, -8f * p);
                        plantKnee.localRotation = Quaternion.Euler(46f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(52f * p, 0f, sideSign * 14f * p);
                        kickKnee.localRotation = Quaternion.Euler(84f * p, 0f, 0f);
                        // 양팔을 대천사 날개처럼 우아하게 수평~상방 전개!
                        _leftShoulder.localRotation = Quaternion.Euler(-24f * p, 0f, 88f * p + wingBreath);
                        _rightShoulder.localRotation = Quaternion.Euler(-24f * p, 0f, -88f * p - wingBreath);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-14f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-14f * p, 0f, 0f);
                    }
                    else if (t < 0.84f)
                    {
                        float p = SmoothStep01((t - 0.56f) / 0.28f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-16f, -38f, p), sideSign * (360f + 36f * p), -sideSign * 26f * p);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-18f, 12f, p), sideSign * 26f * p, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, 34f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(46f, 38f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(52f, -118f, Mathf.Min(1f, p * 1.45f)), 0f, sideSign * 12f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(84f, 4f, Mathf.Min(1f, p * 1.45f)), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-48f, 0f, 92f);
                        _rightShoulder.localRotation = Quaternion.Euler(-48f, 0f, -92f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.84f) / 0.16f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-38f, 0f, p), sideSign * 360f, Mathf.Lerp(-sideSign * 26f, 0f, p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(12f, 4f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(-118f, 0f, p), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(4f, 12f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(34f, 0f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(38f, 12f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-48f, 0f, p), 0f, Mathf.Lerp(92f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-48f, 0f, p), 0f, Mathf.Lerp(-92f, -10f, p));
                    }
                    break;
                }

                // ── 2) 펠레 '천공 떨어뜨리기': 우주 공중 도약 + 360° 백플립 공중제비 + 유성 낙하 오버헤드 강타!
                case PlayerHissatsuType.TenkuuOtoshi:
                {
                    float lift = t < 0.22f ? SmoothStep01(t / 0.22f)
                        : (t < 0.86f ? 1.0f + Mathf.Sin(((t - 0.22f) / 0.64f) * Mathf.PI) * 0.20f
                        : 1.0f - SmoothStep01((t - 0.86f) / 0.14f));
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + lift * 1.92f * _heightScale, 0f);

                    if (t < 0.58f)
                    {
                        float p = SmoothStep01(t / 0.58f);
                        // 공중에서 별빛을 모으며 우아한 360° 백플립 공중제비!
                        float flipPitch = _skinnedMixamoRig != null ? -p * 180f : -p * 360f;
                        _bodyRoot.localRotation = Quaternion.Euler(flipPitch, sideSign * p * 180f, 0f);
                        _spine.localRotation = Quaternion.Euler(-20f * Mathf.Sin(p * Mathf.PI), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-62f * Mathf.Sin(p * Mathf.PI), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(96f * Mathf.Sin(p * Mathf.PI), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(44f * p, 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(92f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-148f * p, 0f, 38f);
                        _rightShoulder.localRotation = Quaternion.Euler(-148f * p, 0f, -38f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                    }
                    else if (t < 0.86f)
                    {
                        float p = SmoothStep01((t - 0.58f) / 0.28f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-44f, 18f, p), sideSign * Mathf.Lerp(180f, 360f, p), -sideSign * 30f * (1f - p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-16f, 22f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-42f, 32f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(70f, 22f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(44f, -124f, Mathf.Min(1f, p * 1.45f)), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(92f, 4f, Mathf.Min(1f, p * 1.45f)), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-148f, -36f, p), 0f, 78f);
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-148f, -36f, p), 0f, -78f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.86f) / 0.14f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(18f, 0f, p), sideSign * 360f, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(22f, 4f, p), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(-124f, 0f, p), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(4f, 12f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(32f, 0f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(22f, 12f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-36f, 0f, p), 0f, Mathf.Lerp(78f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-36f, 0f, p), 0f, Mathf.Lerp(-78f, -10f, p));
                    }
                    break;
                }

                // ── 3) 콜 파머 '이터널 블리자드': 콜드 크로스암 응축 -> 초고속 720° 피겨 스케이팅 빙결 스핀 -> 면도날 왼발 빙결 강타!
                case PlayerHissatsuType.EternalBlizzard:
                {
                    float lift = t < 0.22f ? -Mathf.Sin((t / 0.22f) * Mathf.PI) * 0.14f
                        : (t < 0.78f ? Mathf.Sin(((t - 0.22f) / 0.56f) * Mathf.PI) * 0.85f : 0f);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + lift * _heightScale, 0f);

                    if (t < 0.22f)
                    {
                        float p = SmoothStep01(t / 0.22f);
                        _bodyRoot.localRotation = Quaternion.Euler(18f * p, -sideSign * 30f * p, 0f);
                        _spine.localRotation = Quaternion.Euler(14f * p, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-34f * p, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(62f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(-22f * p, 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(58f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-66f * p, 24f * p, 18f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-66f * p, -24f * p, -18f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-82f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-82f * p, 0f, 0f);
                    }
                    else if (t < 0.64f)
                    {
                        // 720° 초고속 아이스 피루엣 빙결 스핀!
                        float p = (t - 0.22f) / 0.42f;
                        _bodyRoot.localRotation = Quaternion.Euler(-12f, sideSign * (-30f + p * 750f), sideSign * 14f);
                        _spine.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(34f, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, 76f, p), 0f, sideSign * 26f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(58f, 92f, p), 0f, 0f);
                        float spread = Mathf.Lerp(24f, 82f, p);
                        _leftShoulder.localRotation = Quaternion.Euler(-32f, 0f, spread);
                        _rightShoulder.localRotation = Quaternion.Euler(-32f, 0f, -spread);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-28f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-28f, 0f, 0f);
                    }
                    else
                    {
                        // 몸을 크게 젖히며 면도날 빙결 발리 강타!
                        float p = SmoothStep01((t - 0.64f) / 0.36f);
                        float strike = Mathf.Sin(Mathf.Clamp01(p * 1.4f) * Mathf.PI * 0.5f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, -26f, strike) * (1f - p * 0.6f), sideSign * 720f, -sideSign * 36f * (1f - p * 0.65f));
                        _spine.localRotation = Quaternion.Euler(-14f * (1f - p), sideSign * 32f * (1f - p * 0.5f), 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-24f, 18f, strike) * (1f - p * 0.5f), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(26f, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(76f, -114f, Mathf.Min(1f, p * 1.9f)) * (1f - Mathf.Max(0f, p - 0.65f) * 2.4f), 0f, sideSign * 14f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(92f, 4f, Mathf.Min(1f, p * 1.9f)), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-42f * (1f - p * 0.7f), 0f, Mathf.Lerp(82f, 14f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(-42f * (1f - p * 0.7f), 0f, Mathf.Lerp(-82f, -14f, p));
                    }
                    break;
                }

                // ── 4A) 호나우두 R9 '폭열 스톰': 대지 밟고 양주먹 하늘 향해 화염 마신 소환 -> 수직 도약 등 아치 메테오 해머 강타!
                case PlayerHissatsuType.BakunetsuStorm:
                {
                    float lift = t < 0.30f ? -Mathf.Sin((t / 0.30f) * Mathf.PI) * 0.18f
                        : (t < 0.84f ? Mathf.Sin(((t - 0.30f) / 0.54f) * Mathf.PI) * 1.42f : 0f);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + lift * _heightScale, 0.22f * Mathf.Sin(t * Mathf.PI));

                    if (t < 0.30f)
                    {
                        // 양주먹을 하늘로 치켜들며 화염 마신 소환 포효!
                        float p = SmoothStep01(t / 0.30f);
                        _bodyRoot.localRotation = Quaternion.Euler(-16f * p, 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(-22f * p, 0f, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-26f * p, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-34f * p, 0f, -20f * p);
                        _rightHip.localRotation = Quaternion.Euler(-34f * p, 0f, 20f * p);
                        _leftKnee.localRotation = Quaternion.Euler(64f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(64f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-158f * p, 0f, 42f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-158f * p, 0f, -42f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-32f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-32f * p, 0f, 0f);
                    }
                    else if (t < 0.62f)
                    {
                        // 수직 폭염 도약 + 몸을 활처럼 뒤로 크게 젖혀 화염 에너지 최대 축적!
                        float p = SmoothStep01((t - 0.30f) / 0.32f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-16f, -42f, p), -sideSign * 22f * p, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, -28f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-52f * p, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(86f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(96f * p, 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(108f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-158f, 44f, p), 0f, 68f);
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-158f, 44f, p), 0f, -68f);
                    }
                    else
                    {
                        // 공중 메테오 해머 발리 내리찍기 강타!
                        float p = SmoothStep01((t - 0.62f) / 0.38f);
                        float snap = Mathf.Min(1f, p * 2.1f);
                        float rec = Mathf.Max(0f, (p - 0.62f) / 0.38f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-42f, 26f, snap) * (1f - rec), sideSign * 26f * (1f - rec), 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-28f, 28f, snap) * (1f - rec), sideSign * 24f * (1f - rec), 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(96f, -126f, snap) * (1f - rec * 0.85f), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(108f, 4f, snap), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-52f, 28f, snap) * (1f - rec), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(26f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(44f, -68f, snap) * (1f - rec), 0f, Mathf.Lerp(68f, 14f, rec));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(44f, -68f, snap) * (1f - rec), 0f, Mathf.Lerp(-68f, -14f, rec));
                    }
                    break;
                }

                // ── 4B) 마테우스 '타이거 드라이브': 초저자세 지면 긁는 맹수 호랑이 도약 런지 -> 초고속 수평 허리 비틀기 캐논 강타!
                case PlayerHissatsuType.TigerDrive:
                {
                    if (t < 0.34f)
                    {
                        // 지면에 바짝 엎드린 맹수 호랑이 사냥 자세(초저자세 크라우치 + 양손 발톱 뒤로 젖힘)
                        float p = SmoothStep01(t / 0.34f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.32f * p * _heightScale, -0.14f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(42f * p, -sideSign * 52f * p, -sideSign * 14f * p);
                        _spine.localRotation = Quaternion.Euler(26f * p, -sideSign * 24f * p, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(-32f * p, sideSign * 44f * p, 0f);
                        plantHip.localRotation = Quaternion.Euler(-58f * p, 0f, -16f * p);
                        plantKnee.localRotation = Quaternion.Euler(92f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(78f * p, 0f, sideSign * 18f * p);
                        kickKnee.localRotation = Quaternion.Euler(96f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(64f * p, 0f, 54f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(64f * p, 0f, -54f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-72f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-72f * p, 0f, 0f);
                    }
                    else if (t < 0.72f)
                    {
                        // 폭발적인 전방 호랑이 런지 스텝 + 수평 토크 100% 직선 캐논 슛!
                        float p = SmoothStep01((t - 0.34f) / 0.38f);
                        float snap = Mathf.Min(1f, p * 1.75f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - Mathf.Lerp(0.32f, 0.08f, snap) * _heightScale, Mathf.Lerp(-0.14f, 0.42f, snap));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(42f, -14f, snap), sideSign * Mathf.Lerp(-52f, 48f, snap), -sideSign * 28f * snap);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(26f, -12f, snap), sideSign * Mathf.Lerp(-24f, 38f, snap), 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-58f, -18f, snap), 0f, -10f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(92f, 34f, snap), 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(78f, -112f, snap), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(96f, 4f, snap), 0f, 0f);
                        // 양팔을 호랑이 포효처럼 양옆·앞으로 찢어발기듯 전개!
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(64f, -44f, snap), 0f, 88f);
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(64f, -44f, snap), 0f, -88f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.72f) / 0.28f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.08f * (1f - p) * _heightScale, 0.42f * (1f - p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-14f, 0f, p), sideSign * Mathf.Lerp(48f, 0f, p), -sideSign * 28f * (1f - p));
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 4f, p), sideSign * 38f * (1f - p), 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(-112f, 0f, p), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(4f, 10f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-18f, 0f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(34f, 10f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-44f, 0f, p), 0f, Mathf.Lerp(88f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-44f, 0f, p), 0f, Mathf.Lerp(-88f, -10f, p));
                    }
                    break;
                }

                // ── 4C) 벨링엄 '황제 펭귄 2호': 지면 소환진 내려다보며 휘파람 소환 포즈 -> 공중 더블 시저스 스위치 드롭킥!
                case PlayerHissatsuType.EmperorPenguin2:
                {
                    if (t < 0.32f)
                    {
                        // 오른손 입가 소환 휘파람 포즈 + 왼손 아래 마법진 가리키며 고개 숙여 소환!
                        float p = SmoothStep01(t / 0.32f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.06f * p * _heightScale, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(14f * p, -20f * p, 0f);
                        _spine.localRotation = Quaternion.Euler(16f * p, -14f * p, 0f);
                        if (_head != null) _head.localRotation = Quaternion.Euler(22f * p, 0f, 0f);
                        _rightShoulder.localRotation = Quaternion.Euler(-118f * p, -16f * p, -22f * p);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-86f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-28f * p, 0f, 52f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-14f * p, 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-22f * p, 0f, -8f * p);
                        plantKnee.localRotation = Quaternion.Euler(42f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(16f * p, 0f, 8f * p);
                        kickKnee.localRotation = Quaternion.Euler(34f * p, 0f, 0f);
                    }
                    else if (t < 0.78f)
                    {
                        // 공중 더블 시저스(가위차기 교차) 드롭킥! (비킥발 먼저 찼다가 공중에서 킥발로 교차 강타!)
                        float p = SmoothStep01((t - 0.32f) / 0.46f);
                        float arc = Mathf.Sin(p * Mathf.PI);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 1.15f * _heightScale, 0.24f * arc);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, -34f, arc), sideSign * Mathf.Lerp(-20f, 34f, p), -sideSign * 42f * arc);
                        _spine.localRotation = Quaternion.Euler(-14f * arc, sideSign * 22f * p, 0f);
                        if (p < 0.46f)
                        {
                            float q = p / 0.46f;
                            plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, -94f, q), 0f, 0f);
                            plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(42f, 14f, q), 0f, 0f);
                            kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(16f, 82f, q), 0f, 0f);
                            kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(34f, 96f, q), 0f, 0f);
                        }
                        else
                        {
                            float q = (p - 0.46f) / 0.54f;
                            plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-94f, 44f, q), 0f, 0f);
                            plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 52f, q), 0f, 0f);
                            kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(82f, -124f, Mathf.Min(1f, q * 1.55f)), 0f, 0f);
                            kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(96f, 4f, Mathf.Min(1f, q * 1.55f)), 0f, 0f);
                        }
                        _leftShoulder.localRotation = Quaternion.Euler(-38f * arc, 0f, 84f * arc + 10f);
                        _rightShoulder.localRotation = Quaternion.Euler(-38f * arc, 0f, -84f * arc - 10f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.78f) / 0.22f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(0f, sideSign * Mathf.Lerp(34f, 0f, p), 0f);
                        _spine.localRotation = Quaternion.Euler(4f, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(-76f, 0f, p), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 10f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(26f, 0f, p), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(Mathf.Lerp(32f, 10f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(42f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-42f, -10f, p));
                    }
                    break;
                }

                // ── 5) 음바페 '울프 레전드': 야수 돌진 도약 + 공중 쌍발톱 슬래시 360° 회전 강타!
                case PlayerHissatsuType.WolfLegend:
                {
                    float arc = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 1.05f * _heightScale, 0.30f * arc);
                    if (t < 0.56f)
                    {
                        float p = SmoothStep01(t / 0.56f);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(28f, -22f, p), sideSign * p * 360f, sideSign * 18f * p);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(24f, -14f, p), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(-52f * p, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(86f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(78f * p, 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(96f * p, 0f, 0f);
                        // 늑대 발톱 할퀴기 준비 -> 양팔 X자로 모았다가 강렬하게 베어내기!
                        _leftShoulder.localRotation = Quaternion.Euler(-78f, 0f, Mathf.Lerp(24f, 88f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(-78f, 0f, Mathf.Lerp(-24f, -88f, p));
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-52f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-52f, 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.56f) / 0.44f);
                        float snap = Mathf.Min(1f, p * 1.85f);
                        float rec = Mathf.Max(0f, (p - 0.60f) / 0.40f);
                        _bodyRoot.localRotation = Quaternion.Euler(-22f * (1f - rec), sideSign * 360f, -sideSign * 28f * (1f - rec));
                        _spine.localRotation = Quaternion.Euler(14f * (1f - rec), sideSign * 32f * (1f - rec), 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(78f, -118f, snap) * (1f - rec * 0.85f), 0f, 0f);
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(96f, 4f, snap), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-52f, 24f, snap) * (1f - rec), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(28f * (1f - rec) + 8f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-78f, 34f, snap) * (1f - rec), 0f, Mathf.Lerp(88f, 14f, rec));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-78f, 34f, snap) * (1f - rec), 0f, Mathf.Lerp(-88f, -14f, rec));
                    }
                    break;
                }

                // ── 6A) 라민 야말 '바나나 슛': 극단적 44° 측면 마타도르 기울기 + 광폭 인사이드 휩 회전 감아차기!
                case PlayerHissatsuType.BananaShot:
                {
                    float arc = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(-sideSign * 0.16f * arc, baseRootY + arc * 0.44f * _heightScale, 0.16f * arc);
                    if (t < 0.42f)
                    {
                        float p = SmoothStep01(t / 0.42f);
                        _bodyRoot.localRotation = Quaternion.Euler(10f * p, -sideSign * 64f * p, -sideSign * 44f * p);
                        _spine.localRotation = Quaternion.Euler(8f * p, -sideSign * 34f * p, -sideSign * 18f * p);
                        plantHip.localRotation = Quaternion.Euler(-24f * p, 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(48f * p, 0f, 0f);
                        kickHip.localRotation = Quaternion.Euler(78f * p, sideSign * 32f * p, sideSign * 34f * p);
                        kickKnee.localRotation = Quaternion.Euler(88f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-48f * p, 0f, 84f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-48f * p, 0f, -84f * p);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.42f) / 0.58f);
                        float snap = Mathf.Min(1f, p * 1.65f);
                        float rec = Mathf.Max(0f, (p - 0.65f) / 0.35f);
                        _bodyRoot.localRotation = Quaternion.Euler(-16f * (1f - rec), sideSign * Mathf.Lerp(-64f, 290f, p), -sideSign * 42f * (1f - rec));
                        _spine.localRotation = Quaternion.Euler(-10f * (1f - rec), sideSign * 38f * (1f - rec), 0f);
                        kickHip.localRotation = Quaternion.Euler(Mathf.Lerp(78f, -112f, snap) * (1f - rec * 0.85f), -sideSign * 32f * (1f - rec), -sideSign * 18f * (1f - rec));
                        kickKnee.localRotation = Quaternion.Euler(Mathf.Lerp(88f, 8f, snap), 0f, 0f);
                        plantHip.localRotation = Quaternion.Euler(Mathf.Lerp(-24f, 18f, snap) * (1f - rec), 0f, 0f);
                        plantKnee.localRotation = Quaternion.Euler(22f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-42f * (1f - rec), 0f, Mathf.Lerp(84f, 12f, rec));
                        _rightShoulder.localRotation = Quaternion.Euler(-42f * (1f - rec), 0f, Mathf.Lerp(-84f, -12f, rec));
                    }
                    break;
                }

                // ── 6B) 사비 에르난데스 '라이트닝 액셀': 번개 충전 크로스 크라우치 -> 360° 초광속 일렉트릭 스텝 버스트 -> 번개 블레이드 전방 돌진!
                case PlayerHissatsuType.LightningAccel:
                {
                    if (t < 0.24f)
                    {
                        float p = SmoothStep01(t / 0.24f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.26f * p * _heightScale, -0.10f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(28f * p, -sideSign * 34f * p, 0f);
                        _spine.localRotation = Quaternion.Euler(20f * p, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-48f * p, 0f, -14f * p);
                        _rightHip.localRotation = Quaternion.Euler(-48f * p, 0f, 14f * p);
                        _leftKnee.localRotation = Quaternion.Euler(82f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(82f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-62f * p, 22f * p, 20f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-62f * p, -22f * p, -20f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-84f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-84f * p, 0f, 0f);
                    }
                    else if (t < 0.68f)
                    {
                        float p = SmoothStep01((t - 0.24f) / 0.44f);
                        float arc = Mathf.Sin(p * Mathf.PI);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 0.56f * _heightScale, 0.34f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(28f, 36f, p), sideSign * (-34f + p * 394f), sideSign * 20f * arc);
                        _spine.localRotation = Quaternion.Euler(16f, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-64f * arc, 0f, -12f);
                        _rightHip.localRotation = Quaternion.Euler(52f * arc, 0f, 12f);
                        _leftKnee.localRotation = Quaternion.Euler(86f * arc + 14f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(46f * arc + 14f, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-16f, 0f, 88f);
                        _rightShoulder.localRotation = Quaternion.Euler(-16f, 0f, -88f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.68f) / 0.32f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.14f * (1f - p) * _heightScale, 0.34f * (1f - p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(36f, 0f, p), sideSign * 360f, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(16f, 4f, p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(0f, 0f, -4f);
                        _rightHip.localRotation = Quaternion.Euler(0f, 0f, 4f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(42f, 0f, p), 0f, Mathf.Lerp(54f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(42f, 0f, p), 0f, Mathf.Lerp(-54f, -10f, p));
                    }
                    break;
                }

                // ── 7) 반 다이크 '더 월': 거신 도약 대지 스톰프(발 구르기 + 양 주먹 지면 강타)로 10m 암벽 소환!
                case PlayerHissatsuType.TheWall:
                {
                    if (t < 0.28f)
                    {
                        // 도약하며 오른발과 양주먹을 머리 위로 거대하게 들어올림!
                        float p = SmoothStep01(t / 0.28f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + p * 0.62f * _heightScale, 0f);
                        _bodyRoot.localRotation = Quaternion.Euler(-16f * p, 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(-18f * p, 0f, 0f);
                        _rightHip.localRotation = Quaternion.Euler(-84f * p, 0f, 14f * p);
                        _rightKnee.localRotation = Quaternion.Euler(92f * p, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(14f * p, 0f, -12f * p);
                        _leftKnee.localRotation = Quaternion.Euler(26f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-146f * p, 0f, 44f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-146f * p, 0f, -44f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-42f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-42f * p, 0f, 0f);
                    }
                    else if (t < 0.62f)
                    {
                        // 대지 분쇄 스톰프!! 지면을 향해 발과 양팔을 폭발적으로 내리꽂아 거대 산맥 소환!
                        float p = SmoothStep01((t - 0.28f) / 0.18f);
                        float quake = Mathf.Sin(((t - 0.28f) / 0.34f) * Mathf.PI * 5f) * 0.04f * (1f - p * 0.5f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + Mathf.Lerp(0.62f, -0.24f, p) * _heightScale + quake, 0.14f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-16f, 22f, p), 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-18f, 20f, p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-38f * p, 0f, -24f * p);
                        _rightHip.localRotation = Quaternion.Euler(-38f * p, 0f, 24f * p);
                        _leftKnee.localRotation = Quaternion.Euler(64f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(64f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-146f, 18f, p), 0f, 78f);
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-146f, 18f, p), 0f, -78f);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-36f, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-36f, 0f, 0f);
                    }
                    else
                    {
                        // 거인의 요새 부동 자세 유지 후 복귀
                        float p = SmoothStep01((t - 0.62f) / 0.38f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + Mathf.Lerp(-0.24f, 0f, p) * _heightScale, Mathf.Lerp(0.14f, 0f, p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(22f, 0f, p), 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(20f, 4f, p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-38f, 0f, p), 0f, Mathf.Lerp(-24f, -3f, p));
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(-38f, 0f, p), 0f, Mathf.Lerp(24f, 3f, p));
                        _leftKnee.localRotation = Quaternion.Euler(Mathf.Lerp(64f, 10f, p), 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(Mathf.Lerp(64f, 10f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(18f, 0f, p), 0f, Mathf.Lerp(78f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(18f, 0f, p), 0f, Mathf.Lerp(-78f, -10f, p));
                    }
                    break;
                }

                // ── 8) 베켄바우어 '아이언 월': 카이저 크로스 가드 -> 폭발적 양팔 이지스 강철 방패 전개!
                case PlayerHissatsuType.IronWall:
                {
                    if (t < 0.28f)
                    {
                        float p = SmoothStep01(t / 0.28f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.16f * p * _heightScale, -0.10f * p);
                        _bodyRoot.localRotation = Quaternion.Euler(14f * p, 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(12f * p, 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-28f * p, 0f, -18f * p);
                        _rightHip.localRotation = Quaternion.Euler(-28f * p, 0f, 18f * p);
                        _leftKnee.localRotation = Quaternion.Euler(52f * p, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(52f * p, 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(-76f * p, 24f * p, 20f * p);
                        _rightShoulder.localRotation = Quaternion.Euler(-76f * p, -24f * p, -20f * p);
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-84f * p, 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-84f * p, 0f, 0f);
                    }
                    else if (t < 0.72f)
                    {
                        float p = SmoothStep01((t - 0.28f) / 0.20f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + Mathf.Lerp(-0.16f, 0.12f, p) * _heightScale, Mathf.Lerp(-0.10f, 0.22f, p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(14f, -10f, p), 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(12f, -12f, p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(-22f, 0f, -22f);
                        _rightHip.localRotation = Quaternion.Euler(-22f, 0f, 22f);
                        _leftKnee.localRotation = Quaternion.Euler(36f, 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(36f, 0f, 0f);
                        // 양팔을 좌우로 폭발적으로 활짝 펼쳐 강철 방패 전개!
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-76f, -12f, p), 0f, Mathf.Lerp(20f, 94f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-76f, -12f, p), 0f, Mathf.Lerp(-20f, -94f, p));
                        if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-84f, -8f, p), 0f, 0f);
                        if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-84f, -8f, p), 0f, 0f);
                    }
                    else
                    {
                        float p = SmoothStep01((t - 0.72f) / 0.28f);
                        _bodyRoot.localPosition = new Vector3(0f, baseRootY + Mathf.Lerp(0.12f, 0f, p) * _heightScale, Mathf.Lerp(0.22f, 0f, p));
                        _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-10f, 0f, p), 0f, 0f);
                        _spine.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 4f, p), 0f, 0f);
                        _leftHip.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, 0f, p), 0f, Mathf.Lerp(-22f, -3f, p));
                        _rightHip.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, 0f, p), 0f, Mathf.Lerp(22f, 3f, p));
                        _leftKnee.localRotation = Quaternion.Euler(Mathf.Lerp(36f, 8f, p), 0f, 0f);
                        _rightKnee.localRotation = Quaternion.Euler(Mathf.Lerp(36f, 8f, p), 0f, 0f);
                        _leftShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 0f, p), 0f, Mathf.Lerp(94f, 10f, p));
                        _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 0f, p), 0f, Mathf.Lerp(-94f, -10f, p));
                    }
                    break;
                }

                // ── 9) 말디니 '스노우 엔젤': 공중 540° 백조 빙결 스핀 -> 절대영도 천사 착지!
                case PlayerHissatsuType.SnowAngel:
                {
                    float arc = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 1.15f * _heightScale, 0f);
                    float spin = SmoothStep01(Mathf.Clamp01(t / 0.78f)) * 540f;
                    _bodyRoot.localRotation = Quaternion.Euler(-14f * arc, spin, 0f);
                    _spine.localRotation = Quaternion.Euler(-16f * arc, 0f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(-24f * arc, 0f, -12f * arc);
                    _rightHip.localRotation = Quaternion.Euler(42f * arc, 0f, 12f * arc);
                    _leftKnee.localRotation = Quaternion.Euler(32f * arc + 10f, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(78f * arc + 10f, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-22f * arc, 0f, 88f * arc + 10f);
                    _rightShoulder.localRotation = Quaternion.Euler(-22f * arc, 0f, -88f * arc - 10f);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-16f, 0f, 0f);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-16f, 0f, 0f);
                    break;
                }

                // ── 10) 카푸 '이그나이트 스틸': 화염 크라우치 -> 360° 폭염 어퍼컷 회전 돌진!
                case PlayerHissatsuType.IgniteSteal:
                {
                    float arc = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + (t < 0.22f ? -0.22f * (t / 0.22f) : arc * 0.85f) * _heightScale, 0.28f * arc);
                    float spin = t < 0.22f ? 0f : SmoothStep01((t - 0.22f) / 0.56f) * 360f;
                    _bodyRoot.localRotation = Quaternion.Euler(Mathf.Lerp(26f, -18f, arc), spin, 16f * arc);
                    _spine.localRotation = Quaternion.Euler(-12f * arc, 0f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(-68f * arc, 0f, -12f);
                    _rightHip.localRotation = Quaternion.Euler(46f * arc, 0f, 12f);
                    _leftKnee.localRotation = Quaternion.Euler(92f * arc, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(36f * arc, 0f, 0f);
                    _rightShoulder.localRotation = Quaternion.Euler(-148f * arc, 0f, -34f * arc);
                    _leftShoulder.localRotation = Quaternion.Euler(32f * arc, 0f, 68f * arc);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-38f * arc, 0f, 0f);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-52f * arc, 0f, 0f);
                    break;
                }

                // ── 11) 하키미 '킬러 슬라이드': 초음속 720° 수평 번개 어뢰 드릴 슬라이딩!!
                case PlayerHissatsuType.KillerSlide:
                {
                    float dive = t < 0.14f ? SmoothStep01(t / 0.14f) : (t < 0.82f ? 1f : 1f - SmoothStep01((t - 0.82f) / 0.18f));
                    float drillRoll = t < 0.14f ? 0f : ((t - 0.14f) / 0.68f) * 720f;
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.54f * dive * _heightScale, 0.26f * dive);
                    _bodyRoot.localRotation = Quaternion.Euler(72f * dive, 0f, drillRoll * dive);
                    _spine.localRotation = Quaternion.Euler(-16f * dive, 0f, 0f);
                    _rightHip.localRotation = Quaternion.Euler(-84f * dive, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(8f * dive, 0f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(22f * dive, 0f, 0f);
                    _leftKnee.localRotation = Quaternion.Euler(78f * dive, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-132f * dive, 0f, 24f);
                    _rightShoulder.localRotation = Quaternion.Euler(-132f * dive, 0f, -24f);
                    break;
                }

                // ── 12) 페드리 '헤븐즈 타임': 하늘 향해 오른팔 손가락 핑거스냅 -> 시간 정지 강림!
                case PlayerHissatsuType.HeavensTime:
                {
                    float arc = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 0.42f * _heightScale, 0f);
                    _bodyRoot.localRotation = Quaternion.Euler(-10f * arc, Mathf.Sin(t * Mathf.PI) * 18f, 0f);
                    _spine.localRotation = Quaternion.Euler(-12f * arc, -14f * arc, 0f);
                    if (_head != null) _head.localRotation = Quaternion.Euler(-16f * arc, 0f, 0f);
                    _rightShoulder.localRotation = Quaternion.Euler(-162f * arc, 0f, -22f * arc);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-14f * arc, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-18f * arc, 0f, 64f * arc);
                    _leftHip.localRotation = Quaternion.Euler(-18f * arc, 0f, -8f);
                    _rightHip.localRotation = Quaternion.Euler(14f * arc, 0f, 8f);
                    _leftKnee.localRotation = Quaternion.Euler(24f * arc, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(20f * arc, 0f, 0f);
                    break;
                }

                // ── 13A) 비티냐 '풍신의 춤': 초고속 720° 태풍 브레이크댄스 회오리 스핀!
                case PlayerHissatsuType.WindGodsDance:
                {
                    float arc = Mathf.Sin(t * Mathf.PI);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY + arc * 0.78f * _heightScale, 0.22f * arc);
                    _bodyRoot.localRotation = Quaternion.Euler(12f * arc, SmoothStep01(t) * 720f, 18f * arc);
                    _spine.localRotation = Quaternion.Euler(8f * arc, 0f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(-48f * arc, 0f, -14f);
                    _rightHip.localRotation = Quaternion.Euler(38f * arc, 0f, 14f);
                    _leftKnee.localRotation = Quaternion.Euler(68f * arc, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(54f * arc, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-22f * arc, 0f, 92f * arc + 10f);
                    _rightShoulder.localRotation = Quaternion.Euler(-22f * arc, 0f, -92f * arc - 10f);
                    break;
                }

                // ── 13B) 뎀벨레 '일루전 볼': 초고속 3연속 헛다리 시저스 스텝오버 + 현란한 골반 페인트!
                case PlayerHissatsuType.IllusionBall:
                {
                    float env = Mathf.Sin(t * Mathf.PI);
                    float wave = Mathf.Sin(t * Mathf.PI * 6f); // 좌-우-좌 3연속 고속 헛다리!
                    float bounce = Mathf.Abs(Mathf.Cos(t * Mathf.PI * 6f));
                    _bodyRoot.localPosition = new Vector3(wave * 0.34f * env, baseRootY - 0.14f * env * _heightScale + bounce * 0.08f, 0.14f * env);
                    _bodyRoot.localRotation = Quaternion.Euler(18f * env, wave * 28f * env, -wave * 24f * env);
                    _spine.localRotation = Quaternion.Euler(14f * env, -wave * 22f * env, wave * 16f * env);
                    _leftHip.localRotation = Quaternion.Euler(Mathf.Max(0f, wave) * -68f - 14f * env, wave * 28f, -18f * env);
                    _rightHip.localRotation = Quaternion.Euler(Mathf.Max(0f, -wave) * -68f - 14f * env, wave * 28f, 18f * env);
                    _leftKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, wave) * 86f + 22f * env, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -wave) * 86f + 22f * env, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(-34f * env, 0f, 54f * env + 10f);
                    _rightShoulder.localRotation = Quaternion.Euler(-34f * env, 0f, -54f * env - 10f);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-66f * env, 0f, 0f);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-66f * env, 0f, 0f);
                    break;
                }

                // ── 13C) 마라도나 '분신 페이크': 초저자세 좌·우·좌 앵클브레이커 팬텀 지그재그 바디페인트!
                case PlayerHissatsuType.BunshinFeint:
                {
                    float env = Mathf.Sin(t * Mathf.PI);
                    float zig = Mathf.Sin(t * Mathf.PI * 4f);
                    _bodyRoot.localPosition = new Vector3(zig * 0.56f * env, baseRootY - 0.28f * env * _heightScale, 0.24f * env);
                    _bodyRoot.localRotation = Quaternion.Euler(26f * env, zig * 38f * env, -zig * 36f * env);
                    _spine.localRotation = Quaternion.Euler(18f * env, zig * 20f * env, -zig * 18f * env);
                    _leftHip.localRotation = Quaternion.Euler(-42f * env + zig * 22f, 0f, -22f * env);
                    _rightHip.localRotation = Quaternion.Euler(-42f * env - zig * 22f, 0f, 22f * env);
                    _leftKnee.localRotation = Quaternion.Euler(72f * env, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(72f * env, 0f, 0f);
                    _leftShoulder.localRotation = Quaternion.Euler(18f * env, 0f, 76f * env + 10f);
                    _rightShoulder.localRotation = Quaternion.Euler(18f * env, 0f, -76f * env - 10f);
                    break;
                }

                // ── 13D) 누누 멘데스 '질풍 대시': 양팔을 등 뒤로 일직선 젖힌 45° 초음속 제트기 스프린트 돌진!
                default: // ShippuuDash
                {
                    float surge = Mathf.Sin(t * Mathf.PI);
                    float phase = t * Mathf.PI * 8f;
                    float stride = Mathf.Sin(phase);
                    _bodyRoot.localPosition = new Vector3(0f, baseRootY - 0.24f * surge * _heightScale + Mathf.Abs(Mathf.Cos(phase)) * 0.08f, 0.36f * surge);
                    _bodyRoot.localRotation = Quaternion.Euler(44f * surge, stride * 8f, 0f);
                    _spine.localRotation = Quaternion.Euler(22f * surge, -stride * 10f, 0f);
                    if (_head != null) _head.localRotation = Quaternion.Euler(-38f * surge, 0f, 0f);
                    _leftHip.localRotation = Quaternion.Euler(72f * stride * surge, 0f, -6f);
                    _rightHip.localRotation = Quaternion.Euler(-72f * stride * surge, 0f, 6f);
                    _leftKnee.localRotation = Quaternion.Euler(Mathf.Clamp(-54f * stride + 34f, 6f, 92f) * surge, 0f, 0f);
                    _rightKnee.localRotation = Quaternion.Euler(Mathf.Clamp(54f * stride + 34f, 6f, 92f) * surge, 0f, 0f);
                    // 양팔을 제트기 날개처럼 등 뒤로 쭉 뻗어 공기저항 최소화!
                    _leftShoulder.localRotation = Quaternion.Euler(84f * surge, 0f, 34f * surge + 10f);
                    _rightShoulder.localRotation = Quaternion.Euler(84f * surge, 0f, -34f * surge - 10f);
                    if (_leftElbow != null) _leftElbow.localRotation = Quaternion.Euler(-12f * surge, 0f, 0f);
                    if (_rightElbow != null) _rightElbow.localRotation = Quaternion.Euler(-12f * surge, 0f, 0f);
                    break;
                }
            }
        }

        private static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private static Transform CreateNode(string name, Transform parent, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            RemoveCollider(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                // 미세 파츠(눈동자, 눈썹, 귀, 코, 머리카락 조각, 스터드 등)는 그림자 캐스터에서 제외하여 22명 회전 시 렌더링 드로우콜 부하 대폭 절감
                bool isTinyDetail = localScale.x < 0.12f && localScale.y < 0.12f;
                r.shadowCastingMode = isTinyDetail
                    ? UnityEngine.Rendering.ShadowCastingMode.Off
                    : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return go;
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying)
                Destroy(col);
            else
                DestroyImmediate(col);
        }

        private void ClearExistingChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying)
                    Destroy(child);
                else
                    DestroyImmediate(child);
            }
        }
    }
}
