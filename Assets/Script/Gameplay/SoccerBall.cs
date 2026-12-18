using System;
using Soccer3D.Data;
using Soccer3D.Visuals;
using UnityEngine;

namespace Soccer3D.Gameplay
{
    public struct ShotMetadata
    {
        public SoccerPlayerController shooter;
        public ShotType shotType;
        public ImpactVfxType vfxType;
        public PreferredFoot footUsed;
        public bool usedWeakFoot;
        public float shotQuality01;   // 스탯·주발 반영 종합 슛 퀄리티 (0~1.25)
        public float initialSpeedMps;
        public Vector3 targetPoint;
        public int targetTeamGoal;    // 1 = AI 골문(+X), -1 = 플레이어 골문(-X)
    }

    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class SoccerBall : MonoBehaviour
    {
        // 중계 시점 가독성과 실제 비율의 황금 균형을 맞춘 표준 매치볼 반지름 (직경 0.38m)
        public const float BallRadius = 0.19f;

        public Rigidbody Rb { get; private set; }
        public SphereCollider Col { get; private set; }
        public SoccerPlayerController CurrentOwner { get; private set; }
        public SoccerPlayerController LastTouchPlayer { get; private set; }
        public int LastTouchTeamSign { get; private set; } // +1 = 블루(우리 팀), -1 = 레드(상대 팀) — 스로인·코너킥·골킥 판별용!
        public bool HasCrossedOutOfPlayLine { get; private set; }
        public Vector3 LastOutOfPlayCrossingPos { get; private set; }
        public ShotMetadata LastShot { get; private set; }
        public bool IsSuperShotActive { get; private set; }
        public bool IsLockedForCinematic { get; set; }
        public bool SuppressHelperBeacon { get; set; }
        public bool IsHeldByGoalkeeper { get; private set; }
        public bool HasSettledOnGroundAfterLastKick { get; private set; } = true;
        public Vector3 SimulatedDribbleVelocity { get; private set; }
        public Vector3 EffectiveVelocity => CurrentOwner != null
            ? SimulatedDribbleVelocity
            : (Rb != null ? Rb.linearVelocity : _looseVelocityFallback);

        public float GrassRollingDragCoeff { get; set; } = 0.40f;
        public float FarGrassRollingDragCoeff { get; set; } = 0.86f;
        public float AirDragCoeff { get; set; } = 0.14f;
        public float GroundRestitution { get; set; } = 0.48f;

        public bool IsAttackingTeamInFlight(int teamSign)
        {
            return CurrentOwner == null
                && !IsHeldByGoalkeeper
                && teamSign != 0
                && LastTouchTeamSign == teamSign
                && !HasSettledOnGroundAfterLastKick;
        }

        public event Action<ShotMetadata> OnShotLaunched;
        public event Action<Vector3> OnBallBounced;
        public event Action<SoccerPlayerController> OnOwnerChanged;

        private Vector3 _magnusLateralAccel;
        private float _magnusTimer;
        private float _pickupLockoutTimer;
        private float _lockoutTickBalance;
        private SoccerPlayerController _lockedOutPlayer;
        private float _secondaryPickupLockoutTimer;
        private SoccerPlayerController _secondaryLockedOutPlayer;
        private Vector3 _lastKickOrigin;
        private float _timeSinceKickRelease;
        private float _selfBodyCollisionIgnoreTimer;
        private float _groundSettledTimer;
        private bool _wasAirborneSinceRelease;
        private bool _physicsConfigured;
        private Vector3 _looseVelocityFallback;
        private Vector3 _prevLoosePos;
        private bool _hasPrevLoosePos;

        public int TotalPlayerBodyCollisions { get; private set; }
        public event Action<SoccerPlayerController, Vector3, Vector3> OnPlayerBodyCollision;

        // 원거리 1인칭 식별용 상단 3D 화살표 비콘 및 볼 재질
        private Material _ballMaterial;
        private Transform _overheadBeaconRoot;

        public Vector3 ActiveCurveAcceleration => _magnusTimer > 0f ? _magnusLateralAccel : Vector3.zero;
        public float RemainingCurveTime => Mathf.Max(0f, _magnusTimer);
        public float HeightAboveGround => Mathf.Max(0f, transform.position.y - BallRadius);
        public bool IsAirborne => HeightAboveGround >= 0.48f;

        public void EnsurePhysicsComponents()
        {
            if (Rb == null)
                Rb = GetComponent<Rigidbody>();
            if (Col == null)
                Col = GetComponent<SphereCollider>();

            if (Col != null)
            {
                Col.radius = BallRadius;
                if (Col.sharedMaterial == null)
                {
                    PhysicsMaterial ballMat = new PhysicsMaterial("SoccerBallMat")
                    {
                        bounciness = 0.52f,
                        dynamicFriction = 0.24f,
                        staticFriction = 0.28f,
                        frictionCombine = PhysicsMaterialCombine.Average,
                        bounceCombine = PhysicsMaterialCombine.Average
                    };
                    Col.sharedMaterial = ballMat;
                }
            }

            if (Rb != null && !_physicsConfigured)
            {
                _physicsConfigured = true;
                Rb.mass = 0.43f;
                Rb.linearDamping = 0.22f;
                Rb.angularDamping = 0.45f;
                Rb.interpolation = RigidbodyInterpolation.Interpolate;
                Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                Rb.maxAngularVelocity = 45f;
            }
        }

        private static bool IsFinite(Vector3 v)
        {
            return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        }

        private void Awake()
        {
            EnsurePhysicsComponents();
        }

        public void BuildVisuals()
        {
            Renderer r = GetComponent<Renderer>();
            if (r == null)
            {
                GameObject meshObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                meshObj.name = "BallVisual";
                Collider c = meshObj.GetComponent<Collider>();
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
                meshObj.transform.SetParent(transform, false);
                meshObj.transform.localPosition = Vector3.zero;
                meshObj.transform.localScale = Vector3.one * (BallRadius * 2f);
                r = meshObj.GetComponent<Renderer>();
            }

            // 클래식 흑백 매치볼 PBR 머티리얼
            Material mat = MaterialHelper.CreateLitMaterial(
                Color.white,
                smoothness: 0.62f,
                metallic: 0.04f,
                emissionHdr: new Color(0.03f, 0.03f, 0.03f)
            );
            Texture2D ballTex = MaterialHelper.GetSoccerBallTexture();
            mat.mainTexture = ballTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", ballTex);
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            _ballMaterial = mat;


            // 105m 대형 구장 1인칭 시점에서도 멀리 있는 공 위치를 한눈에 알려주는 공중 3D 화살표 비콘 (▼)
            if (_overheadBeaconRoot == null)
            {
                GameObject beaconObj = new GameObject("BallOverheadBeacon3D");
                _overheadBeaconRoot = beaconObj.transform;

                Material beaconGlow = MaterialHelper.CreateHdrUnlitMaterial(new Color(1.0f, 0.86f, 0.16f), 2.8f);
                Material stemGlow = MaterialHelper.CreateHdrUnlitMaterial(new Color(0.35f, 0.92f, 1.0f), 2.2f);

                CreateBeaconBar("ChevronLeft", _overheadBeaconRoot,
                    new Vector3(-0.17f, 0.22f, 0f), new Vector3(0.11f, 0.52f, 0.08f), Quaternion.Euler(0f, 0f, 36f), beaconGlow);
                CreateBeaconBar("ChevronRight", _overheadBeaconRoot,
                    new Vector3(0.17f, 0.22f, 0f), new Vector3(0.11f, 0.52f, 0.08f), Quaternion.Euler(0f, 0f, -36f), beaconGlow);
                CreateBeaconBar("VerticalStem", _overheadBeaconRoot,
                    new Vector3(0f, -0.35f, 0f), new Vector3(0.045f, 0.55f, 0.045f), Quaternion.identity, stemGlow);
            }
        }

        private static void CreateBeaconBar(string name, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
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
        }

        private void OnDestroy()
        {

            if (_overheadBeaconRoot != null)
            {
                if (Application.isPlaying) Destroy(_overheadBeaconRoot.gameObject);
                else DestroyImmediate(_overheadBeaconRoot.gameObject);
            }
        }

        private void Update()
        {
            Vector3 p = transform.position;
            Camera cam = Camera.main;
            float camDist = cam != null ? Vector3.Distance(cam.transform.position, p) : 15f;
            bool isPossessed = CurrentOwner != null;
            bool isHumanPossessing = isPossessed && !CurrentOwner.isAI;

            if (_ballMaterial != null)
            {
                if (_ballMaterial.HasProperty("_EmissionColor"))
                    _ballMaterial.SetColor("_EmissionColor", new Color(0.03f, 0.03f, 0.03f));
            }

            if (_overheadBeaconRoot != null)
            {
                // 내 발밑(6.5m 이내)이거나 지연 오프사이드/VAR 중에는 공 보조 비콘을 숨김!
                bool showBeacon = !SuppressHelperBeacon && camDist > 6.5f;
                if (_overheadBeaconRoot.gameObject.activeSelf != showBeacon)
                    _overheadBeaconRoot.gameObject.SetActive(showBeacon);

                if (showBeacon)
                {
                    float distFactor = Mathf.InverseLerp(6.5f, 68f, camDist);
                    float bob = Mathf.Sin(Time.unscaledTime * 5.2f) * 0.18f;
                    float hoverY = Mathf.Lerp(2.15f, 4.4f, distFactor) + bob;
                    _overheadBeaconRoot.position = p + Vector3.up * hoverY;

                    float s = Mathf.Lerp(0.75f, 2.85f, distFactor);
                    _overheadBeaconRoot.localScale = new Vector3(s, s, s);

                    if (cam != null)
                    {
                        Vector3 toCam = cam.transform.position - _overheadBeaconRoot.position;
                        toCam.y = 0f;
                        if (toCam.sqrMagnitude > 0.01f)
                            _overheadBeaconRoot.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                    }
                }
            }
        }

        public void SyncDribbleState(Vector3 worldPos, Vector3 planarVelocity, float spinBurst = 0f, float dt = 0f)
        {
            if (!IsFinite(worldPos) || !IsFinite(planarVelocity))
                return;
            if (!float.IsFinite(dt) || dt < 0f) dt = 0f;
            if (dt > 0f)
                TickPickupLockoutFromDribble(dt);
            if (!float.IsFinite(spinBurst)) spinBurst = 0f;

            EnsurePhysicsComponents();

            transform.position = worldPos;
            if (Rb != null)
                Rb.position = worldPos;

            Vector3 planar = new Vector3(planarVelocity.x, 0f, planarVelocity.z);
            SimulatedDribbleVelocity = planar;
            _looseVelocityFallback = planar;

            float speed = planar.magnitude;
            if (dt > 0f && (speed > 0.03f || Mathf.Abs(spinBurst) > 0.01f))
            {
                Vector3 rollAxis = speed > 0.03f
                    ? Vector3.Cross(Vector3.up, planar.normalized)
                    : transform.right;
                float rollDeg = (speed / BallRadius) * Mathf.Rad2Deg * dt + spinBurst * dt * Mathf.Rad2Deg;
                if (float.IsFinite(rollDeg) && rollAxis.sqrMagnitude > 0.0001f)
                    transform.Rotate(rollAxis.normalized, rollDeg, Space.World);
            }
        }

        private void TickPickupLockoutDirect(float dt)
        {
            if ((_pickupLockoutTimer <= 0f && _secondaryPickupLockoutTimer <= 0f) || !float.IsFinite(dt) || dt <= 0f)
                return;

            if (_pickupLockoutTimer > 0f)
            {
                _pickupLockoutTimer = Mathf.Max(0f, _pickupLockoutTimer - dt);
                if (_pickupLockoutTimer <= 0f)
                    _lockedOutPlayer = null;
            }
            if (_secondaryPickupLockoutTimer > 0f)
            {
                _secondaryPickupLockoutTimer = Mathf.Max(0f, _secondaryPickupLockoutTimer - dt);
                if (_secondaryPickupLockoutTimer <= 0f)
                    _secondaryLockedOutPlayer = null;
            }
            if (_pickupLockoutTimer <= 0f && _secondaryPickupLockoutTimer <= 0f)
                _lockoutTickBalance = 0f;
        }

        private void TickPickupLockoutFromFixed(float dt)
        {
            if ((_pickupLockoutTimer <= 0f && _secondaryPickupLockoutTimer <= 0f) || !float.IsFinite(dt) || dt <= 0f)
            {
                _lockoutTickBalance = 0f;
                return;
            }

            float effectiveDt = dt;
            if (_lockoutTickBalance < 0f)
            {
                float pay = Mathf.Min(effectiveDt, -_lockoutTickBalance);
                _lockoutTickBalance += pay;
                effectiveDt -= pay;
            }

            if (effectiveDt > 0f)
            {
                if (_pickupLockoutTimer > 0f)
                    _pickupLockoutTimer = Mathf.Max(0f, _pickupLockoutTimer - effectiveDt);
                if (_secondaryPickupLockoutTimer > 0f)
                    _secondaryPickupLockoutTimer = Mathf.Max(0f, _secondaryPickupLockoutTimer - effectiveDt);
                _lockoutTickBalance = CurrentOwner != null
                    ? Mathf.Min(0.05f, _lockoutTickBalance + effectiveDt)
                    : 0f;
            }

            if (_pickupLockoutTimer <= 0f)
                _lockedOutPlayer = null;
            if (_secondaryPickupLockoutTimer <= 0f)
                _secondaryLockedOutPlayer = null;
            if (_pickupLockoutTimer <= 0f && _secondaryPickupLockoutTimer <= 0f)
                _lockoutTickBalance = 0f;
        }

        private void TickPickupLockoutFromDribble(float dt)
        {
            if ((_pickupLockoutTimer <= 0f && _secondaryPickupLockoutTimer <= 0f) || !float.IsFinite(dt) || dt <= 0f)
            {
                _lockoutTickBalance = 0f;
                return;
            }

            float effectiveDt = dt;
            if (_lockoutTickBalance > 0f)
            {
                float pay = Mathf.Min(effectiveDt, _lockoutTickBalance);
                _lockoutTickBalance -= pay;
                effectiveDt -= pay;
            }

            if (effectiveDt > 0f)
            {
                if (_pickupLockoutTimer > 0f)
                    _pickupLockoutTimer = Mathf.Max(0f, _pickupLockoutTimer - effectiveDt);
                if (_secondaryPickupLockoutTimer > 0f)
                    _secondaryPickupLockoutTimer = Mathf.Max(0f, _secondaryPickupLockoutTimer - effectiveDt);
                _lockoutTickBalance = Mathf.Max(-0.05f, _lockoutTickBalance - effectiveDt);
            }

            if (_pickupLockoutTimer <= 0f)
                _lockedOutPlayer = null;
            if (_secondaryPickupLockoutTimer <= 0f)
                _secondaryLockedOutPlayer = null;
            if (_pickupLockoutTimer <= 0f && _secondaryPickupLockoutTimer <= 0f)
                _lockoutTickBalance = 0f;
        }

        private void FixedUpdate()
        {
            TickPickupLockoutFromFixed(Time.fixedDeltaTime);
            StepLooseBallPhysics(Time.fixedDeltaTime, integrateKinematics: false);
        }

        public void StepLooseBallPhysics(float dt, bool integrateKinematics = false)
        {
            if (!float.IsFinite(dt) || dt <= 0f)
                return;

            if (dt > 0.05f)
            {
                const float maxSubStep = 0.02f;
                const int maxSteps = 25;
                float clampedDt = Mathf.Min(dt, maxSubStep * maxSteps);
                int steps = Mathf.Clamp(Mathf.CeilToInt(clampedDt / maxSubStep), 1, maxSteps);
                float subDt = clampedDt / steps;
                for (int i = 0; i < steps; i++)
                    StepLooseBallPhysicsInternal(subDt, integrateKinematics);
                return;
            }

            StepLooseBallPhysicsInternal(dt, integrateKinematics);
        }

        private void StepLooseBallPhysicsInternal(float dt, bool integrateKinematics)
        {
            if (integrateKinematics)
                TickPickupLockoutDirect(dt);
            if (CurrentOwner != null || IsLockedForCinematic || IsHeldByGoalkeeper)
                return;

            EnsurePhysicsComponents();
            if (!integrateKinematics && (Rb == null || Rb.isKinematic))
                return;

            Vector3 p = transform.position;
            if (!IsFinite(p))
            {
                p = new Vector3(0f, BallRadius, 0f);
                transform.position = p;
            }
            Vector3 prevLooseStepPos = _hasPrevLoosePos ? _prevLoosePos : p;

            Vector3 vel = (Rb != null && !Rb.isKinematic) ? Rb.linearVelocity : _looseVelocityFallback;
            if (!IsFinite(vel))
                vel = Vector3.zero;

            // 감아차기 / 무회전 등 마그누스 커브 가속도 적용
            if (_magnusTimer > 0f && IsFinite(_magnusLateralAccel))
            {
                float activeDt = Mathf.Min(dt, _magnusTimer);
                _magnusTimer -= dt;
                if (integrateKinematics)
                    vel += _magnusLateralAccel * activeDt;
                else if (Rb != null)
                {
                    float fixedDt = Time.fixedDeltaTime > 1e-4f ? Time.fixedDeltaTime : dt;
                    Rb.AddForce(_magnusLateralAccel * (activeDt / fixedDt), ForceMode.Acceleration);
                }
            }
            else if (_magnusTimer > 0f)
            {
                _magnusTimer = Mathf.Max(0f, _magnusTimer - dt);
            }

            // 공이 킥 지점에서 멀리 날아갈수록(특히 장거리·하프라인 뒤 슈팅) 공기저항으로 속도가 점점 줄어들도록 감속 적용!
            float travelDist = Vector2.Distance(
                new Vector2(p.x, p.z),
                new Vector2(_lastKickOrigin.x, _lastKickOrigin.z));

            if (_magnusTimer <= 0f && travelDist > 26.0f && vel.sqrMagnitude > 2.25f)
            {
                float distRatio = Mathf.InverseLerp(26.0f, 58.0f, travelDist);
                float progressiveDecel = Mathf.Lerp(0.16f, 1.38f, distRatio * distRatio);
                float decay = Mathf.Exp(-progressiveDecel * dt);
                vel.x *= decay;
                vel.z *= decay;
            }

            // dt-독립 지수형 잔디 구름 감속 / 공중 공기저항
            float heightAboveGround = Mathf.Max(0f, p.y - BallRadius);
            if (heightAboveGround < 0.06f && vel.sqrMagnitude > 0.0004f)
            {
                float dragCoeff = travelDist > 28.0f ? FarGrassRollingDragCoeff : GrassRollingDragCoeff;
                float rollDecay = Mathf.Exp(-Mathf.Max(0f, dragCoeff) * dt);
                vel.x *= rollDecay;
                vel.z *= rollDecay;
            }
            else if (integrateKinematics && heightAboveGround >= 0.06f && vel.sqrMagnitude > 0.0004f)
            {
                float airDecay = Mathf.Exp(-Mathf.Max(0f, AirDragCoeff) * dt);
                vel *= airDecay;
            }

            bool posAdjusted = false;
            if (integrateKinematics)
            {
                if (p.y > BallRadius + 0.0005f || vel.y > 0f)
                    vel.y += -9.81f * dt;

                p += vel * dt;
                posAdjusted = true;

                if (p.y <= BallRadius)
                {
                    p.y = BallRadius;
                    if (vel.y < -0.25f)
                        vel.y = -vel.y * Mathf.Clamp01(GroundRestitution);
                    else if (vel.y < 0f)
                        vel.y = 0f;
                }

                Vector3 rollPlanar = new Vector3(vel.x, 0f, vel.z);
                float rollSpeed = rollPlanar.magnitude;
                if (rollSpeed > 0.02f)
                {
                    Vector3 rollAxis = Vector3.Cross(Vector3.up, rollPlanar.normalized);
                    if (rollAxis.sqrMagnitude > 0.0001f)
                        transform.Rotate(rollAxis, (rollSpeed / BallRadius) * Mathf.Rad2Deg * dt, Space.World);
                }
            }

            heightAboveGround = Mathf.Max(0f, p.y - BallRadius);

            // 루즈볼 경과 타이머와 자기 몸통 충돌 면제 타이머는 바닥 안착 여부와 무관하게 항상 누적
            _timeSinceKickRelease += dt;
            if (_selfBodyCollisionIgnoreTimer > 0f)
                _selfBodyCollisionIgnoreTimer = Mathf.Max(0f, _selfBodyCollisionIgnoreTimer - dt);

            // 공격팀 발에서 공이 떨어진 뒤 완전히 바닥에 떨어져 안착했는지(또는 땅볼 전개 종료) 실시간 판정!
            if (!HasSettledOnGroundAfterLastKick)
            {
                float planarSpd = new Vector2(vel.x, vel.z).magnitude;
                if (heightAboveGround > 0.22f || vel.y > 0.80f)
                    _wasAirborneSinceRelease = true;

                bool flatOnGround = heightAboveGround <= 0.08f && Mathf.Abs(vel.y) <= 0.35f;
                if (flatOnGround)
                {
                    if (_wasAirborneSinceRelease)
                    {
                        _groundSettledTimer += dt;
                        if (_groundSettledTimer >= 0.18f)
                            HasSettledOnGroundAfterLastKick = true;
                    }
                    else
                    {
                        // 땅볼 패스/치달은 공이 힘 있게 굴러가는 초반(최대 1.15초 & 속도 > 4.2m/s)에만 공격 키 유지 후 바닥 안착 처리!
                        if (planarSpd <= 4.2f || _timeSinceKickRelease >= 1.15f)
                            HasSettledOnGroundAfterLastKick = true;
                    }
                }
                else
                {
                    _groundSettledTimer = 0f;
                }
            }

            // 경기장 이탈 방지 안전망 (바닥/천장 및 터치라인·골라인 밖 끼임 완벽 차단!)
            if (p.y < BallRadius * 0.85f)
            {
                p.y = BallRadius;
                posAdjusted = true;
                if (vel.y < 0f)
                    vel.y = -vel.y * Mathf.Clamp01(GroundRestitution);
            }
            else if (p.y > 33.0f)
            {
                p.y = 33.0f;
                posAdjusted = true;
                if (vel.y > 0f)
                    vel.y = -vel.y * 0.45f;
            }

            // 선수 몸통 3D 캡슐과 공(스윕 경로) 충돌 판정: 슛·패스·루즈볼이 선수를 유령처럼 뚫고 지나가지 않도록 차단/반사!
            ResolveLooseBallPlayerBodyCollisions(prevLooseStepPos, ref p, ref vel, ref posAdjusted);

            // FIFA Law 9: 물리 스텝 중 고속 슈팅/패스가 터치라인이나 골라인(골문 바깥)을 완전히 넘은 순간을 즉시 래치!
            // (외곽 광고판에 맞고 안으로 튕겨 들어오더라도 Update()에서 스로인/코너킥/골킥을 100% 판정하도록 보장)
            if (!HasCrossedOutOfPlayLine)
            {
                bool strictInGoalOpening = Mathf.Abs(p.z) < (ShotCalculator.GoalHalfWidth - 0.04f)
                                        && p.y < (ShotCalculator.GoalHeight - 0.04f);
                bool crossedTouchline = Mathf.Abs(p.z) >= (ShotCalculator.PitchHalfWidth + BallRadius);
                bool crossedGoallineOut = !strictInGoalOpening
                                       && Mathf.Abs(p.x) >= (ShotCalculator.PitchHalfLength + BallRadius);
                if (crossedTouchline || crossedGoallineOut)
                {
                    HasCrossedOutOfPlayLine = true;
                    LastOutOfPlayCrossingPos = p;
                }
            }

            // 1) 좌우 광고판(터치라인 바깥 +2.65m) 이탈 방지: 공이 터치라인을 완전히 넘어 스로인 아웃될 수 있도록 허용하고 광고판 앞에서만 바운스!
            float maxZ = ShotCalculator.PitchHalfWidth + 2.65f;
            if (Mathf.Abs(p.z) > maxZ)
            {
                float signZ = Mathf.Sign(p.z);
                p.z = signZ * maxZ;
                posAdjusted = true;
                if (vel.z * signZ >= -0.5f)
                {
                    vel.z = -signZ * Mathf.Max(Mathf.Abs(vel.z) * 0.48f, 1.4f);
                }
            }

            // 2) 양쪽 엔드라인 광고판(골라인 바깥 +3.15m) 이탈 방지: 공이 골라인을 넘어 코너킥/골킥 아웃될 수 있도록 허용!
            bool inGoalMouth = Mathf.Abs(p.z) < (ShotCalculator.GoalHalfWidth - 0.08f)
                            && p.y < (ShotCalculator.GoalHeight + 0.12f);
            float maxX = ShotCalculator.PitchHalfLength + 3.15f;
            if (!inGoalMouth && Mathf.Abs(p.x) > maxX)
            {
                float signX = Mathf.Sign(p.x);
                p.x = signX * maxX;
                posAdjusted = true;
                if (vel.x * signX >= -0.5f)
                {
                    vel.x = -signX * Mathf.Max(Mathf.Abs(vel.x) * 0.45f, 1.4f);
                }
            }

            if (posAdjusted && IsFinite(p))
            {
                transform.position = p;
                if (Rb != null && !Rb.isKinematic)
                    Rb.position = p;
            }

            if (!IsFinite(vel))
                vel = Vector3.zero;

            _looseVelocityFallback = vel;
            _prevLoosePos = p;
            _hasPrevLoosePos = true;
            if (Rb != null && !Rb.isKinematic)
            {
                if (!integrateKinematics)
                    Rb.linearDamping = heightAboveGround < 0.06f ? 0f : 0.22f;
                Rb.linearVelocity = vel;
                Vector3 planarVel = new Vector3(vel.x, 0f, vel.z);
                if (heightAboveGround < 0.06f && planarVel.sqrMagnitude > 0.0025f)
                {
                    Rb.angularVelocity = Vector3.Cross(Vector3.up, planarVel) / BallRadius;
                }
            }
        }

        private static void SegmentToSegmentClosestPoints(
            Vector3 p1, Vector3 q1,
            Vector3 p2, Vector3 q2,
            out Vector3 c1, out Vector3 c2)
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
                c1 = p1;
                c2 = p2;
                return;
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
        }

        private void ResolveLooseBallPlayerBodyCollisions(Vector3 prevPos, ref Vector3 p, ref Vector3 vel, ref bool posAdjusted)
        {
            var players = SoccerPlayerController.ActiveBodyColliders;
            int count = players.Count;
            if (count == 0)
                return;

            for (int i = 0; i < count; i++)
            {
                SoccerPlayerController pCtrl = players[i];
                if (pCtrl == null || !pCtrl.CanParticipateInLooseBallBodyCollision(this))
                    continue;
                if (pCtrl == LastTouchPlayer && _selfBodyCollisionIgnoreTimer > 0f)
                    continue;

                Vector3 basePos = pCtrl.BodyCollisionBasePos;
                float bodyRadius = pCtrl.BodyCollisionRadius;
                float hitRadius = bodyRadius + BallRadius;
                Vector3 capA = basePos + Vector3.up * BallRadius;
                Vector3 capB = basePos + Vector3.up * Mathf.Max(BallRadius + 0.10f, pCtrl.BodyCollisionHeight - 0.15f);

                SegmentToSegmentClosestPoints(prevPos, p, capA, capB, out Vector3 ptBall, out Vector3 ptPlayer);
                Vector3 delta = ptBall - ptPlayer;
                float dist = delta.magnitude;
                if (dist >= hitRadius)
                    continue;

                Vector3 n;
                if (dist > 1e-4f)
                {
                    n = delta / dist;
                }
                else
                {
                    Vector3 fallback = prevPos - ptPlayer;
                    fallback.y = 0f;
                    if (fallback.sqrMagnitude > 1e-4f)
                    {
                        n = fallback.normalized;
                    }
                    else
                    {
                        Vector3 relV = vel - pCtrl.PlanarVelocity;
                        n = relV.sqrMagnitude > 1e-4f ? -relV.normalized : pCtrl.transform.forward;
                    }
                }

                if (ptBall.y < basePos.y + pCtrl.BodyCollisionHeight - 0.28f)
                {
                    Vector3 horizN = new Vector3(n.x, 0f, n.z);
                    if (horizN.sqrMagnitude > 1e-4f)
                    {
                        n = new Vector3(n.x, Mathf.Clamp(n.y, -0.18f, 0.20f), n.z).normalized;
                    }
                    else
                    {
                        Vector3 fwdXZ = new Vector3(pCtrl.transform.forward.x, 0f, pCtrl.transform.forward.z);
                        n = fwdXZ.sqrMagnitude > 1e-4f ? fwdXZ.normalized : Vector3.right;
                    }
                }

                Vector3 pVel = pCtrl.PlanarVelocity;
                Vector3 vRel = vel - pVel;
                float vDotN = Vector3.Dot(vRel, n);
                float hitHeight = Mathf.Max(0f, ptBall.y - BallRadius);
                bool canTrap = pCtrl.CanCleanlyTrapLooseBall(this, vel.magnitude, hitHeight)
                    && ptBall.y <= basePos.y + 0.65f
                    && !IsSuperShotActive;

                if (canTrap)
                {
                    // 트래핑 직전 선수를 관통해 뒤로 빠져나가지 않도록 전면 경계에 안착·감속
                    Vector3 placed = ptPlayer + n * hitRadius;
                    placed.y = Mathf.Max(BallRadius, p.y);
                    p = placed;
                    posAdjusted = true;
                    if (vDotN < 0f)
                        vel = Vector3.Lerp(vel, pVel, 0.55f);
                    break;
                }

                // 물리 바디 충돌 반사: 슛/블로킹/공중몸통 충돌 시 캡슐 밖으로 밀어내고 반사
                Vector3 resolved = ptPlayer + n * (hitRadius + 0.015f);
                if (resolved.y < BallRadius)
                    resolved.y = BallRadius;
                p = resolved;
                posAdjusted = true;

                float incomingSpd = vel.magnitude;
                float incomingVelY = vel.y;
                if (vDotN < 0f)
                {
                    float normalImpactSpd = -vDotN;
                    float restitution = incomingSpd > 14f ? 0.52f : 0.42f;
                    Vector3 vN = n * vDotN;
                    Vector3 vT = vRel - vN;
                    vel = pVel + vT * 0.78f - vN * restitution;
                    if (ptBall.y < basePos.y + 0.55f && normalImpactSpd > 10f)
                    {
                        float gentleHop = Mathf.Min(1.05f, (normalImpactSpd - 10f) * 0.055f);
                        vel.y = Mathf.Max(vel.y, gentleHop);
                    }
                    if (ptBall.y <= basePos.y + BallRadius + 0.18f && incomingVelY <= 0.35f)
                        vel.y = Mathf.Min(vel.y, 1.15f);
                }

                float playerNormalApproach = Mathf.Max(0f, Vector3.Dot(pVel, n));
                if (playerNormalApproach > 0.35f)
                {
                    float pushMin = playerNormalApproach * 1.05f;
                    float curAlongN = Vector3.Dot(vel, n);
                    if (curAlongN < pushMin)
                    {
                        Vector3 pushN = new Vector3(n.x, Mathf.Clamp(n.y, -0.10f, 0.12f), n.z);
                        if (pushN.sqrMagnitude > 1e-4f)
                            pushN.Normalize();
                        else
                            pushN = n;
                        vel += pushN * (pushMin - curAlongN);
                    }
                }

                LastTouchPlayer = pCtrl;
                LastTouchTeamSign = pCtrl.attackingGoalSign;
                IsSuperShotActive = false;
                _magnusTimer = 0f;
                _magnusLateralAccel = Vector3.zero;
                _lastKickOrigin = p;
                MarkBallReleasedForFlight(forceAirborne: vel.y > 0.85f || p.y > BallRadius + 0.22f);

                TotalPlayerBodyCollisions++;
                Vector3 contactPoint = ptPlayer + n * bodyRadius;
                OnPlayerBodyCollision?.Invoke(pCtrl, contactPoint, vel);
                OnBallBounced?.Invoke(contactPoint);

                if (incomingSpd > 20f && pCtrl.isActiveAndEnabled)
                {
                    Vector3 knockDir = -new Vector3(n.x, 0f, n.z);
                    if (knockDir.sqrMagnitude > 0.001f)
                        pCtrl.ApplyBriefStumble(knockDir.normalized * 1.1f, 0.10f);
                }
                break;
            }
        }

        public void ApplyAdditionalPickupLockout(SoccerPlayerController player, float lockoutSeconds)
        {
            if (player == null || !float.IsFinite(lockoutSeconds) || lockoutSeconds <= 0f)
                return;
            if (_lockedOutPlayer == player)
            {
                _pickupLockoutTimer = Mathf.Max(_pickupLockoutTimer, lockoutSeconds);
                return;
            }
            _secondaryLockedOutPlayer = player;
            _secondaryPickupLockoutTimer = Mathf.Max(_secondaryPickupLockoutTimer, lockoutSeconds);
        }

        public bool CanBeClaimedBy(SoccerPlayerController player)
        {
            if (player == null) return false;
            if (IsLockedForCinematic || IsHeldByGoalkeeper) return false;
            if (_pickupLockoutTimer > 0f && _lockedOutPlayer == player)
                return false;
            if (_secondaryPickupLockoutTimer > 0f && _secondaryLockedOutPlayer == player)
                return false;
            if (IsSuperShotActive && EffectiveVelocity.magnitude > 15f && _magnusTimer > 0.15f && player == LastTouchPlayer)
                return false;
            return true;
        }

        private void SetKinematicForOwnership(bool owned)
        {
            if (Rb == null) return;

            if (owned)
            {
                if (!Rb.isKinematic)
                {
                    Rb.linearVelocity = Vector3.zero;
                    Rb.angularVelocity = Vector3.zero;
                }
                Rb.isKinematic = true;
                Rb.interpolation = RigidbodyInterpolation.None;
            }
            else
            {
                Rb.isKinematic = false;
                Rb.interpolation = RigidbodyInterpolation.Interpolate;
                Rb.linearDamping = HeightAboveGround < 0.06f ? 0f : 0.22f;
                Rb.position = transform.position;
            }
        }

        public void ClearOutOfPlayLatch()
        {
            HasCrossedOutOfPlayLine = false;
            LastOutOfPlayCrossingPos = Vector3.zero;
        }

        private void MarkBallReleasedForFlight(bool forceAirborne = false)
        {
            HasSettledOnGroundAfterLastKick = false;
            _timeSinceKickRelease = 0f;
            _selfBodyCollisionIgnoreTimer = LastTouchPlayer != null ? 0.12f : 0f;
            _groundSettledTimer = 0f;
            _wasAirborneSinceRelease = forceAirborne || HeightAboveGround > 0.22f;
        }

        private void ClearBallFlightState()
        {
            HasSettledOnGroundAfterLastKick = true;
            _timeSinceKickRelease = 0f;
            _selfBodyCollisionIgnoreTimer = 0f;
            _groundSettledTimer = 0f;
            _wasAirborneSinceRelease = false;
        }

        public void SetKeeperHoldLock(bool locked, bool heldInHands = false)
        {
            EnsurePhysicsComponents();
            if (locked)
            {
                CurrentOwner = null;
                IsLockedForCinematic = true;
                IsHeldByGoalkeeper = heldInHands;
                IsSuperShotActive = false;
                HasCrossedOutOfPlayLine = false;
                _magnusTimer = 0f;
                _magnusLateralAccel = Vector3.zero;
                SimulatedDribbleVelocity = Vector3.zero;
                _looseVelocityFallback = Vector3.zero;
                _hasPrevLoosePos = false;
                ClearBallFlightState();
                SetKinematicForOwnership(true);
            }
            else
            {
                IsLockedForCinematic = false;
                IsHeldByGoalkeeper = false;
                HasCrossedOutOfPlayLine = false;
                MarkBallReleasedForFlight();
                SetKinematicForOwnership(false);
            }
        }

        public void NotifyExternalTeamTouch(int teamAttackSign)
        {
            if (teamAttackSign != 0)
            {
                LastTouchTeamSign = teamAttackSign > 0 ? 1 : -1;
                MarkBallReleasedForFlight();
            }
        }

        public void SetOwner(SoccerPlayerController newOwner)
        {
            if (newOwner != null && IsHeldByGoalkeeper)
                return;

            EnsurePhysicsComponents();
            SoccerPlayerController prevOwner = CurrentOwner;
            CurrentOwner = newOwner;
            if (newOwner != null)
            {
                IsLockedForCinematic = false;
                IsHeldByGoalkeeper = false;
                if (newOwner == _lockedOutPlayer || _pickupLockoutTimer <= 0f)
                {
                    _lockedOutPlayer = null;
                    _pickupLockoutTimer = 0f;
                }
                if (newOwner == _secondaryLockedOutPlayer || _secondaryPickupLockoutTimer <= 0f)
                {
                    _secondaryLockedOutPlayer = null;
                    _secondaryPickupLockoutTimer = 0f;
                }
                if (_pickupLockoutTimer <= 0f && _secondaryPickupLockoutTimer <= 0f)
                    _lockoutTickBalance = 0f;
                LastTouchPlayer = newOwner;
                LastTouchTeamSign = newOwner.attackingGoalSign;
                IsSuperShotActive = false;
                _magnusTimer = 0f;
                _magnusLateralAccel = Vector3.zero;
                if (newOwner != prevOwner)
                    SimulatedDribbleVelocity = Vector3.zero;
                _looseVelocityFallback = Vector3.zero;
                _hasPrevLoosePos = false;
                ClearBallFlightState();
                SetKinematicForOwnership(true);
            }
            else
            {
                SimulatedDribbleVelocity = Vector3.zero;
                _prevLoosePos = transform.position;
                _hasPrevLoosePos = true;
                SetKinematicForOwnership(false);
            }

            if (newOwner != prevOwner)
                OnOwnerChanged?.Invoke(newOwner);
        }

        public void ReleaseFromOwner(SoccerPlayerController previousOwner, float lockoutSeconds = 0.25f)
        {
            if (IsHeldByGoalkeeper)
                return;

            EnsurePhysicsComponents();
            if (CurrentOwner == previousOwner)
                CurrentOwner = null;

            SetKinematicForOwnership(false);

            LastTouchPlayer = previousOwner;
            if (previousOwner != null)
                LastTouchTeamSign = previousOwner.attackingGoalSign;
            IsSuperShotActive = false;
            _magnusTimer = 0f;
            _magnusLateralAccel = Vector3.zero;
            SimulatedDribbleVelocity = Vector3.zero;
            float safeLockout = float.IsFinite(lockoutSeconds) ? Mathf.Max(0f, lockoutSeconds) : 0f;
            _pickupLockoutTimer = safeLockout;
            _lockedOutPlayer = _pickupLockoutTimer > 0f ? previousOwner : null;
            _secondaryLockedOutPlayer = null;
            _secondaryPickupLockoutTimer = 0f;
            _lockoutTickBalance = 0f;
            _lastKickOrigin = transform.position;
            _prevLoosePos = transform.position;
            _hasPrevLoosePos = true;
            MarkBallReleasedForFlight();
        }

        public void ReleaseWithMomentum(SoccerPlayerController previousOwner, Vector3 releaseVelocity, float lockoutSeconds = 0.25f)
        {
            if (IsHeldByGoalkeeper)
                return;

            EnsurePhysicsComponents();
            Vector3 safeVel = IsFinite(releaseVelocity)
                ? releaseVelocity
                : (IsFinite(SimulatedDribbleVelocity) ? SimulatedDribbleVelocity : Vector3.zero);

            ReleaseFromOwner(previousOwner, lockoutSeconds);
            _looseVelocityFallback = safeVel;
            MarkBallReleasedForFlight(forceAirborne: safeVel.y > 0.85f || HeightAboveGround > 0.22f);

            if (Rb != null)
            {
                Rb.isKinematic = false;
                Rb.position = transform.position;
                Rb.linearVelocity = safeVel;
                Vector3 planar = new Vector3(safeVel.x, 0f, safeVel.z);
                if (planar.sqrMagnitude > 0.0001f)
                    Rb.angularVelocity = Vector3.Cross(Vector3.up, planar) / BallRadius;
            }
        }

        /// <summary>
        /// 셀프 로빙 / 볼 띄우기 (오버헤드킥 & 아크로바틱 셋업용!)
        /// </summary>
        public void PopUpForAcrobatic(SoccerPlayerController player, Vector3 popVelocity)
        {
            ReleaseFromOwner(player, 0.22f);
            LastTouchPlayer = player;
            if (player != null)
                LastTouchTeamSign = player.attackingGoalSign;
            IsSuperShotActive = false;
            _magnusTimer = 0f;
            Vector3 popPos = new Vector3(transform.position.x, Mathf.Max(transform.position.y, BallRadius + 0.22f), transform.position.z);
            transform.position = popPos;
            _prevLoosePos = popPos;
            _hasPrevLoosePos = true;
            _looseVelocityFallback = IsFinite(popVelocity) ? popVelocity : Vector3.zero;
            MarkBallReleasedForFlight(forceAirborne: true);
            if (Rb != null)
            {
                Rb.position = popPos;
                Rb.linearVelocity = _looseVelocityFallback;
                Rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
            }
        }

        /// <summary>
        /// 스탯 계산이 완료된 슈팅 발사!
        /// </summary>
        public void LaunchShot(ShotMetadata meta, Vector3 launchVelocity, Vector3 magnusAcceleration, float curveDuration, Vector3 spinAngularVel)
        {
            EnsurePhysicsComponents();
            IsLockedForCinematic = false;
            if (CurrentOwner != null)
                CurrentOwner = null;

            SetKinematicForOwnership(false);

            LastTouchPlayer = meta.shooter;
            if (meta.shooter != null)
                LastTouchTeamSign = meta.shooter.attackingGoalSign;
            _lockedOutPlayer = meta.shooter;
            _pickupLockoutTimer = 0.36f;
            _secondaryLockedOutPlayer = null;
            _secondaryPickupLockoutTimer = 0f;
            _lockoutTickBalance = 0f;
            _lastKickOrigin = transform.position;
            _prevLoosePos = transform.position;
            _hasPrevLoosePos = true;
            SimulatedDribbleVelocity = Vector3.zero;
            Vector3 safeLaunchVel = IsFinite(launchVelocity) ? launchVelocity : Vector3.zero;
            _looseVelocityFallback = safeLaunchVel;
            MarkBallReleasedForFlight(forceAirborne: safeLaunchVel.y > 0.85f);

            LastShot = meta;
            IsSuperShotActive = true;
            _magnusLateralAccel = IsFinite(magnusAcceleration) ? magnusAcceleration : Vector3.zero;
            _magnusTimer = float.IsFinite(curveDuration) ? Mathf.Max(0f, curveDuration) : 0f;

            if (Rb != null)
            {
                Rb.linearVelocity = safeLaunchVel;
                Rb.angularVelocity = IsFinite(spinAngularVel) ? spinAngularVel : Vector3.zero;
            }

            OnShotLaunched?.Invoke(meta);
        }

        public void ResetAtPosition(Vector3 worldPos)
        {
            EnsurePhysicsComponents();
            CurrentOwner = null;
            IsLockedForCinematic = false;
            IsHeldByGoalkeeper = false;
            HasCrossedOutOfPlayLine = false;
            LastOutOfPlayCrossingPos = Vector3.zero;
            _lockedOutPlayer = null;
            _pickupLockoutTimer = 0f;
            _secondaryLockedOutPlayer = null;
            _secondaryPickupLockoutTimer = 0f;
            _lockoutTickBalance = 0f;
            _magnusTimer = 0f;
            _magnusLateralAccel = Vector3.zero;
            IsSuperShotActive = false;
            SimulatedDribbleVelocity = Vector3.zero;
            _looseVelocityFallback = Vector3.zero;
            _lastKickOrigin = worldPos;
            _prevLoosePos = worldPos;
            _hasPrevLoosePos = true;
            TotalPlayerBodyCollisions = 0;
            ClearBallFlightState();

            transform.position = worldPos;
            transform.rotation = Quaternion.identity;
            SetKinematicForOwnership(false);
            if (Rb != null)
            {
                Rb.position = worldPos;
                Rb.linearVelocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.gameObject.CompareTag("MainCamera")) return;

            if (collision.relativeVelocity.magnitude > 4f)
            {
                OnBallBounced?.Invoke(collision.GetContact(0).point);
            }

            if (transform.position.y <= BallRadius + 0.08f && _magnusTimer <= 0.05f)
            {
                IsSuperShotActive = false;
            }
        }
    }
}
