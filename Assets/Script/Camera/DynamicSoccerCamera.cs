using Soccer3D.Gameplay;
using Soccer3D.Visuals;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Soccer3D.CameraSystem
{
    [RequireComponent(typeof(Camera))]
    public class DynamicSoccerCamera : MonoBehaviour
    {
        public static DynamicSoccerCamera Instance { get; private set; }

        public Transform playerTarget;
        public Transform aiTarget;
        public Transform ballTarget;
        public SoccerPlayerController humanController;

        private Camera _cam;
        private Quaternion _smoothedRot = Quaternion.identity;
        private SoccerPlayerController _lastFirstPersonController;

        // 연출 상태
        private bool _preMatchMode;
        private Transform _preMatchSpotlightTarget;
        private float _preMatchSpotlightHeightScale = 1f;
        private int _preMatchSpotlightAttackSign = 1;
        private float _preMatchSpotlightHoldTime;
        private GameObject _preMatchSpotlightRig;
        private Transform _preMatchGroundRing;
        private Light _preMatchKeyLight;
        private bool _freeKickMode;
        private bool _freeKickHumanIsKicker;
        private Vector3 _freeKickBallPos;
        private Vector3 _freeKickLookTarget;

        private bool _acrobaticZoomActive;
        private Transform _focusActor;
        private float _acrobaticShakeIntensity;

        private bool _cloneShotFocusActive;
        private Vector3 _cloneShotCenter;
        private Vector3 _cloneShotToGoalDir = Vector3.right;

        private bool _fireTornadoFocusActive;
        private Transform _fireTornadoActor;
        private Vector3 _fireTornadoToGoalDir = Vector3.right;

        private bool _godHandFocusActive;
        private Transform _godHandKeeper;
        private Vector3 _godHandFaceDir = Vector3.right;

        // 22인 고유 썬더일레븐 필살기 시전 시 클로즈업 줌 연출 상태
        private bool _hissatsuZoomActive;
        private float _hissatsuZoomTimer;
        private Transform _hissatsuActor;
        private Vector3 _hissatsuForwardDir = Vector3.right;

        private float _blitzDashFovTimer;

        private float _impactShakeTimer;
        private float _impactShakeDuration;
        private float _impactShakeMagnitude;

        private float _goalFocusTimer;
        private Transform _goalCelebrator;

        // 선수 전환 시 카메라가 "띡" 하고 끊기지 않고 부드럽게 이동하도록 보간 상태 유지
        private float _switchBlendTimer;
        private float _switchBlendDuration = 0.22f;
        private Vector3 _switchStartPos;
        private Quaternion _switchStartRot = Quaternion.identity;

        public bool UseThirdPersonBroadcast { get; set; } = true;
        private Vector3 _smoothedCamPos;
        private Vector3 _smoothedLookAt;
        private bool _hasSmoothedCamPos;
        private float _broadcastFocusBlend = 0.25f;
        private SoccerBall _cachedBall;
        private Transform _cachedBallTransform;

        private float _currentFov = ThirdPersonBroadcastFov;
        private const float ThirdPersonBroadcastFov = 32.5f;
        private const float ThirdPersonSprintFov = 33.4f;
        private const float ThirdPersonCelebrationFov = 35.0f;
        private const float BaseFirstPersonFov = 78.0f;
        private const float SprintFirstPersonFov = 84.5f;
        private const float BlitzDashFirstPersonFov = 86.0f;
        private const float AcrobaticFirstPersonFov = 56.0f;
        private const float FreeKickFirstPersonFov = 70.0f;
        private const float PreMatchShowcaseFov = 41.0f;

        private void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
            _currentFov = UseThirdPersonBroadcast ? ThirdPersonBroadcastFov : BaseFirstPersonFov;
            if (_cam != null)
            {
                _cam.nearClipPlane = 0.08f; // 1인칭 팔·축구화 클리핑 방지
                _cam.farClipPlane = 380f;   // 대형 올드 트래포드 스타디움 외곽과 지붕까지 완벽하게 표시되도록 확장
                _cam.useOcclusionCulling = false; // 마우스 회전 시 오클루전 재계산 스파이크 방지
                _cam.allowMSAA = true;
                _cam.allowHDR = true;
                _cam.allowDynamicResolution = false;
                _cam.fieldOfView = _currentFov;
                _cam.ResetCullingMatrix();

                // 픽셀/계단 현상 제거: 네이티브 100% 해상도 + 4x MSAA + SMAA High 안티앨리어싱 강제 적용
                QualitySettings.antiAliasing = 4;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urpAsset)
                {
                    urpAsset.renderScale = 1.0f;
                    urpAsset.msaaSampleCount = 4;
                }

                UniversalAdditionalCameraData camData = _cam.GetComponent<UniversalAdditionalCameraData>();
                if (camData != null)
                {
                    camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    camData.antialiasingQuality = AntialiasingQuality.High;
                }
            }
        }

        public void SetPreMatchPreview(bool active)
        {
            _preMatchMode = active;
            if (active) _freeKickMode = false;
            UpdatePlayerFirstPersonMeshState(!active);
            if (_preMatchSpotlightRig != null && _preMatchSpotlightRig.activeSelf != active)
                _preMatchSpotlightRig.SetActive(active);
        }

        /// <summary>
        /// 축구 TV 중계 라인업 소개 연출:
        /// GK(#1)부터 수비수·미드필더·공격수까지 1명씩 차례대로 3D 캐릭터를 화면 우측에 세워놓고 클로즈업 스포트라이트!
        /// </summary>
        public void SetPreMatchSpotlightTarget(Transform targetTransform, float heightScale = 1f, int teamAttackSign = 1)
        {
            _preMatchSpotlightTarget = targetTransform;
            _preMatchSpotlightHeightScale = Mathf.Clamp(heightScale, 0.88f, 1.15f);
            _preMatchSpotlightAttackSign = teamAttackSign >= 0 ? 1 : -1;
            _preMatchSpotlightHoldTime = 0f;
            if (targetTransform != null)
            {
                EnsurePreMatchSpotlightRig();
            }
            else if (_preMatchSpotlightRig != null && _preMatchSpotlightRig.activeSelf)
            {
                _preMatchSpotlightRig.SetActive(false);
            }
        }

        private void EnsurePreMatchSpotlightRig()
        {
            if (_preMatchSpotlightRig != null) return;

            _preMatchSpotlightRig = new GameObject("PreMatchBroadcastSpotlightRig");
            _preMatchSpotlightRig.transform.SetParent(transform.parent, false);

            GameObject ringObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringObj.name = "BroadcastSpotlightPodiumRing";
            ringObj.transform.SetParent(_preMatchSpotlightRig.transform, false);
            ringObj.transform.localScale = new Vector3(1.55f, 0.014f, 1.55f);
            Collider rc = ringObj.GetComponent<Collider>();
            if (rc != null) Destroy(rc);
            Renderer rr = ringObj.GetComponent<Renderer>();
            if (rr != null)
            {
                rr.sharedMaterial = MaterialHelper.CreateAdditiveVfxMaterial(new Color(0.20f, 0.92f, 1.0f, 0.65f), 2.8f, useRing: true);
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _preMatchGroundRing = ringObj.transform;

            GameObject lightObj = new GameObject("BroadcastKeyLight");
            lightObj.transform.SetParent(_preMatchSpotlightRig.transform, false);
            _preMatchKeyLight = lightObj.AddComponent<Light>();
            _preMatchKeyLight.type = LightType.Spot;
            _preMatchKeyLight.spotAngle = 58f;
            _preMatchKeyLight.range = 8.5f;
            _preMatchKeyLight.intensity = 3.2f;
            _preMatchKeyLight.color = new Color(1.0f, 0.97f, 0.92f);
            _preMatchKeyLight.shadows = LightShadows.None;
        }

        public void SetFreeKickCamera(bool active, Vector3 ballPos = default, Vector3 lookTargetPos = default, bool humanIsKicker = false)
        {
            _freeKickMode = active;
            _freeKickHumanIsKicker = active && humanIsKicker;
            _freeKickBallPos = ballPos;
            _freeKickLookTarget = lookTargetPos;
        }

        public void SetFreeKickLookPoint(Vector3 lookTargetPos)
        {
            _freeKickLookTarget = lookTargetPos;
        }

        public void TriggerBlitzDashFov(float duration = 0.24f)
        {
            _blitzDashFovTimer = Mathf.Max(_blitzDashFovTimer, duration);
        }

        /// <summary>
        /// 선수 전환(패스 리시브 전환 또는 수동 전환) 시 카메라가 순간이동처럼 끊기지 않고 자연스럽게 슬라이딩 전환되도록 시작점 기록
        /// </summary>
        public void NotifyPlayerSwitched(float blendDuration = 0.22f)
        {
            _switchStartPos = transform.position;
            _switchStartRot = transform.rotation;
            _switchBlendDuration = Mathf.Max(0.06f, blendDuration);
            _switchBlendTimer = _switchBlendDuration;
        }

        /// <summary>
        /// 오버헤드킥 / 아크로바틱 자세 잡을 때 1인칭 시야 줌 인 + 긴장감 있는 화면 떨림 시작!
        /// </summary>
        public void BeginAcrobaticWindupZoom(Transform striker, float tremorIntensity = 0.065f)
        {
            if (striker == null || (playerTarget != null && striker != playerTarget)) return;
            _acrobaticZoomActive = true;
            _focusActor = striker;
            _acrobaticShakeIntensity = tremorIntensity;
        }
        public void EndAcrobaticWindupZoom()
        {
            _acrobaticZoomActive = false;
            _acrobaticShakeIntensity = 0f;
        }

        public void BeginCloneShotFocus(Vector3 centerPos, Vector3 toGoalDir)
        {
            _cloneShotFocusActive = true;
            _cloneShotCenter = centerPos;
            Vector3 flat = new Vector3(toGoalDir.x, 0f, toGoalDir.z);
            _cloneShotToGoalDir = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.right;
        }

        public void EndCloneShotFocus()
        {
            _cloneShotFocusActive = false;
        }

        public void BeginFireTornadoFocus(Transform actor, Vector3 toGoalDir)
        {
            _fireTornadoFocusActive = true;
            _fireTornadoActor = actor;
            Vector3 flat = new Vector3(toGoalDir.x, 0f, toGoalDir.z);
            _fireTornadoToGoalDir = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.right;
        }

        public void EndFireTornadoFocus()
        {
            _fireTornadoFocusActive = false;
            _fireTornadoActor = null;
        }

        public void BeginGodHandFocus(Transform keeper, Vector3 faceDir)
        {
            _godHandFocusActive = true;
            _godHandKeeper = keeper;
            Vector3 flat = new Vector3(faceDir.x, 0f, faceDir.z);
            _godHandFaceDir = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.right;
        }

        public void EndGodHandFocus()
        {
            _godHandFocusActive = false;
            _godHandKeeper = null;
        }

        /// <summary>
        /// 22인 고유 썬더일레븐 필살기 시전 시 선수와 3D 이펙트를 생생하게 보여주는 히어로 클로즈업 줌 시작!
        /// </summary>
        public void BeginHissatsuSkillZoom(Transform actor, Vector3 forwardDir, float durationRealtime = 0.85f)
        {
            if (actor == null) return;
            _hissatsuZoomActive = true;
            _hissatsuZoomTimer = Mathf.Max(0.25f, durationRealtime);
            _hissatsuActor = actor;
            Vector3 flat = new Vector3(forwardDir.x, 0f, forwardDir.z);
            _hissatsuForwardDir = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.right;
        }

        public void EndHissatsuSkillZoom()
        {
            _hissatsuZoomActive = false;
            _hissatsuZoomTimer = 0f;
            _hissatsuActor = null;
        }

        /// <summary>
        /// 발에 공이 닿는 순간 묵직한 1인칭 타격 쉐이크!
        /// </summary>
        public void TriggerImpactShake(float magnitude = 0.22f, float duration = 0.26f)
        {
            _impactShakeMagnitude = Mathf.Max(_impactShakeMagnitude, Mathf.Min(magnitude, 0.28f));
            _impactShakeDuration = Mathf.Max(0.05f, duration);
            _impactShakeTimer = _impactShakeDuration;
        }

        public void TriggerGoalCelebrationFocus(Transform scorer, float duration = 3.0f)
        {
            _goalCelebrator = scorer;
            _goalFocusTimer = duration;
            _acrobaticZoomActive = false;
            _cloneShotFocusActive = false;
            _fireTornadoFocusActive = false;
            _godHandFocusActive = false;
            _hissatsuZoomActive = false;
            _hissatsuZoomTimer = 0f;
            _hissatsuActor = null;
            _freeKickMode = false;
        }

        private void EnsureHumanController()
        {
            if (humanController == null && playerTarget != null)
                humanController = playerTarget.GetComponent<SoccerPlayerController>();
        }

        private void UpdatePlayerFirstPersonMeshState(bool isFirstPerson)
        {
            EnsureHumanController();

            if (_lastFirstPersonController != null && _lastFirstPersonController != humanController)
            {
                if (_lastFirstPersonController.visualRig != null && _lastFirstPersonController.visualRig.IsFirstPersonMode)
                    _lastFirstPersonController.visualRig.SetFirstPersonViewMode(false);
                _lastFirstPersonController = null;
            }

            if (humanController != null && humanController.visualRig != null)
            {
                if (humanController.visualRig.IsFirstPersonMode != isFirstPerson)
                    humanController.visualRig.SetFirstPersonViewMode(isFirstPerson);
                if (isFirstPerson)
                    _lastFirstPersonController = humanController;
            }
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);

            EnsureHumanController();

            // 1. 경기 시작 전 라인업 소개 방송 중계 뷰: 현재 소개 중인 선수를 화면 우측에 3D로 세워놓고 클로즈업!
            if (_preMatchMode)
            {
                _hasSmoothedCamPos = false;
                UpdatePlayerFirstPersonMeshState(false);
                _preMatchSpotlightHoldTime += dt;

                if (_preMatchSpotlightTarget != null)
                {
                    EnsurePreMatchSpotlightRig();
                    if (_preMatchSpotlightRig != null && !_preMatchSpotlightRig.activeSelf)
                        _preMatchSpotlightRig.SetActive(true);

                    Vector3 pPos = _preMatchSpotlightTarget.position;
                    float hScale = _preMatchSpotlightHeightScale;

                    // 선수 정면 방향 (블루팀은 +X, 레드팀은 -X 방향을 바라보며 서 있음)
                    Vector3 baseFwd = new Vector3(_preMatchSpotlightAttackSign, 0f, 0f);
                    // 카메라가 선수를 정면(-baseFwd)에서 바라볼 때 카메라의 오른쪽 방향 벡터
                    Vector3 camRight = Vector3.Cross(Vector3.up, -baseFwd).normalized;

                    // TV 중계 카메라 돌리 인 효과 (2.92m -> 2.60m로 여유 있는 상반신 클로즈업)
                    float dollyDist = Mathf.Lerp(2.92f, 2.60f, 1f - Mathf.Exp(-3.2f * _preMatchSpotlightHoldTime));
                    float subtleSway = Mathf.Sin(Time.unscaledTime * 1.15f) * 0.035f;

                    // 선수가 화면 우측(Viewport X ≈ 0.75, SBS Sports 중계 화면 구도!)에 서 있도록 카메라 시선을 좌측(-camRight)으로 오프셋
                    float rightSideFramingShift = 0.76f;
                    Vector3 showcasePos = pPos + baseFwd * dollyDist - camRight * (rightSideFramingShift - subtleSway) + Vector3.up * (1.28f * hScale);
                    Vector3 showcaseLook = pPos - camRight * rightSideFramingShift + Vector3.up * (1.24f * hScale);

                    // 소개 중인 3D 선수가 카메라 렌즈를 정면으로 당당하게 응시하도록 회전 정렬!
                    Vector3 toLens = new Vector3(showcasePos.x - pPos.x, 0f, showcasePos.z - pPos.z);
                    if (toLens.sqrMagnitude > 0.01f)
                    {
                        _preMatchSpotlightTarget.rotation = Quaternion.LookRotation(toLens.normalized, Vector3.up);
                    }

                    transform.position = showcasePos;
                    transform.rotation = Quaternion.LookRotation((showcaseLook - showcasePos).normalized, Vector3.up);
                    _smoothedRot = transform.rotation;

                    if (_preMatchGroundRing != null)
                    {
                        float ringPulse = 1.48f + Mathf.Sin(Time.unscaledTime * 5.5f) * 0.08f;
                        _preMatchGroundRing.position = new Vector3(pPos.x, 0.018f, pPos.z);
                        _preMatchGroundRing.localScale = new Vector3(ringPulse, 0.014f, ringPulse);
                    }

                    if (_preMatchKeyLight != null)
                    {
                        Vector3 lightPos = pPos + baseFwd * 2.8f + camRight * 0.7f + Vector3.up * 2.5f;
                        _preMatchKeyLight.transform.position = lightPos;
                        _preMatchKeyLight.transform.rotation = Quaternion.LookRotation((pPos + Vector3.up * 1.25f - lightPos).normalized, Vector3.up);
                    }

                    _currentFov = Mathf.Lerp(_currentFov, 38.0f, 1f - Mathf.Exp(-10f * dt));
                    if (_cam != null) _cam.fieldOfView = _currentFov;
                    return;
                }

                float ang = Time.unscaledTime * 0.22f;
                Vector3 fallbackPos = new Vector3(
                    Mathf.Sin(ang) * 34.0f,
                    16.5f + Mathf.Sin(ang * 1.7f) * 2.2f,
                    -Mathf.Cos(ang) * 28.0f - 8.0f);
                Vector3 fallbackLook = new Vector3(0f, 1.40f, 2.0f);

                transform.position = Vector3.Lerp(transform.position, fallbackPos, 1f - Mathf.Exp(-4.5f * dt));
                Quaternion targetRot = Quaternion.LookRotation((fallbackLook - transform.position).normalized, Vector3.up);
                _smoothedRot = Quaternion.Slerp(_smoothedRot, targetRot, 1f - Mathf.Exp(-5.5f * dt));
                transform.rotation = _smoothedRot;

                _currentFov = Mathf.Lerp(_currentFov, PreMatchShowcaseFov, 1f - Mathf.Exp(-6f * dt));
                if (_cam != null) _cam.fieldOfView = _currentFov;
                return;
            }

            // 2. 인게임 전 구간 1인칭 선수 시점(First-Person POV)!
            if (UseThirdPersonBroadcast)
            {
                UpdateThirdPersonBroadcastCamera(dt);
                return;
            }

            // 1인칭 플레이 중 22인 고유 필살기 발동 시: 3인칭 히어로 클로즈업으로 스킬 모션과 3D 이펙트 감상!
            if (_hissatsuZoomActive && _hissatsuActor != null)
            {
                _hissatsuZoomTimer -= dt;
                if (_hissatsuZoomTimer <= 0f)
                {
                    EndHissatsuSkillZoom();
                }
                else
                {
                    UpdatePlayerFirstPersonMeshState(false);
                    Vector3 ap = _hissatsuActor.position;
                    Vector3 sideVec = Vector3.Cross(Vector3.up, _hissatsuForwardDir).normalized;
                    Vector3 camPos = ap - _hissatsuForwardDir * 4.4f + sideVec * 3.4f + Vector3.up * 2.25f;
                    Vector3 lookPt = ap + _hissatsuForwardDir * 0.85f + Vector3.up * 1.25f;
                    transform.position = Vector3.Lerp(transform.position, camPos, 1f - Mathf.Exp(-14f * dt));
                    Quaternion targetRot = Quaternion.LookRotation((lookPt - transform.position).normalized, Vector3.up);
                    _smoothedRot = Quaternion.Slerp(_smoothedRot, targetRot, 1f - Mathf.Exp(-14f * dt));
                    transform.rotation = _smoothedRot;
                    _currentFov = Mathf.Lerp(_currentFov, 42.0f, 1f - Mathf.Exp(-12f * dt));
                    if (_cam != null) _cam.fieldOfView = _currentFov;
                    return;
                }
            }

            // 1인칭 플레이 중 갓 핸드 발동 시: 골키퍼 앞 거대 황금 손바닥을 정면 대각선에서 클로즈업 감상!
            if (_godHandFocusActive && _godHandKeeper != null)
            {
                UpdatePlayerFirstPersonMeshState(false);
                Vector3 kp = _godHandKeeper.position;
                Vector3 sideVec = Vector3.Cross(Vector3.up, _godHandFaceDir).normalized;
                Vector3 camPos = kp + _godHandFaceDir * 6.8f - sideVec * 3.8f + Vector3.up * 2.5f;
                Vector3 lookPt = kp + _godHandFaceDir * 1.1f + Vector3.up * 1.45f;
                transform.position = Vector3.Lerp(transform.position, camPos, 1f - Mathf.Exp(-14f * dt));
                Quaternion targetRot = Quaternion.LookRotation((lookPt - transform.position).normalized, Vector3.up);
                _smoothedRot = Quaternion.Slerp(_smoothedRot, targetRot, 1f - Mathf.Exp(-14f * dt));
                transform.rotation = _smoothedRot;
                _currentFov = Mathf.Lerp(_currentFov, 46.0f, 1f - Mathf.Exp(-10f * dt));
                if (_cam != null) _cam.fieldOfView = _currentFov;
                return;
            }

            // 1인칭 플레이 중 파이어 토네이도 시전 시: 공중 화염 회오리 스핀 전신을 감상할 수 있도록 시네마틱 3인칭 히어로 앵글로 전환!
            if (_fireTornadoFocusActive && _fireTornadoActor != null)
            {
                UpdatePlayerFirstPersonMeshState(false);
                Vector3 ap = _fireTornadoActor.position;
                Vector3 sideVec = Vector3.Cross(Vector3.up, _fireTornadoToGoalDir).normalized;
                Vector3 camPos = ap - _fireTornadoToGoalDir * 5.2f + sideVec * 3.1f + Vector3.up * 2.5f;
                Vector3 lookPt = ap + Vector3.up * 2.15f;
                transform.position = Vector3.Lerp(transform.position, camPos, 1f - Mathf.Exp(-14f * dt));
                Quaternion targetRot = Quaternion.LookRotation((lookPt - transform.position).normalized, Vector3.up);
                _smoothedRot = Quaternion.Slerp(_smoothedRot, targetRot, 1f - Mathf.Exp(-14f * dt));
                transform.rotation = _smoothedRot;
                _currentFov = Mathf.Lerp(_currentFov, 50.0f, 1f - Mathf.Exp(-10f * dt));
                if (_cam != null) _cam.fieldOfView = _currentFov;
                return;
            }

            // 1인칭 플레이 중 분신 슛 시전 시: 3명의 동일한 분신을 한눈에 볼 수 있도록 잠시 후방 시네마틱 3인칭 앵글로 전환!
            if (_cloneShotFocusActive)
            {
                UpdatePlayerFirstPersonMeshState(false);
                Vector3 camPos = _cloneShotCenter - _cloneShotToGoalDir * 6.8f + Vector3.up * 3.4f;
                Vector3 lookPt = _cloneShotCenter + _cloneShotToGoalDir * 1.4f + Vector3.up * 1.05f;
                transform.position = Vector3.Lerp(transform.position, camPos, 1f - Mathf.Exp(-14f * dt));
                Quaternion targetRot = Quaternion.LookRotation((lookPt - transform.position).normalized, Vector3.up);
                _smoothedRot = Quaternion.Slerp(_smoothedRot, targetRot, 1f - Mathf.Exp(-14f * dt));
                transform.rotation = _smoothedRot;
                _currentFov = Mathf.Lerp(_currentFov, 54.0f, 1f - Mathf.Exp(-10f * dt));
                if (_cam != null) _cam.fieldOfView = _currentFov;
                return;
            }

            UpdatePlayerFirstPersonMeshState(true);

            Vector3 eyePos = humanController != null
                ? humanController.GetFirstPersonEyePosition()
                : (playerTarget != null ? playerTarget.position + Vector3.up * 1.54f : new Vector3(0f, 1.6f, 0f));

            // 달리기·질주 시 생동감 있는 1인칭 애슬레틱 헤드밥(Head-bob)
            float strideRoll = 0f;
            if (humanController != null && humanController.visualRig != null && !_freeKickMode && !_acrobaticZoomActive)
            {
                float speed = humanController.PlanarVelocity.magnitude;
                if (speed > 0.35f)
                {
                    float speed01 = Mathf.Clamp01(speed / 9.5f);
                    float cycle = humanController.visualRig.WalkCycle;
                    float bobUp = Mathf.Abs(Mathf.Cos(cycle)) * 0.028f * speed01;
                    float bobSide = Mathf.Sin(cycle) * 0.018f * speed01;
                    eyePos += Vector3.up * bobUp + transform.right * bobSide;
                    strideRoll = -Mathf.Sin(cycle) * 0.65f * speed01;
                }
            }

            if (_blitzDashFovTimer > 0f)
                _blitzDashFovTimer -= dt;

            Quaternion desiredRot;
            float desiredFov = BaseFirstPersonFov;
            bool instantLook = false;

            if (_freeKickMode)
            {
                if (_freeKickHumanIsKicker && humanController != null)
                {
                    // 내가 키커일 때: 마우스로 자유롭게 360도 시야를 돌려 골문 구석 조준 및 동료 확인(좌클릭 패스 / 우클릭 크로스) 가능!
                    desiredRot = humanController.GetFirstPersonLookRotation();
                    desiredFov = FreeKickFirstPersonFov;
                    instantLook = true;
                }
                else
                {
                    // 내가 수비벽일 때: 정면 키커와 공을 1인칭으로 응시!
                    Vector3 dir = _freeKickLookTarget - eyePos;
                    if (dir.sqrMagnitude < 0.001f)
                        dir = (_freeKickBallPos - eyePos);
                    if (dir.sqrMagnitude < 0.001f)
                        dir = Vector3.right;

                    desiredRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    desiredFov = FreeKickFirstPersonFov;
                }
            }
            else if (_acrobaticZoomActive && _focusActor == playerTarget && ballTarget != null)
            {
                // 1인칭 오버헤드킥 / 시저스 발리 도약! 공중의 공과 솟구치는 내 축구화로 줌인 + 텐션 화면 떨림!
                Vector3 toBall = (ballTarget.position - eyePos);
                if (toBall.sqrMagnitude < 0.001f)
                    toBall = humanController != null ? humanController.GetFirstPersonAimDirection() : Vector3.right;

                desiredRot = Quaternion.LookRotation(toBall.normalized, Vector3.up);
                desiredFov = AcrobaticFirstPersonFov;
            }
            else if (_goalFocusTimer > 0f)
            {
                // 1인칭 골 세리머니 시점: 내 눈높이에서 터지는 폭죽과 골문을 바라보며 환호!
                _goalFocusTimer -= dt;
                Vector3 lookPoint = ballTarget != null
                    ? new Vector3(ballTarget.position.x, 1.85f, ballTarget.position.z * 0.5f)
                    : eyePos + Vector3.right * 10f;
                Vector3 dir = lookPoint - eyePos;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
                desiredRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                desiredFov = 74.0f;
            }
            else
            {
                // 일반 인플레이 1인칭 시점: 마우스/키보드 입력 지연 없이 즉각 반응! (GK 직접 조작 시 골키퍼 시선 추종)
                if (humanController != null)
                {
                    desiredRot = humanController.GetFirstPersonLookRotation();
                }
                else if (playerTarget != null)
                {
                    Vector3 fwd = playerTarget.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.right;
                    desiredRot = Quaternion.LookRotation(fwd.normalized, Vector3.up) * Quaternion.Euler(8f, 0f, 0f);
                }
                else
                {
                    desiredRot = Quaternion.identity;
                }
                if (_blitzDashFovTimer > 0f)
                    desiredFov = BlitzDashFirstPersonFov;
                else if (humanController != null && humanController.IsSprintingNow)
                    desiredFov = SprintFirstPersonFov;
                else
                    desiredFov = BaseFirstPersonFov;
                instantLook = true;
            }

            if (instantLook)
            {
                _smoothedRot = desiredRot;
            }
            else
            {
                _smoothedRot = Quaternion.Slerp(_smoothedRot, desiredRot, 1f - Mathf.Exp(-12f * dt));
                if (humanController != null)
                {
                    Vector3 e = _smoothedRot.eulerAngles;
                    float pitchSigned = e.x > 180f ? e.x - 360f : e.x;
                    humanController.AlignFirstPersonToDirection(
                        Quaternion.Euler(0f, e.y, 0f) * Vector3.forward,
                        pitchSigned);
                }
            }

            if (_switchBlendTimer > 0f)
            {
                _switchBlendTimer = Mathf.Max(0f, _switchBlendTimer - dt);
                float t = 1f - (_switchBlendTimer / Mathf.Max(0.01f, _switchBlendDuration));
                float smoothT = t * t * (3f - 2f * t);
                eyePos = Vector3.Lerp(_switchStartPos, eyePos, smoothT);
                _smoothedRot = Quaternion.Slerp(_switchStartRot, _smoothedRot, smoothT);
            }

            float fovSpeed = _acrobaticZoomActive ? 15f : 8.5f;
            _currentFov = Mathf.Lerp(_currentFov, desiredFov, 1f - Mathf.Exp(-fovSpeed * dt));
            if (_cam != null)
                _cam.fieldOfView = _currentFov;

            // 오버헤드킥 도약 텐션 떨림 & 슈팅 발 임팩트 쉐이크 합성
            Vector3 localShake = Vector3.zero;
            float rollShake = strideRoll;

            if (_acrobaticZoomActive && _acrobaticShakeIntensity > 0.001f)
            {
                float t = Time.unscaledTime * 48f;
                localShake += new Vector3(
                    Mathf.Sin(t * 1.13f) * _acrobaticShakeIntensity,
                    Mathf.Cos(t * 1.37f) * _acrobaticShakeIntensity * 0.85f,
                    0f
                );
                rollShake += Mathf.Sin(t * 0.95f) * 1.35f;
            }

            if (_impactShakeTimer > 0f)
            {
                _impactShakeTimer -= dt;
                float decay = Mathf.Clamp01(_impactShakeTimer / _impactShakeDuration);
                decay *= decay;
                localShake += Random.insideUnitSphere * (_impactShakeMagnitude * 0.35f * decay);
                rollShake += Random.Range(-2.4f, 2.4f) * decay;
            }

            transform.position = eyePos + _smoothedRot * localShake;
            transform.rotation = _smoothedRot * Quaternion.Euler(0f, 0f, rollShake);
        }

        /// <summary>
        /// 피파 / FC 온라인 스타일 텔레 브로드캐스트(넓은 하이 앵글 사이드라인) 카메라:
        /// 경기장 상단·하단 터치라인과 넓은 패스 시야를 한눈에 확보하며,
        /// 스킬(파이어 토네이도·분신 슛·갓 핸드·오버헤드킥) 사용 시에도 급격한 회전/시점 전환 없이
        /// 같은 축에서 부드럽고 은은한 줌인만 적용해 반복 사용 시에도 전혀 어지럽지 않도록 구성합니다.
        /// </summary>
        private void UpdateThirdPersonBroadcastCamera(float dt)
        {
            UpdatePlayerFirstPersonMeshState(false);

            if (_blitzDashFovTimer > 0f)
                _blitzDashFovTimer -= dt;

            Vector3 pPos = playerTarget != null ? playerTarget.position : Vector3.zero;
            Vector3 bPos = ballTarget != null ? ballTarget.position : pPos;

            if (ballTarget != null && ballTarget != _cachedBallTransform)
            {
                _cachedBallTransform = ballTarget;
                _cachedBall = ballTarget.GetComponent<SoccerBall>();
            }

            bool isAttackingPhase = false;
            int myGoalSign = humanController != null ? humanController.attackingGoalSign : 1;
            if (_cachedBall != null)
            {
                if (_cachedBall.CurrentOwner != null)
                    isAttackingPhase = _cachedBall.CurrentOwner.attackingGoalSign == myGoalSign;
                else if (_cachedBall.LastTouchPlayer != null)
                    isAttackingPhase = _cachedBall.LastTouchPlayer.attackingGoalSign == myGoalSign;
            }

            // 기본 텔레 브로드캐스트(FIFA/FC 온라인 중계 뷰 — 시야를 확보하면서 선수와 공이 더 또렷하게 보이도록 살짝 가까이 조정)
            const float baseCamY = 27.5f;
            const float baseCamBackZ = 31.0f;

            Vector3 desiredCamPos;
            Vector3 desiredLookAt;
            float desiredFov = ThirdPersonBroadcastFov;
            float posLerpSpeed = 8.0f;
            float lookLerpSpeed = 10.2f;
            float fovLerpSpeed = 5.4f;

            if (_goalFocusTimer > 0f && _goalCelebrator != null)
            {
                // 득점 세레머니: 고유 세레머니 모션이 잘 보이도록 부드럽게 줌인 (급격한 회전 최소화)
                _goalFocusTimer -= dt;
                Vector3 celebPos = _goalCelebrator.position;
                Vector3 fwd = _goalCelebrator.forward;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.right;
                fwd.y = 0f;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                desiredCamPos = celebPos + fwd * 4.8f + right * 1.15f + Vector3.up * 1.95f;
                desiredLookAt = celebPos + Vector3.up * 1.15f;
                desiredFov = ThirdPersonCelebrationFov;
                posLerpSpeed = 4.6f;
                lookLerpSpeed = 6.2f;
                fovLerpSpeed = 5.0f;
            }
            else if (_goalFocusTimer > 0f)
            {
                _goalFocusTimer -= dt;
                Vector3 target = new Vector3(bPos.x, 1.0f, bPos.z * 0.72f);
                desiredCamPos = new Vector3(Mathf.Clamp(target.x * 0.96f, -50.0f, 50.0f), 21.0f, Mathf.Clamp(target.z * 0.50f - 23.5f, -44.0f, -12.0f));
                desiredLookAt = target;
                desiredFov = 27.5f;
                posLerpSpeed = 4.8f;
                lookLerpSpeed = 6.0f;
            }
            else if (_godHandFocusActive && _godHandKeeper != null)
            {
                // 마신 더 핸드 / 갓 핸드: 거대 황금 마신·손바닥과 골키퍼 모션이 한눈에 선명하게 들어오는 박진감 넘치는 클로즈업 줌!
                Vector3 kp = _godHandKeeper.position;
                Vector3 focus = kp + _godHandFaceDir * 1.2f + Vector3.up * 1.95f;
                desiredCamPos = kp + _godHandFaceDir * 7.8f + new Vector3(0f, 3.6f, -7.2f);
                desiredLookAt = focus;
                desiredFov = 36.0f;
                posLerpSpeed = 9.5f;
                lookLerpSpeed = 11.5f;
                fovLerpSpeed = 9.0f;
            }
            else if (_hissatsuZoomActive && _hissatsuActor != null)
            {
                // 22인 고유 필살기 시전: 선수 전신 모션과 3D 스킬 이펙트가 화면 가득 선명하게 보이도록 빠르게 히어로 줌인!
                _hissatsuZoomTimer -= dt;
                if (_hissatsuZoomTimer <= 0f)
                {
                    EndHissatsuSkillZoom();
                }

                Vector3 ap = _hissatsuActor.position;
                Vector3 focus = ap + _hissatsuForwardDir * 1.15f + Vector3.up * 2.25f;
                // 브로드캐스트(-Z) 방향 축을 유지해 8~14m 초대형 3D 필살기 이펙트와 다단계 풀바디 모션이 화면 가득 웅장하게 담기도록 시네마틱 줌인!
                desiredCamPos = new Vector3(
                    ap.x - _hissatsuForwardDir.x * 2.8f,
                    5.9f,
                    ap.z - 13.4f);
                desiredLookAt = focus;
                desiredFov = 42.0f;
                posLerpSpeed = 11.0f;
                lookLerpSpeed = 13.0f;
                fovLerpSpeed = 9.5f;
            }
            else if (_fireTornadoFocusActive && _fireTornadoActor != null)
            {
                // 파이어 토네이도: 같은 중계 시선 축에서 공중 화염 회오리 쪽으로 은은하고 안정적인 줌인!
                Vector3 ap = _fireTornadoActor.position;
                Vector3 focus = ap + _fireTornadoToGoalDir * 0.55f + Vector3.up * 1.55f;
                desiredCamPos = new Vector3(
                    Mathf.Clamp(focus.x * 0.96f, -50.0f, 50.0f),
                    21.5f,
                    Mathf.Clamp(focus.z * 0.52f - 24.0f, -45.0f, -12.0f));
                desiredLookAt = focus;
                desiredFov = 26.0f;
                posLerpSpeed = 4.8f;
                lookLerpSpeed = 6.2f;
                fovLerpSpeed = 4.6f;
            }
            else if (_cloneShotFocusActive)
            {
                // 분신 슛: 3명의 분신과 가운데 공이 한 화면에 안정적으로 들어오도록 같은 축에서 살짝 줌인!
                Vector3 focus = _cloneShotCenter + _cloneShotToGoalDir * 0.8f + Vector3.up * 0.85f;
                desiredCamPos = new Vector3(
                    Mathf.Clamp(focus.x * 0.96f, -50.0f, 50.0f),
                    22.5f,
                    Mathf.Clamp(focus.z * 0.52f - 25.5f, -46.0f, -12.5f));
                desiredLookAt = focus;
                desiredFov = 27.0f;
                posLerpSpeed = 4.8f;
                lookLerpSpeed = 6.2f;
                fovLerpSpeed = 4.6f;
            }
            else if (_acrobaticZoomActive && _focusActor != null && _focusActor == playerTarget)
            {
                // 오버헤드킥 / 시저스 발리: 같은 축에서 부드럽게 살짝 줌인!
                Vector3 focus = Vector3.Lerp(_focusActor.position, bPos, 0.5f) + Vector3.up * 0.95f;
                desiredCamPos = new Vector3(
                    Mathf.Clamp(focus.x * 0.96f, -50.0f, 50.0f),
                    23.5f,
                    Mathf.Clamp(focus.z * 0.52f - 26.5f, -47.0f, -13.0f));
                desiredLookAt = focus;
                desiredFov = 27.5f;
                posLerpSpeed = 4.8f;
                lookLerpSpeed = 6.2f;
                fovLerpSpeed = 4.6f;
            }
            else if (_freeKickMode)
            {
                Vector3 focusPt = _freeKickHumanIsKicker ? Vector3.Lerp(pPos, _freeKickBallPos, 0.45f) : Vector3.Lerp(pPos, _freeKickBallPos, 0.35f);
                desiredCamPos = new Vector3(
                    Mathf.Clamp(focusPt.x * 0.96f, -50.0f, 50.0f),
                    24.0f,
                    Mathf.Clamp(focusPt.z * 0.52f - 27.0f, -47.5f, -13.5f));
                desiredLookAt = new Vector3(
                    Mathf.Clamp(focusPt.x, -52.5f, 52.5f),
                    0.75f,
                    Mathf.Clamp(focusPt.z * 0.88f, -33.5f, 31.0f));
                desiredFov = 29.0f;
                posLerpSpeed = 5.0f;
                lookLerpSpeed = 6.5f;
            }
            else
            {
                // 일반 인플레이: FIFA/FC 온라인 텔레 브로드캐스트 시야
                // 좌/우 골라인(±52.5m)과 하단 터치라인(-34m) 끝까지 막힘없이 충분히 따라가도록 이동 범위 확장
                // + 하단 사이드라인 접근 시 시선을 살짝 아래로 내려 미니맵·하단 이름표에 선수가 가리지 않도록 확보!
                float targetBlend = isAttackingPhase ? 0.28f : 0.38f;
                _broadcastFocusBlend = Mathf.Lerp(_broadcastFocusBlend, targetBlend, 1f - Mathf.Exp(-4.5f * dt));
                Vector3 camFocus = Vector3.Lerp(bPos, pPos, _broadcastFocusBlend);

                float nearBottomSafeOffset = Mathf.InverseLerp(-10.0f, -34.0f, camFocus.z) * -3.5f;
                float camX = Mathf.Clamp(camFocus.x * 0.98f, -51.5f, 51.5f);
                float camZ = Mathf.Clamp(camFocus.z * 0.56f + nearBottomSafeOffset * 0.65f - baseCamBackZ, -50.5f, -12.5f);
                desiredCamPos = new Vector3(camX, baseCamY, camZ);
                desiredLookAt = new Vector3(
                    Mathf.Clamp(camFocus.x, -53.5f, 53.5f),
                    0.55f,
                    Mathf.Clamp(camFocus.z * 0.92f + nearBottomSafeOffset, -35.5f, 32.0f)
                );

                if (_blitzDashFovTimer > 0f)
                    desiredFov = ThirdPersonSprintFov + 0.6f;
                else if (humanController != null && humanController.IsSprintingNow)
                    desiredFov = ThirdPersonSprintFov;
            }

            if (!_hasSmoothedCamPos)
            {
                _smoothedCamPos = desiredCamPos;
                _smoothedLookAt = desiredLookAt;
                _hasSmoothedCamPos = true;
            }
            else
            {
                _smoothedCamPos = Vector3.Lerp(_smoothedCamPos, desiredCamPos, 1f - Mathf.Exp(-posLerpSpeed * dt));
                _smoothedLookAt = Vector3.Lerp(_smoothedLookAt, desiredLookAt, 1f - Mathf.Exp(-lookLerpSpeed * dt));
            }

            Vector3 lookDir = _smoothedLookAt - _smoothedCamPos;
            if (lookDir.sqrMagnitude < 0.001f) lookDir = Vector3.forward;
            Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            _smoothedRot = Quaternion.Slerp(_smoothedRot, targetRot, 1f - Mathf.Exp(-lookLerpSpeed * dt));

            _currentFov = Mathf.Lerp(_currentFov, desiredFov, 1f - Mathf.Exp(-fovLerpSpeed * dt));
            if (_cam != null)
                _cam.fieldOfView = _currentFov;

            // 반복 스킬 사용 시에도 눈이 피로하지 않도록 중계 시점 충격 진동은 은은하고 묵직하게 절제
            Vector3 shakeOffset = Vector3.zero;
            if (_impactShakeTimer > 0f)
            {
                _impactShakeTimer -= dt;
                float decay = Mathf.Clamp01(_impactShakeTimer / _impactShakeDuration);
                decay *= decay;
                shakeOffset = Random.insideUnitSphere * (_impactShakeMagnitude * 0.12f * decay);
            }

            transform.position = _smoothedCamPos + shakeOffset;
            transform.rotation = _smoothedRot;
        }
    }
}
