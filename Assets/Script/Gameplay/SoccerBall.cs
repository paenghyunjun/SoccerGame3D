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
        private SoccerPlayerController _lockedOutPlayer;
        private Vector3 _lastKickOrigin;
        private float _timeSinceKickRelease;
        private float _groundSettledTimer;
        private bool _wasAirborneSinceRelease;

        // 원거리 1인칭 식별용 상단 3D 화살표 비콘 및 볼 재질
        private Material _ballMaterial;
        private Transform _overheadBeaconRoot;

        public Vector3 ActiveCurveAcceleration => _magnusTimer > 0f ? _magnusLateralAccel : Vector3.zero;
        public float RemainingCurveTime => Mathf.Max(0f, _magnusTimer);
        public float HeightAboveGround => Mathf.Max(0f, transform.position.y - BallRadius);
        public bool IsAirborne => HeightAboveGround >= 0.48f;

        private void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            Col = GetComponent<SphereCollider>();

            Col.radius = BallRadius;

            PhysicsMaterial ballMat = new PhysicsMaterial("SoccerBallMat")
            {
                bounciness = 0.68f,
                dynamicFriction = 0.22f,
                staticFriction = 0.26f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };
            Col.material = ballMat;

            Rb.mass = 0.43f;
            Rb.linearDamping = 0.22f;
            Rb.angularDamping = 0.45f;
            Rb.interpolation = RigidbodyInterpolation.Interpolate;
            Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Rb.maxAngularVelocity = 45f;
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
            if (_pickupLockoutTimer > 0f)
            {
                _pickupLockoutTimer -= Time.deltaTime;
                if (_pickupLockoutTimer <= 0f)
                    _lockedOutPlayer = null;
            }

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

        private void FixedUpdate()
        {
            if (CurrentOwner != null || Rb == null || Rb.isKinematic || IsLockedForCinematic || IsHeldByGoalkeeper)
                return;

            // 감아차기 / 무회전 등 마그누스 커브 가속도 적용
            if (_magnusTimer > 0f)
            {
                _magnusTimer -= Time.fixedDeltaTime;
                Rb.AddForce(_magnusLateralAccel, ForceMode.Acceleration);
            }

            // 공이 킥 지점에서 멀리 날아갈수록(특히 장거리·하프라인 뒤 슈팅) 공기저항으로 속도가 점점 줄어들도록 감속 적용!
            float travelDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(_lastKickOrigin.x, _lastKickOrigin.z));

            if (_magnusTimer <= 0f && travelDist > 26.0f && Rb.linearVelocity.sqrMagnitude > 2.25f)
            {
                float distRatio = Mathf.InverseLerp(26.0f, 58.0f, travelDist);
                float progressiveDecel = Mathf.Lerp(0.16f, 1.38f, distRatio * distRatio);
                float decay = Mathf.Exp(-progressiveDecel * Time.fixedDeltaTime);
                Vector3 v = Rb.linearVelocity;
                v.x *= decay;
                v.z *= decay;
                Rb.linearVelocity = v;
            }

            // 바닥 위에서 자연스러운 잔디 구름 감속 (쾌속 패스가 중간에 죽지 않도록 적정 마찰 유지)
            if (HeightAboveGround < 0.06f && Rb.linearVelocity.sqrMagnitude > 0.05f)
            {
                float rollFriction = travelDist > 28.0f ? 0.983f : 0.992f;
                Vector3 v = Rb.linearVelocity;
                v.x *= rollFriction;
                v.z *= rollFriction;
                Rb.linearVelocity = v;
            }

            // 공격팀 발에서 공이 떨어진 뒤 완전히 바닥에 떨어져 안착했는지(또는 땅볼 전개 종료) 실시간 판정!
            if (!HasSettledOnGroundAfterLastKick)
            {
                _timeSinceKickRelease += Time.fixedDeltaTime;
                Vector3 curVel = Rb.linearVelocity;
                float planarSpd = new Vector2(curVel.x, curVel.z).magnitude;
                if (HeightAboveGround > 0.22f || curVel.y > 0.80f)
                    _wasAirborneSinceRelease = true;

                bool flatOnGround = HeightAboveGround <= 0.08f && Mathf.Abs(curVel.y) <= 0.35f;
                if (flatOnGround)
                {
                    if (_wasAirborneSinceRelease)
                    {
                        _groundSettledTimer += Time.fixedDeltaTime;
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
            Vector3 p = transform.position;
            Vector3 vel = Rb.linearVelocity;
            bool posAdjusted = false;

            if (p.y < BallRadius * 0.85f)
            {
                p.y = BallRadius;
                posAdjusted = true;
                if (vel.y < 0f)
                    vel.y = -vel.y * 0.55f;
            }
            else if (p.y > 33.0f)
            {
                p.y = 33.0f;
                posAdjusted = true;
                if (vel.y > 0f)
                    vel.y = -vel.y * 0.45f;
            }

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

            if (posAdjusted)
            {
                transform.position = p;
                Rb.linearVelocity = vel;
            }
        }

        public bool CanBeClaimedBy(SoccerPlayerController player)
        {
            if (player == null) return false;
            if (IsLockedForCinematic || IsHeldByGoalkeeper) return false;
            if (_pickupLockoutTimer > 0f && _lockedOutPlayer == player)
                return false;
            if (IsSuperShotActive && Rb.linearVelocity.magnitude > 15f && _magnusTimer > 0.15f && player == LastTouchPlayer)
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
            _groundSettledTimer = 0f;
            _wasAirborneSinceRelease = forceAirborne || HeightAboveGround > 0.22f;
        }

        private void ClearBallFlightState()
        {
            HasSettledOnGroundAfterLastKick = true;
            _timeSinceKickRelease = 0f;
            _groundSettledTimer = 0f;
            _wasAirborneSinceRelease = false;
        }

        public void SetKeeperHoldLock(bool locked, bool heldInHands = false)
        {
            if (locked)
            {
                CurrentOwner = null;
                IsLockedForCinematic = true;
                IsHeldByGoalkeeper = heldInHands;
                IsSuperShotActive = false;
                HasCrossedOutOfPlayLine = false;
                _magnusTimer = 0f;
                _magnusLateralAccel = Vector3.zero;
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

            SoccerPlayerController prevOwner = CurrentOwner;
            CurrentOwner = newOwner;
            if (newOwner != null)
            {
                IsLockedForCinematic = false;
                IsHeldByGoalkeeper = false;
                _lockedOutPlayer = null;
                _pickupLockoutTimer = 0f;
                LastTouchPlayer = newOwner;
                LastTouchTeamSign = newOwner.attackingGoalSign;
                IsSuperShotActive = false;
                _magnusTimer = 0f;
                _magnusLateralAccel = Vector3.zero;
                ClearBallFlightState();
                SetKinematicForOwnership(true);
            }
            else
            {
                SetKinematicForOwnership(false);
            }

            if (newOwner != prevOwner)
                OnOwnerChanged?.Invoke(newOwner);
        }

        public void ReleaseFromOwner(SoccerPlayerController previousOwner, float lockoutSeconds = 0.25f)
        {
            if (IsHeldByGoalkeeper)
                return;

            if (CurrentOwner == previousOwner)
                CurrentOwner = null;

            SetKinematicForOwnership(false);

            LastTouchPlayer = previousOwner;
            if (previousOwner != null)
                LastTouchTeamSign = previousOwner.attackingGoalSign;
            IsSuperShotActive = false;
            _magnusTimer = 0f;
            _magnusLateralAccel = Vector3.zero;
            _lockedOutPlayer = previousOwner;
            _pickupLockoutTimer = lockoutSeconds;
            _lastKickOrigin = transform.position;
            MarkBallReleasedForFlight();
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
            MarkBallReleasedForFlight(forceAirborne: true);
            if (Rb != null)
            {
                Rb.position = popPos;
                Rb.linearVelocity = popVelocity;
                Rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
            }
        }

        /// <summary>
        /// 스탯 계산이 완료된 슈팅 발사!
        /// </summary>
        public void LaunchShot(ShotMetadata meta, Vector3 launchVelocity, Vector3 magnusAcceleration, float curveDuration, Vector3 spinAngularVel)
        {
            IsLockedForCinematic = false;
            if (CurrentOwner != null)
                CurrentOwner = null;

            SetKinematicForOwnership(false);

            LastTouchPlayer = meta.shooter;
            if (meta.shooter != null)
                LastTouchTeamSign = meta.shooter.attackingGoalSign;
            _lockedOutPlayer = meta.shooter;
            _pickupLockoutTimer = 0.36f;
            _lastKickOrigin = transform.position;
            MarkBallReleasedForFlight(forceAirborne: launchVelocity.y > 0.85f);

            LastShot = meta;
            IsSuperShotActive = true;
            _magnusLateralAccel = magnusAcceleration;
            _magnusTimer = curveDuration;

            Rb.linearVelocity = launchVelocity;
            Rb.angularVelocity = spinAngularVel;

            OnShotLaunched?.Invoke(meta);
        }

        public void ResetAtPosition(Vector3 worldPos)
        {
            CurrentOwner = null;
            IsLockedForCinematic = false;
            IsHeldByGoalkeeper = false;
            HasCrossedOutOfPlayLine = false;
            LastOutOfPlayCrossingPos = Vector3.zero;
            _lockedOutPlayer = null;
            _pickupLockoutTimer = 0f;
            _magnusTimer = 0f;
            _magnusLateralAccel = Vector3.zero;
            IsSuperShotActive = false;
            _lastKickOrigin = worldPos;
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
