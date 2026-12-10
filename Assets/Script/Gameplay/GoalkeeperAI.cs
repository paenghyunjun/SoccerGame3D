using System;
using System.Collections;
using System.Collections.Generic;
using Soccer3D.CameraSystem;
using Soccer3D.Data;
using Soccer3D.Effects;
using Soccer3D.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Soccer3D.Gameplay
{
    public class GoalkeeperAI : MonoBehaviour
    {
        public int defendingGoalSign = 1; // +1 = 오른쪽(+X) 골문 수비(AI측 키퍼), -1 = 왼쪽(-X) 골문 수비(플레이어측 키퍼)
        public SoccerBall ball;
        public PlayerVisualRig visualRig;
        public PlayerProfile Profile { get; private set; }

        public event Action<GoalkeeperAI, bool> OnSaveMade; // (키퍼, 슈퍼다이빙세이브여부)
        public event Action<string> OnSpecialSaveFeedback;
        public event Action<SoccerPlayerController> OnBallDistributedToTeammate;
        public event Action<GoalkeeperAI, bool> OnPlayerKeeperControlChanged; // (키퍼, 플레이어직접조작여부)

        public List<SoccerPlayerController> TeamOutfield { get; set; }
        public List<SoccerPlayerController> OpponentOutfield { get; set; }

        public const int MaxGodHandUsesPerMatch = 3;

        public bool IsPerformingGodHand => _isPerformingGodHand;
        public bool IsGodHandArmed => _godHandArmedTimer > 0f;
        public bool IsHoldingBall => _isHoldingBall;
        public bool IsPlayerDribblingBall => _isPlayerDribblingBall;
        public bool IsManualRushOutActive => _manualRushOutActive;
        public bool IsPlayerControllingKeeper => defendingGoalSign < 0 && (_isHoldingBall || _isPlayerDribblingBall);
        public int GodHandUsesRemaining { get; private set; } = MaxGodHandUsesPerMatch;
        public float SkillCooldownRemaining => Mathf.Max(0f, _gkSkillCooldown);
        public bool IsSkillReady => _gkSkillCooldown <= 0f && !_isPerformingGodHand && !_isHoldingBall && !_isPlayerDribblingBall;
        private float _gkSkillCooldown;

        private Vector3 _homeGoalCenter;
        private Vector3 _diveTargetPos;
        private float _diveTimer;
        private float _diveTotalDuration;
        private float _diveJumpHeight;
        private float _saveCooldown;
        private Vector3 _currentVelocity;
        private bool _fullGloveStretchOnCurrentShot = true;
        private bool _hasJudgedCurrentSuperShot;
        private bool _isPerformingGodHand;
        private bool _isHoldingBall;
        private bool _isPlayerDribblingBall;
        private bool _manualRushOutActive;
        private float _keeperControlGraceTimer;
        private float _godHandArmedTimer;
        private GameObject _activeGodHandVfx;
        private Vector2 _prevBallPlanarPos;
        private bool _hasPrevBallPos;

        /// <summary>
        /// FIFA 수비 시 [W] 홀드: 골키퍼 전진(GK Rush Out) 명령
        /// </summary>
        public void SetManualRushOut(bool active)
        {
            _manualRushOutActive = active && !_isHoldingBall && !_isPlayerDribblingBall && !_isPerformingGodHand;
        }

        public void Initialize(int goalSign, SoccerBall targetBall, Color kitAccent)
        {
            defendingGoalSign = goalSign;
            ball = targetBall;
            _homeGoalCenter = new Vector3(goalSign * ShotCalculator.PitchHalfLength, 0f, 0f);

            PlayerProfile gkProfile = PlayerProfileGenerator.GenerateGoalkeeperProfile(goalSign < 0);
            gkProfile.jerseySecondaryColor = kitAccent;
            ApplyProfile(gkProfile);

            ResetPosition();

            if (ball != null)
            {
                ball.OnShotLaunched -= HandleShotLaunched;
                ball.OnShotLaunched += HandleShotLaunched;
            }
        }

        public void ApplyProfile(PlayerProfile profile)
        {
            if (profile == null) return;
            Profile = profile;
            visualRig = gameObject.GetComponent<PlayerVisualRig>();
            if (visualRig == null)
                visualRig = gameObject.AddComponent<PlayerVisualRig>();
            visualRig.BuildFromProfile(profile, isGoalkeeper: true);
        }

        private void OnDestroy()
        {
            CleanupGodHandVisuals();
            if (ball != null)
                ball.OnShotLaunched -= HandleShotLaunched;
        }

        private void CleanupGodHandVisuals()
        {
            if (_activeGodHandVfx != null)
            {
                if (Application.isPlaying) Destroy(_activeGodHandVfx);
                else DestroyImmediate(_activeGodHandVfx);
                _activeGodHandVfx = null;
            }
            bool wasPlayerControlling = IsPlayerControllingKeeper;
            if (_isHoldingBall || _isPlayerDribblingBall)
            {
                _isHoldingBall = false;
                _isPlayerDribblingBall = false;
                if (visualRig != null)
                {
                    visualRig.SetKeeperHoldingBall(false);
                    visualRig.SetControlledPlayerHighlight(false);
                }
                if (ball != null) ball.SetKeeperHoldLock(false);
            }
            if (wasPlayerControlling)
                OnPlayerKeeperControlChanged?.Invoke(this, false);

            if (_isPerformingGodHand)
            {
                _isPerformingGodHand = false;
                if (ball != null) ball.SetKeeperHoldLock(false);
                if (DynamicSoccerCamera.Instance != null)
                    DynamicSoccerCamera.Instance.EndGodHandFocus();
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
            }
        }

        /// <summary>
        /// 플레이어가 골키퍼 조작 중 C / 1~0 키 등으로 필드 선수로 수동 전환할 때 안전하게 골키퍼 조작을 해제
        /// </summary>
        public void ForceReleasePlayerControl()
        {
            if (!IsPlayerControllingKeeper)
                return;

            if (_isHoldingBall)
            {
                // 손에 들고 있던 상태였다면 가까운 동료에게 바로 던져주고 해제!
                ExecuteKeeperDistribution(isThrow: true, isLob: false, isLongKick: false, preferredDir: transform.forward);
                return;
            }

            if (_isPlayerDribblingBall)
            {
                _isPlayerDribblingBall = false;
                _saveCooldown = 0.65f;
                if (visualRig != null)
                    visualRig.SetControlledPlayerHighlight(false);
                if (ball != null)
                {
                    Vector3 dropPos = transform.position + transform.forward * 1.05f + Vector3.up * SoccerBall.BallRadius;
                    ball.transform.position = dropPos;
                    ball.SetKeeperHoldLock(false);
                    if (ball.Rb != null)
                    {
                        ball.Rb.position = dropPos;
                        ball.Rb.linearVelocity = _currentVelocity * 0.45f;
                    }
                }
                OnPlayerKeeperControlChanged?.Invoke(this, false);
            }
        }

        public void ResetMatchGodHandUses()
        {
            GodHandUsesRemaining = MaxGodHandUsesPerMatch;
            _godHandArmedTimer = 0f;
            _gkSkillCooldown = 0f;
        }

        /// <summary>
        /// 우리 팀 골키퍼 전용 [X] 스킬 발동 (돈나룸마 = 마신 더 핸드 / 레프 야신 = 갓 핸드 · AI 키퍼는 호출 불가!)
        /// </summary>
        public bool TryTriggerPlayerKeeperSkill()
        {
            if (defendingGoalSign >= 0) return false; // AI 골키퍼 절대 사용 불가!
            if (_isPerformingGodHand || _isHoldingBall || _isPlayerDribblingBall || ball == null || _gkSkillCooldown > 0f)
                return false;

            float cd = Profile != null && Profile.skillCooldownSeconds > 1f ? Profile.skillCooldownSeconds : 14f;
            _gkSkillCooldown = cd;
            _godHandArmedTimer = 0f;
            StopAllCoroutines();
            bool isMajin = Profile != null && Profile.signatureSkill == PlayerHissatsuType.MajinTheHand;
            StartCoroutine(ExecuteGodHandSaveRoutine(isMajinTheHand: isMajin));
            return true;
        }

        public bool ArmGodHand(float durationSeconds = 6.0f)
        {
            if (GodHandUsesRemaining <= 0)
            {
                _godHandArmedTimer = 0f;
                return false;
            }
            _godHandArmedTimer = Mathf.Max(_godHandArmedTimer, durationSeconds);
            return true;
        }

        public bool TryTriggerGodHandNow()
        {
            if (_isPerformingGodHand || ball == null || GodHandUsesRemaining <= 0)
                return false;

            GodHandUsesRemaining = Mathf.Max(0, GodHandUsesRemaining - 1);
            _godHandArmedTimer = 0f;
            StopAllCoroutines();
            StartCoroutine(ExecuteGodHandSaveRoutine());
            return true;
        }

        public bool IsTakingGoalKick { get; private set; }

        public void SetGoalKickTakeMode(bool active)
        {
            IsTakingGoalKick = active;
            _currentVelocity = Vector3.zero;
            if (active)
            {
                _diveTimer = 0f;
                _manualRushOutActive = false;
                if (visualRig != null)
                {
                    visualRig.SetKeeperHoldingBall(false);
                    visualRig.ResetToIdle();
                }
            }
        }

        public void ResetPosition()
        {
            IsTakingGoalKick = false;
            StopAllCoroutines();
            CleanupGodHandVisuals();
            _godHandArmedTimer = 0f;
            _homeGoalCenter = new Vector3(defendingGoalSign * ShotCalculator.PitchHalfLength, 0f, 0f);
            _diveTimer = 0f;
            _diveTotalDuration = 0f;
            _diveJumpHeight = 0f;
            _saveCooldown = 0f;
            _manualRushOutActive = false;
            _currentVelocity = Vector3.zero;
            _fullGloveStretchOnCurrentShot = true;
            _hasJudgedCurrentSuperShot = false;
            _hasPrevBallPos = false;
            transform.position = new Vector3(defendingGoalSign * (ShotCalculator.PitchHalfLength - 1.25f), 0f, 0f);
            transform.rotation = Quaternion.LookRotation(new Vector3(-defendingGoalSign, 0f, 0f));
        }

        public bool IsBallNearKeeperForGodHand()
        {
            if (ball == null || ball.CurrentOwner != null || ball.Rb == null || ball.IsLockedForCinematic)
                return false;

            // 실제 상대 슈팅(LaunchShot -> IsSuperShotActive)이 우리 골문을 향해 날아올 때만 갓핸드/마신더핸드 발동!
            // 상대의 패스·스루패스·크로스·단순 루즈볼에는 절대 발동하지 않도록 차단!
            if (!ball.IsSuperShotActive || ball.LastShot.targetTeamGoal != defendingGoalSign)
                return false;

            Vector3 vel = ball.Rb.linearVelocity;
            if (vel.x * defendingGoalSign <= 3.0f)
                return false;

            float distToGoalLineX = Mathf.Abs(_homeGoalCenter.x - ball.transform.position.x);
            float distToKeeper = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ball.transform.position.x, ball.transform.position.z));

            if (PredictGoalPlaneCrossing(out Vector3 crossPt, out float timeToCross, 0.85f))
            {
                bool headingNearGoal = Mathf.Abs(crossPt.z) <= ShotCalculator.GoalHalfWidth + 1.45f;
                if (headingNearGoal && (distToGoalLineX <= 9.8f || distToKeeper <= 9.2f || timeToCross <= 0.34f))
                    return true;
            }

            bool nearMouthNow = Mathf.Abs(ball.transform.position.z) <= ShotCalculator.GoalHalfWidth + 2.2f;
            return nearMouthNow && distToKeeper <= 7.8f && distToGoalLineX <= 8.8f && vel.magnitude > 6.5f;
        }

        private void HandleShotLaunched(ShotMetadata meta)
        {
            if (meta.targetTeamGoal != defendingGoalSign)
                return;

            _hasJudgedCurrentSuperShot = true;

            if (_godHandArmedTimer > 0f && !_isPerformingGodHand && GodHandUsesRemaining > 0)
            {
                // 근거리 슛(이미 키퍼 코앞)이면 즉시 발동, 중·장거리 슛이면 일반 시점을 유지하다가 키퍼 근처에 왔을 때 Update()에서 발동!
                if (IsBallNearKeeperForGodHand())
                {
                    TryTriggerGodHandNow();
                }
                else
                {
                    _godHandArmedTimer = Mathf.Max(_godHandArmedTimer, 4.5f);
                }
                return;
            }

            if (_isPerformingGodHand || _isHoldingBall || _isPlayerDribblingBall)
                return;

            StopAllCoroutines();
            StartCoroutine(ReactToShotRoutine(meta));
        }

        /// <summary>
        /// 썬더일레븐 엔도 마모루 '갓 핸드(God Hand)' 필살 선방 시퀀스:
        /// 거대한 황금빛 3D 손바닥이 골문 앞에 웅장하게 전개되어 상대 슈팅을 완벽히 멈춘 뒤, 100% 확실하게 골키퍼가 공을 잡아냅니다!!
        /// </summary>
        private IEnumerator ExecuteGodHandSaveRoutine(bool isMajinTheHand = false)
        {
            if (ball == null) yield break;

            _isPerformingGodHand = true;
            _isHoldingBall = false;
            _saveCooldown = 1.6f;
            _diveTimer = 0f;

            Vector3 faceDir = new Vector3(-defendingGoalSign, 0f, 0f);
            float interceptZ = Mathf.Clamp(ball.transform.position.z, -ShotCalculator.GoalHalfWidth + 0.65f, ShotCalculator.GoalHalfWidth - 0.65f);
            if (PredictGoalPlaneCrossing(out Vector3 predictedCross, out float _, 0.85f))
                interceptZ = Mathf.Clamp(predictedCross.z, -ShotCalculator.GoalHalfWidth + 0.65f, ShotCalculator.GoalHalfWidth - 0.65f);

            Vector3 keeperStandPos = new Vector3(
                defendingGoalSign * (ShotCalculator.PitchHalfLength - 1.65f),
                0f,
                interceptZ);
            transform.position = keeperStandPos;
            transform.rotation = Quaternion.LookRotation(faceDir, Vector3.up);

            // 공이 골라인을 넘지 못하도록 정면에서 키네마틱 잠금!
            ball.SetKeeperHoldLock(true, heldInHands: true);
            Vector3 ballStartPos = ball.transform.position;
            float safeStartX = defendingGoalSign < 0
                ? Mathf.Max(ballStartPos.x, -ShotCalculator.PitchHalfLength + 3.2f)
                : Mathf.Min(ballStartPos.x, ShotCalculator.PitchHalfLength - 3.2f);
            ballStartPos = new Vector3(safeStartX, Mathf.Clamp(ballStartPos.y, 0.72f, 2.40f), ballStartPos.z);
            ball.transform.position = ballStartPos;

            Vector3 palmCenterPos = keeperStandPos + faceDir * 1.65f + Vector3.up * 1.42f;
            Vector3 ballImpactPos = palmCenterPos + faceDir * 0.44f;

            const float totalMotionDur = 1.75f;
            if (visualRig != null)
                visualRig.TriggerGodHand(totalMotionDur);

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.BeginGodHandFocus(transform, faceDir);

            if (ImpactVfxManager.Instance != null)
            {
                _activeGodHandVfx = isMajinTheHand
                    ? ImpactVfxManager.Instance.SpawnMajinTheHand3D(keeperStandPos, faceDir, totalMotionDur)
                    : ImpactVfxManager.Instance.SpawnGodHand3D(palmCenterPos, faceDir, totalMotionDur);
            }

            OnSpecialSaveFeedback?.Invoke($"✋✨ [갓 핸드!! (GOD HAND)] 황금빛 거대 손바닥 소환!! (남은 횟수 {GodHandUsesRemaining}/{MaxGodHandUsesPerMatch})");

            // 1단계 (0.52초 리얼타임): 기 모으기 & 거대 황금 손바닥 웅장한 소환 전개!
            Time.timeScale = 0.20f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            Vector3 midApproachPos = Vector3.Lerp(ballStartPos, ballImpactPos, 0.28f);
            float summonDur = 0.52f;
            float elapsed = 0f;
            while (elapsed < summonDur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / summonDur);
                ball.transform.position = Vector3.Lerp(ballStartPos, midApproachPos, t);
                ball.transform.Rotate(Vector3.forward * (720f * udt), Space.World);
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, udt);
                yield return null;
            }

            // 2단계 (0.46초 리얼타임): 오른손 정면 전개 & 상대 슈팅이 황금 손바닥 정중앙으로 쇄도!
            float approachDur = 0.46f;
            elapsed = 0f;
            while (elapsed < approachDur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / approachDur);
                float ease = t * t;

                ball.transform.position = Vector3.Lerp(midApproachPos, ballImpactPos, ease);
                ball.transform.Rotate(Vector3.forward * (980f * udt), Space.World);
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, udt);
                yield return null;
            }

            // 3단계 (0.82초 리얼타임): "갓 핸드!!" 임팩트 저지! 황금 충격파 폭발 + 5손가락이 공을 완전히 움켜쥐어 정지!!
            ball.transform.position = ballImpactPos;
            Time.timeScale = 0.04f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            if (ImpactVfxManager.Instance != null)
            {
                ImpactVfxManager.Instance.StopBallAura();
                ImpactVfxManager.Instance.TriggerGodHandImpactVfx(ballImpactPos, faceDir);
            }

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.TriggerImpactShake(0.44f, 0.40f);

            if (GoalCelebrationManager.Instance != null)
                GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.85f);

            float clashDur = 0.82f;
            elapsed = 0f;
            while (elapsed < clashDur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float damp = 1f - Mathf.Clamp01(elapsed / clashDur);
                ball.transform.position = ballImpactPos + UnityEngine.Random.insideUnitSphere * (0.09f * damp);
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, udt);
                yield return null;
            }

            // 4단계 (0.45초 리얼타임): 멈춘 공을 골키퍼 양손 품으로 부드럽게 끌어안아 100% 캐치!!
            Time.timeScale = 0.48f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            Vector3 catchHandPos = visualRig != null
                ? visualRig.GetKeeperBallHoldWorldPosition()
                : (transform.position + faceDir * 0.44f + Vector3.up * 1.16f);

            float pullInDur = 0.45f;
            elapsed = 0f;
            while (elapsed < pullInDur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / pullInDur);
                float smooth = t * t * (3f - 2f * t);
                ball.transform.position = Vector3.Lerp(ballImpactPos, catchHandPos, smooth);
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, udt);
                yield return null;
            }

            // 정상 속도 복귀 & 카메라 해제 후, 골키퍼가 공을 품에 안고 팀원에게 배급!
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = 0.02f;

            if (DynamicSoccerCamera.Instance != null)
                DynamicSoccerCamera.Instance.EndGodHandFocus();

            _activeGodHandVfx = null;
            _isPerformingGodHand = false;

            OnSpecialSaveFeedback?.Invoke($"✋🧤 [갓 핸드 완벽 캐치!!] 공을 완전히 잡아냈습니다! (남은 횟수 {GodHandUsesRemaining}/{MaxGodHandUsesPerMatch})");
            OnSaveMade?.Invoke(this, true);

            // 갓 핸드는 100% 확정 캐치 -> 우리 팀 키퍼면 플레이어 직접 조작 진입, AI 키퍼면 자동 배급!
            if (defendingGoalSign < 0)
                BeginPlayerKeeperHoldMode(fromGodHand: true);
            else
                StartCoroutine(ExecuteAiKeeperCatchAndDistributeRoutine(fromGodHand: true));
        }

        private void StartCatchFromNormalSave(bool isDivingSave)
        {
            if (ball == null || _isHoldingBall || _isPlayerDribblingBall || _isPerformingGodHand)
                return;

            StopAllCoroutines();
            _diveTimer = 0f;
            _saveCooldown = 1.2f;
            ball.SetKeeperHoldLock(true, heldInHands: true);

            if (defendingGoalSign < 0)
            {
                BeginPlayerKeeperHoldMode(fromGodHand: false);
                return;
            }

            OnSpecialSaveFeedback?.Invoke(isDivingSave
                ? "🧤✨ [슈퍼 다이빙 캐치!!] 상대 골키퍼가 공을 완벽하게 잡아냈습니다!"
                : "🧤 [안정적인 캐치!] 상대 골키퍼가 공을 안전하게 품에 안았습니다!");

            StartCoroutine(ExecuteAiKeeperCatchAndDistributeRoutine(fromGodHand: false));
        }

        private void BeginPlayerKeeperHoldMode(bool fromGodHand)
        {
            if (ball == null) return;

            _isHoldingBall = true;
            _isPlayerDribblingBall = false;
            _keeperControlGraceTimer = 0.22f;
            _diveTimer = 0f;
            _saveCooldown = 1.2f;
            ball.SetKeeperHoldLock(true, heldInHands: true);

            // 골라인에 너무 바짝 붙어 있으면 박스 안쪽 안전 지점으로 살짝 전진
            Vector3 p = transform.position;
            p.x = Mathf.Clamp(p.x, -ShotCalculator.PitchHalfLength + 1.5f, -ShotCalculator.PitchHalfLength + 15.8f);
            p.z = Mathf.Clamp(p.z, -19.0f, 19.0f);
            p.y = 0f;
            transform.position = p;
            transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);

            if (visualRig != null)
            {
                visualRig.SetKeeperHoldingBall(true);
                visualRig.SetControlledPlayerHighlight(true);
            }

            Vector3 holdWorld = visualRig != null
                ? visualRig.GetKeeperBallHoldWorldPosition()
                : (transform.position + transform.forward * 0.44f + Vector3.up * 1.16f);
            ball.transform.position = holdWorld;

            OnPlayerKeeperControlChanged?.Invoke(this, true);
            OnSpecialSaveFeedback?.Invoke(fromGodHand
                ? "✋🧤 [갓 핸드 캐치 — GK 직접 조작!] 방향키: 이동 | [S] 던져서 패스 | [W] 공 내려놓고 드리블 | [D/A] 롱킥!"
                : "🧤 [골키퍼 캐치 — GK 직접 조작!] 방향키: 이동 | [S] 던져서 패스 | [W] 공 내려놓고 드리블 | [D/A] 롱킥!");
        }

        /// <summary>
        /// 아군 백패스를 받았을 때: 자책골을 막기 위해 골라인 안쪽 안전 지점에서 발로 깔끔하게 트래핑하고 즉시 GK 직접 조작(발밑 드리블) 진입!
        /// </summary>
        private void BeginPlayerKeeperFootControlMode()
        {
            if (ball == null) return;

            _isHoldingBall = false;
            _isPlayerDribblingBall = true;
            _keeperControlGraceTimer = 0.24f;
            _diveTimer = 0f;
            _saveCooldown = 0.85f;
            _manualRushOutActive = false;
            _currentVelocity = Vector3.zero;
            ball.SetKeeperHoldLock(true, heldInHands: false);

            // 골라인 안쪽 최소 2.0m 이상 안전하게 확보하여 자책골 절대 방지!
            Vector3 p = transform.position;
            p.x = Mathf.Clamp(p.x, -ShotCalculator.PitchHalfLength + 2.0f, ShotCalculator.PitchHalfLength - 2.0f);
            p.z = Mathf.Clamp(p.z, -ShotCalculator.PitchHalfWidth + 1.5f, ShotCalculator.PitchHalfWidth - 1.5f);
            p.y = 0f;
            transform.position = p;
            transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);

            if (visualRig != null)
            {
                visualRig.SetKeeperHoldingBall(false);
                visualRig.SetControlledPlayerHighlight(true);
            }

            Vector3 footBallPos = transform.position + Vector3.right * 0.62f;
            footBallPos.y = SoccerBall.BallRadius;
            ball.transform.position = footBallPos;
            if (ball.Rb != null)
            {
                ball.Rb.linearVelocity = Vector3.zero;
                ball.Rb.angularVelocity = Vector3.zero;
            }
            ball.NotifyExternalTeamTouch(-defendingGoalSign);

            OnPlayerKeeperControlChanged?.Invoke(this, true);
        }

        private void UpdatePlayerControlledKeeper(float dt)
        {
            if (ball == null)
            {
                CleanupGodHandVisuals();
                return;
            }

            if (_keeperControlGraceTimer > 0f)
                _keeperControlGraceTimer -= dt;

            Vector2 moveInput = SoccerPlayerController.ReadMoveInput();
            bool sprinting = SoccerPlayerController.ReadSprint();
            Vector3 wishDir = new Vector3(moveInput.x, 0f, moveInput.y);
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();

            if (wishDir.sqrMagnitude > 0.02f)
            {
                Quaternion wantRot = Quaternion.LookRotation(wishDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, wantRot, 1f - Mathf.Exp(-26f * dt));
            }

            float gkTop = Profile != null ? Profile.EffectiveTopSpeed : 5.6f;
            float moveSpeed = _isHoldingBall
                ? (sprinting ? gkTop * 0.80f : gkTop * 0.62f)
                : (sprinting ? gkTop * 1.02f : gkTop * 0.78f);

            if (wishDir.sqrMagnitude > 0.02f)
            {
                Vector3 dir = wishDir.normalized;
                float fwd = Vector3.Dot(_currentVelocity, dir);
                Vector3 side = (_currentVelocity - dir * fwd) * Mathf.Exp(-28f * dt);
                fwd = Mathf.MoveTowards(fwd, moveSpeed * Mathf.Clamp01(wishDir.magnitude), (fwd < 0f ? 75f : 52f) * dt);
                _currentVelocity = dir * fwd + side;
            }
            else
            {
                _currentVelocity = Vector3.MoveTowards(_currentVelocity, Vector3.zero, 64f * dt);
                if (_currentVelocity.sqrMagnitude < 0.09f) _currentVelocity = Vector3.zero;
            }

            Vector3 nextPos = transform.position + _currentVelocity * dt;
            nextPos.y = 0f;
            if (_isHoldingBall)
            {
                // 공을 손에 들고 있을 때는 페널티 박스 내부에서 자유 이동!
                nextPos.x = Mathf.Clamp(nextPos.x, -ShotCalculator.PitchHalfLength + 1.0f, -ShotCalculator.PitchHalfLength + 16.0f);
                nextPos.z = Mathf.Clamp(nextPos.z, -19.5f, 19.5f);
            }
            else
            {
                // W키로 공을 발밑에 내려놓은 드리블 상태: 경기장 전체를 자유롭게 드리블 가능!
                float margin = SoccerBall.BallRadius + 0.62f;
                nextPos.x = Mathf.Clamp(nextPos.x, -ShotCalculator.PitchHalfLength + margin, ShotCalculator.PitchHalfLength - margin);
                nextPos.z = Mathf.Clamp(nextPos.z, -ShotCalculator.PitchHalfWidth + margin, ShotCalculator.PitchHalfWidth - margin);
            }
            transform.position = nextPos;

            if (visualRig != null)
            {
                visualRig.UpdateProceduralAnimation(_currentVelocity, sprinting && wishDir.sqrMagnitude > 0.04f, dt);
                visualRig.UpdateControlDirectionArrow(moveInput, transform.forward);
            }

            // 공 위치 동기화 (손에 안고 있기 vs 발 앞 드리블)
            if (_isHoldingBall)
            {
                Vector3 holdWorld = visualRig != null
                    ? visualRig.GetKeeperBallHoldWorldPosition()
                    : (transform.position + transform.forward * 0.44f + Vector3.up * 1.16f);
                ball.transform.position = holdWorld;
            }
            else if (_isPlayerDribblingBall)
            {
                Vector3 dribbleFwd = transform.forward;
                dribbleFwd.y = 0f;
                if (dribbleFwd.sqrMagnitude < 0.001f) dribbleFwd = Vector3.right;
                dribbleFwd.Normalize();
                if (_currentVelocity.sqrMagnitude > 0.25f)
                    dribbleFwd = Vector3.Slerp(dribbleFwd, _currentVelocity.normalized, 0.65f).normalized;

                float gkSpeed = _currentVelocity.magnitude;
                float gkTapOffset = 0f;
                if (gkSpeed > 0.25f && visualRig != null)
                {
                    float stepPhase = Mathf.Repeat((visualRig.WalkCycle + Mathf.PI * 0.5f) / Mathf.PI, 1f);
                    float tapCurve = stepPhase < 0.22f
                        ? (stepPhase / 0.22f)
                        : Mathf.Pow(1f - (stepPhase - 0.22f) / 0.78f, 1.4f);
                    gkTapOffset = tapCurve * Mathf.Lerp(0.12f, 0.28f, Mathf.Clamp01(gkSpeed / 7.5f));
                }
                float leadDist = 0.50f + gkTapOffset;
                Vector3 ballPos = transform.position + dribbleFwd * leadDist + Vector3.up * SoccerBall.BallRadius;
                ballPos.x = Mathf.Clamp(ballPos.x, -ShotCalculator.PitchHalfLength + SoccerBall.BallRadius, ShotCalculator.PitchHalfLength - SoccerBall.BallRadius);
                ballPos.z = Mathf.Clamp(ballPos.z, -ShotCalculator.PitchHalfWidth + SoccerBall.BallRadius, ShotCalculator.PitchHalfWidth - SoccerBall.BallRadius);
                ball.transform.position = Vector3.Lerp(ball.transform.position, ballPos, 1f - Mathf.Exp(-24f * dt));

                if (gkSpeed > 0.05f)
                {
                    Vector3 rollAxis = Vector3.Cross(Vector3.up, _currentVelocity.normalized);
                    ball.transform.Rotate(rollAxis, (gkSpeed / SoccerBall.BallRadius) * Mathf.Rad2Deg * dt, Space.World);
                }

                // 드리블 중 상대 공격수에게 공을 빼앗길 수 있음!
                if (OpponentOutfield != null && _keeperControlGraceTimer <= 0f)
                {
                    for (int i = 0; i < OpponentOutfield.Count; i++)
                    {
                        SoccerPlayerController opp = OpponentOutfield[i];
                        if (opp == null) continue;
                        float distToBall = Vector2.Distance(
                            new Vector2(opp.transform.position.x, opp.transform.position.z),
                            new Vector2(ball.transform.position.x, ball.transform.position.z));
                        if (distToBall <= 0.92f)
                        {
                            _isPlayerDribblingBall = false;
                            _saveCooldown = 0.85f;
                            if (visualRig != null)
                                visualRig.SetControlledPlayerHighlight(false);
                            ball.SetKeeperHoldLock(false);
                            ball.SetOwner(opp);
                            OnPlayerKeeperControlChanged?.Invoke(this, false);
                            OnSpecialSaveFeedback?.Invoke("⚠️ 상대 공격수가 골키퍼의 공을 탈취했습니다!!");
                            return;
                        }
                    }
                }
            }

            if (_keeperControlGraceTimer > 0f)
                return;

            Vector3 aimDir = wishDir.sqrMagnitude > 0.04f ? wishDir : transform.forward;
            bool sPressed = SoccerPlayerController.ReadPassPressedThisFrame();
            bool wPressed = SoccerPlayerController.ReadThroughPassWPressedThisFrame();
            bool aPressed = SoccerPlayerController.ReadLobAPressedThisFrame();
            bool dPressed = SoccerPlayerController.ReadShootPressedThisFrame();

            if (_isHoldingBall)
            {
                if (sPressed)
                {
                    // S키: 손으로 정확히 던져서 우리 팀 동료에게 패스!
                    ExecuteKeeperDistribution(isThrow: true, isLob: false, isLongKick: false, preferredDir: aimDir);
                }
                else if (wPressed)
                {
                    // W키: 공을 발앞 잔디에 내려놓고 골키퍼 직접 드리블 시작!! (이제 필드 플레이어와 경합 가능)
                    _isHoldingBall = false;
                    _isPlayerDribblingBall = true;
                    _keeperControlGraceTimer = 0.24f;
                    ball.SetKeeperHoldLock(true, heldInHands: false);
                    if (visualRig != null)
                        visualRig.SetKeeperHoldingBall(false);
                    Vector3 dropPos = transform.position + transform.forward * 1.05f + Vector3.up * SoccerBall.BallRadius;
                    ball.transform.position = dropPos;
                    OnSpecialSaveFeedback?.Invoke("⚽ [공 내려놓기 — GK 드리블!!] 방향키+E: 드리블 | [S] 패스 | [W] 스루패스 | [D/A] 롱킥!");
                }
                else if (aPressed || dPressed)
                {
                    // D / A키: 전방으로 호쾌한 골키퍼 롱 펀트 킥!
                    ExecuteKeeperDistribution(isThrow: false, isLob: aPressed, isLongKick: dPressed, preferredDir: aimDir);
                }
            }
            else if (_isPlayerDribblingBall)
            {
                if (sPressed)
                {
                    ExecuteKeeperDistribution(isThrow: false, isLob: false, isLongKick: false, preferredDir: aimDir);
                }
                else if (wPressed)
                {
                    ExecuteKeeperDistribution(isThrow: false, isLob: false, isLongKick: false, preferredDir: aimDir, isThrough: true);
                }
                else if (aPressed || dPressed)
                {
                    ExecuteKeeperDistribution(isThrow: false, isLob: aPressed, isLongKick: dPressed, preferredDir: aimDir);
                }
            }
        }

        private void ExecuteKeeperDistribution(bool isThrow, bool isLob, bool isLongKick, Vector3 preferredDir, bool isThrough = false)
        {
            if (ball == null) return;

            bool isPlayerKeeper = defendingGoalSign < 0;
            float forwardSign = -defendingGoalSign;
            SoccerPlayerController targetMate = FindBestDistributionTeammate(preferredDir, preferLong: isLongKick || isLob);

            Vector3 releasePos = isThrow
                ? (transform.position + transform.forward * 0.85f + Vector3.up * 1.38f)
                : (transform.position + transform.forward * 1.05f + Vector3.up * SoccerBall.BallRadius);

            if (visualRig != null)
            {
                visualRig.SetKeeperHoldingBall(false);
                visualRig.SetControlledPlayerHighlight(false);
                if (isThrow)
                    visualRig.TriggerKeeperThrow(0.48f);
                else
                    visualRig.TriggerNormalKick(Profile != null ? Profile.preferredFoot : PreferredFoot.Right, finesse: isLob);
            }

            Vector3 launchVel;
            if (targetMate != null)
            {
                Vector3 targetSpot = targetMate.transform.position;
                if (isThrough)
                    targetSpot += new Vector3(forwardSign * 3.2f, 0f, 0f);

                Vector3 toMate = targetSpot - releasePos;
                toMate.y = 0f;
                float dist = toMate.magnitude;
                Vector3 dir = dist > 0.1f ? toMate / dist : new Vector3(forwardSign, 0f, 0f);
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                if (isLongKick || isLob || (isThrow && dist > 26f))
                {
                    float flightTime = Mathf.Clamp(dist / (isLongKick ? 24.5f : 20.5f), 0.78f, 1.50f);
                    Vector3 landSpot = new Vector3(targetSpot.x, SoccerBall.BallRadius + 0.18f, targetSpot.z);
                    launchVel = ShotCalculator.ComputeDampedBallisticVelocity(ball, releasePos, landSpot, flightTime);
                    float maxSpd = isLongKick ? 32f : 27.5f;
                    if (launchVel.magnitude > maxSpd) launchVel = launchVel.normalized * maxSpd;
                }
                else if (isThrow)
                {
                    // S키 던져서 패스: 손에서 부드럽고 정확하게 날아가 동료 발앞에 안착!
                    float speed = Mathf.Clamp(14.5f + dist * 0.42f, 15.5f, 23.5f);
                    launchVel = dir * speed + Vector3.up * Mathf.Clamp(dist * 0.11f, 0.9f, 2.8f);
                }
                else
                {
                    // 드리블 중 발로 땅볼 패스 / 스루패스
                    float speed = Mathf.Clamp(17.5f + dist * 0.44f, 18.5f, 28.5f);
                    launchVel = dir * speed + Vector3.up * 0.08f;
                }

                targetMate.NotifyIncomingGroundPass(null, Mathf.Clamp(dist / 15f, 0.65f, 1.85f), autoSwitchOnTouch: isPlayerKeeper);
            }
            else
            {
                Vector3 dir = preferredDir.sqrMagnitude > 0.04f ? preferredDir.normalized : new Vector3(forwardSign, 0f, 0f);
                launchVel = dir * (isLongKick ? 26f : 19f) + Vector3.up * (isLongKick || isLob ? 7.5f : 1.8f);
            }

            ball.transform.position = releasePos;
            ball.SetKeeperHoldLock(false);
            if (ball.Rb != null)
            {
                ball.Rb.position = releasePos;
                ball.NotifyExternalTeamTouch(-defendingGoalSign);
                ball.Rb.linearVelocity = launchVel;
                ball.Rb.angularVelocity = Vector3.Cross(Vector3.up, launchVel.normalized) * 14f;
            }

            _isHoldingBall = false;
            _isPlayerDribblingBall = false;
            _saveCooldown = 0.85f;

            if (isPlayerKeeper)
                OnPlayerKeeperControlChanged?.Invoke(this, false);

            if (targetMate != null)
                OnBallDistributedToTeammate?.Invoke(targetMate);
        }

        private SoccerPlayerController FindBestDistributionTeammate(Vector3 preferredDir, bool preferLong = false)
        {
            if (TeamOutfield == null || TeamOutfield.Count == 0)
                return null;

            float atkSign = -defendingGoalSign;
            SoccerPlayerController best = null;
            float bestScore = -9999f;
            float idealDist = preferLong ? 38f : 19f;

            for (int i = 0; i < TeamOutfield.Count; i++)
            {
                SoccerPlayerController mate = TeamOutfield[i];
                if (mate == null) continue;

                Vector3 diff = mate.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist < 3.5f || dist > 68f) continue;

                Vector3 dir = diff / dist;
                float forwardDot = dir.x * atkSign;
                float idealDistScore = -Mathf.Abs(dist - idealDist) * 0.10f;
                float prefScore = preferredDir.sqrMagnitude > 0.04f ? Vector3.Dot(dir, preferredDir.normalized) * 5.2f : 0f;
                float score = forwardDot * 1.8f + idealDistScore + prefScore;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = mate;
                }
            }

            return best != null ? best : TeamOutfield[0];
        }

        private IEnumerator ExecuteAiKeeperCatchAndDistributeRoutine(bool fromGodHand)
        {
            if (ball == null) yield break;

            _isHoldingBall = true;
            _isPlayerDribblingBall = false;
            _diveTimer = 0f;
            _saveCooldown = 1.6f;
            ball.SetKeeperHoldLock(true, heldInHands: true);

            if (visualRig != null)
                visualRig.SetKeeperHoldingBall(true);

            float forwardSign = -defendingGoalSign;
            Vector3 targetStepPos = new Vector3(
                defendingGoalSign * (ShotCalculator.PitchHalfLength - 5.2f),
                0f,
                Mathf.Clamp(transform.position.z, -4.5f, 4.5f));

            float holdDuration = fromGodHand ? 1.15f : 1.25f;
            float elapsed = 0f;

            while (elapsed < holdDuration && ball != null)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                Vector3 prevPos = new Vector3(transform.position.x, 0f, transform.position.z);
                Vector3 nextPos = Vector3.MoveTowards(prevPos, targetStepPos, 3.6f * dt);
                transform.position = nextPos;
                _currentVelocity = dt > 0.0001f ? (nextPos - prevPos) / dt : Vector3.zero;

                SoccerPlayerController previewMate = FindBestDistributionTeammate(Vector3.zero);
                Vector3 lookDir = previewMate != null
                    ? (previewMate.transform.position - transform.position)
                    : new Vector3(forwardSign, 0f, 0f);
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir.normalized), dt * 10f);

                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(_currentVelocity, false, dt);

                Vector3 holdWorld = visualRig != null
                    ? visualRig.GetKeeperBallHoldWorldPosition()
                    : (transform.position + transform.forward * 0.44f + Vector3.up * 1.16f);
                ball.transform.position = holdWorld;

                yield return null;
            }

            if (ball == null)
            {
                _isHoldingBall = false;
                if (visualRig != null) visualRig.SetKeeperHoldingBall(false);
                yield break;
            }

            ExecuteKeeperDistribution(isThrow: true, isLob: false, isLongKick: false, preferredDir: new Vector3(forwardSign, 0f, 0f));

            float followThrough = 0.22f;
            while (followThrough > 0f)
            {
                float dt = Time.deltaTime;
                followThrough -= dt;
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, dt);
                yield return null;
            }
        }

        private IEnumerator ReactToShotRoutine(ShotMetadata meta)
        {
            bool isAcrobatic = meta.shotType == ShotType.OverheadKick || meta.shotType == ShotType.AcrobaticVolley;
            bool isCloneShot = meta.shotType == ShotType.CloneShot;
            bool isFireTornado = meta.shotType == ShotType.FireTornado;
            float quality = meta.shotQuality01;

            Vector3 shooterPos = meta.shooter != null ? meta.shooter.transform.position : Vector3.zero;
            float shotDist = meta.shooter != null
                ? Vector2.Distance(
                    new Vector2(shooterPos.x, shooterPos.z),
                    new Vector2(_homeGoalCenter.x, _homeGoalCenter.z))
                : 20f;
            bool fromBehindHalfway = (meta.shooter != null && (shooterPos.x * defendingGoalSign) <= 0f) || shotDist >= 44.0f;

            // 민첩하고 자연스러운 골키퍼 반사신경 (분신 슛·파이어 토네이도에는 압도되어 반응이 늦어짐!)
            float baseReflex = Mathf.Lerp(0.095f, 0.165f, Mathf.Clamp01(quality));
            if (shotDist < 12.5f) baseReflex += 0.018f;
            if (isAcrobatic) baseReflex += 0.032f;
            if (isCloneShot) baseReflex += 0.085f;
            if (isFireTornado) baseReflex += 0.068f;

            yield return new WaitForSeconds(baseReflex);

            if (ball == null) yield break;

            // 장거리 / 하프라인 뒤에서 날아오는 슛은 공이 골문 앞 20m 안쪽으로 들어올 때까지 미리 스텝을 밟아 코스를 따라간 뒤 정확한 타이밍에 다이빙!
            float waitGuardTimer = 0f;
            while (ball != null && ball.CurrentOwner == null && waitGuardTimer < 2.8f)
            {
                float currentDistToGoalX = Mathf.Abs(ball.transform.position.x - _homeGoalCenter.x);
                if (currentDistToGoalX <= 20.5f || (ball.Rb != null && ball.Rb.linearVelocity.x * defendingGoalSign <= 2.0f))
                    break;

                waitGuardTimer += Time.deltaTime;
                yield return null;
            }

            if (ball == null) yield break;

            // 커브 예측률 68% (하프라인 뒤 초장거리 슛은 궤적을 95% 완벽히 읽음!)
            float curveRead = fromBehindHalfway ? 0.97f : 0.90f;
            Vector3 predictedCross = meta.targetPoint;
            if (PredictGoalPlaneCrossing(out Vector3 simCross, out float _, curveReadFactor: curveRead))
            {
                predictedCross = simCross;
            }

            float targetZ = Mathf.Clamp(predictedCross.z, -ShotCalculator.GoalHalfWidth - 0.15f, ShotCalculator.GoalHalfWidth + 0.15f);
            float targetY = Mathf.Clamp(predictedCross.y, 0.25f, ShotCalculator.GoalHeight + 0.20f);
            float cornerDepth01 = Mathf.InverseLerp(1.05f, ShotCalculator.GoalHalfWidth - 0.22f, Mathf.Abs(targetZ));

            // 골키퍼 난이도 소폭 상향 조정 ("좀 더 아주 좀만 더 잘 막게" + 하프라인 뒤 이상한 슛은 확실히 선방!):
            float attackEdge01 = Mathf.Clamp01(Mathf.InverseLerp(0.35f, 0.98f, quality) * 0.60f + cornerDepth01 * 0.52f);
            float saveChance = Mathf.Lerp(0.88f, 0.38f, attackEdge01);

            if (isAcrobatic)
                saveChance -= 0.11f;
            if (isCloneShot)
                saveChance -= 0.24f;
            if (isFireTornado)
                saveChance -= 0.23f;
            if (meta.shotType == ShotType.HissatsuSuper)
                saveChance -= 0.26f;
            if (meta.shotType == ShotType.ChipShot)
            {
                float offLineDist = Mathf.Abs(transform.position.x - _homeGoalCenter.x);
                saveChance -= Mathf.Lerp(0.14f, 0.42f, Mathf.InverseLerp(1.8f, 7.5f, offLineDist));
            }
            if (meta.shotType == ShotType.LowDriven)
                saveChance -= 0.09f;

            if (shotDist > 25f)
                saveChance += Mathf.InverseLerp(25f, 44f, shotDist) * 0.28f;
            if (meta.usedWeakFoot)
                saveChance += 0.18f;

            if (fromBehindHalfway)
                saveChance = Mathf.Max(saveChance, 0.97f); // 하프라인 뒤에서 찬 장거리 슛은 골키퍼가 안정적으로 캐치/선방!
            else if (!isCloneShot && !isFireTornado && Mathf.Abs(targetZ - transform.position.z) < 0.96f && shotDist > 8.5f)
                saveChance = Mathf.Max(saveChance, 0.85f); // 정면 근처 코스는 든든하게 선방!

            saveChance = Mathf.Clamp(saveChance, 0.16f, 0.97f);
            _fullGloveStretchOnCurrentShot = UnityEngine.Random.value < saveChance;

            float destZ;
            if (_fullGloveStretchOnCurrentShot)
            {
                float readErrorZ = fromBehindHalfway ? UnityEngine.Random.Range(-0.06f, 0.06f) : UnityEngine.Random.Range(-0.12f, 0.12f);
                destZ = Mathf.Clamp(targetZ + readErrorZ, -ShotCalculator.GoalHalfWidth + 0.14f, ShotCalculator.GoalHalfWidth - 0.14f);
            }
            else if (isCloneShot && UnityEngine.Random.value < 0.60f)
            {
                // 분신 슛 교란 효과: 골키퍼가 가짜 분신에 속아 반대 방향으로 역동작 다이빙!
                float fakeSideSign = targetZ >= 0f ? -1f : 1f;
                destZ = Mathf.Clamp(fakeSideSign * UnityEngine.Random.Range(1.45f, 2.75f), -ShotCalculator.GoalHalfWidth + 0.20f, ShotCalculator.GoalHalfWidth - 0.20f);
            }
            else
            {
                // 키퍼가 뚫리는 슛일 때: 공 쪽으로 몸을 날리되 손끝이 0.92~1.26m 아슬아슬하게 못 미쳐 골문 구석으로 빨려 들어가도록 연출!
                float shortSign = Mathf.Abs(transform.position.z - targetZ) > 0.15f
                    ? Mathf.Sign(transform.position.z - targetZ)
                    : (targetZ >= 0f ? -1f : 1f);
                float missGap = UnityEngine.Random.Range(0.92f, 1.26f);
                destZ = Mathf.Clamp(targetZ + shortSign * missGap, -ShotCalculator.GoalHalfWidth + 0.20f, ShotCalculator.GoalHalfWidth - 0.20f);
            }

            float divePlaneX = defendingGoalSign * (ShotCalculator.PitchHalfLength - 0.92f);

            _diveTargetPos = new Vector3(divePlaneX, 0f, destZ);
            _diveTotalDuration = 0.78f;
            _diveTimer = _diveTotalDuration;
            _diveJumpHeight = targetY > 1.32f ? Mathf.Clamp((targetY - 1.18f) * 0.48f, 0.16f, 0.64f) : 0.06f;

            if (visualRig != null)
            {
                float diveSign = Mathf.Sign(destZ - transform.position.z);
                if (Mathf.Abs(destZ - transform.position.z) > 0.35f)
                {
                    float localRightDot = Vector3.Dot(Vector3.forward * diveSign, transform.right);
                    visualRig.TriggerKeeperDive(localRightDot >= 0f ? 1f : -1f, 0.68f);
                }
            }
        }

        /// <summary>
        /// 현재 공의 속도·마그누스 커브·중력·댐핑을 수치 적분하여 골라인 평면 통과 위치(Y, Z) 계산
        /// </summary>
        private bool PredictGoalPlaneCrossing(out Vector3 crossingPoint, out float timeToCross, float curveReadFactor = 0.68f)
        {
            crossingPoint = Vector3.zero;
            timeToCross = 99f;

            if (ball == null || ball.Rb == null)
                return false;

            Vector3 pos = ball.transform.position;
            Vector3 vel = ball.Rb.linearVelocity;
            if (vel.x * defendingGoalSign <= 3.0f)
                return false;

            float goalPlaneX = defendingGoalSign * (ShotCalculator.PitchHalfLength - 0.90f);
            float k = Mathf.Max(0.01f, ball.Rb.linearDamping);
            Vector3 curveAcc = ball.ActiveCurveAcceleration * curveReadFactor;
            float remCurve = ball.RemainingCurveTime;

            const float dtStep = 0.04f;
            float simTime = 0f;

            for (int step = 0; step < 80; step++)
            {
                Vector3 prevPos = pos;
                Vector3 acc = Physics.gravity + (simTime < remCurve ? curveAcc : Vector3.zero);
                vel += acc * dtStep;
                vel *= Mathf.Exp(-k * dtStep);
                pos += vel * dtStep;
                simTime += dtStep;

                if (pos.y < SoccerBall.BallRadius)
                {
                    pos.y = SoccerBall.BallRadius;
                    if (vel.y < 0f) vel.y = -vel.y * 0.55f;
                }

                bool crossed = defendingGoalSign > 0
                    ? (prevPos.x <= goalPlaneX && pos.x >= goalPlaneX)
                    : (prevPos.x >= goalPlaneX && pos.x <= goalPlaneX);

                if (crossed)
                {
                    float frac = Mathf.InverseLerp(prevPos.x, pos.x, goalPlaneX);
                    crossingPoint = Vector3.Lerp(prevPos, pos, frac);
                    timeToCross = simTime;
                    return true;
                }
            }

            return false;
        }

        private void Update()
        {
            if (ball == null) return;

            if (_godHandArmedTimer > 0f)
                _godHandArmedTimer -= Time.unscaledDeltaTime;
            if (_gkSkillCooldown > 0f)
                _gkSkillCooldown = Mathf.Max(0f, _gkSkillCooldown - Time.deltaTime);

            if (IsPlayerControllingKeeper)
            {
                UpdatePlayerControlledKeeper(Time.deltaTime);
                return;
            }

            if (_isPerformingGodHand || _isHoldingBall)
                return;

            if (IsTakingGoalKick)
            {
                if (visualRig != null)
                    visualRig.UpdateProceduralAnimation(Vector3.zero, false, Time.deltaTime);
                return;
            }

            // 갓 핸드가 준비(대기)된 상태에서 일반 시점으로 날아오던 공이 골키퍼 근처에 도달하는 바로 그 순간 갓 핸드 발동!!
            if (_godHandArmedTimer > 0f && GodHandUsesRemaining > 0 && IsBallNearKeeperForGodHand())
            {
                TryTriggerGodHandNow();
                return;
            }

            float dt = Time.deltaTime;
            if (_saveCooldown > 0f) _saveCooldown -= dt;

            if (!ball.IsSuperShotActive)
                _hasJudgedCurrentSuperShot = false;

            // 정식 슈팅이 아닌 상대 굴절 루즈볼이 골문 안쪽으로 흘러들 때만 보조 반응 다이빙!
            // (아군 백패스에는 절대 랜덤 미스 다이빙을 쓰지 않고 100% 정확하게 발로 트래핑!)
            if (_diveTimer <= 0f && !_hasJudgedCurrentSuperShot && !ball.IsSuperShotActive && ball.CurrentOwner == null && ball.Rb != null && IsBallFromOpponent())
            {
                if (ball.Rb.linearVelocity.x * defendingGoalSign > 7.5f &&
                    PredictGoalPlaneCrossing(out Vector3 fastCross, out float tCross, 0.72f) &&
                    tCross < 0.85f &&
                    Mathf.Abs(fastCross.z) <= ShotCalculator.GoalHalfWidth + 0.50f)
                {
                    _fullGloveStretchOnCurrentShot = UnityEngine.Random.value < 0.76f;
                    float offset = _fullGloveStretchOnCurrentShot ? 0f : (fastCross.z >= 0f ? -1.05f : 1.05f);
                    _diveTargetPos = new Vector3(
                        defendingGoalSign * (ShotCalculator.PitchHalfLength - 0.92f),
                        0f,
                        Mathf.Clamp(fastCross.z + offset, -ShotCalculator.GoalHalfWidth + 0.20f, ShotCalculator.GoalHalfWidth - 0.20f));
                    _diveTotalDuration = 0.58f;
                    _diveTimer = _diveTotalDuration;
                    _diveJumpHeight = fastCross.y > 1.35f ? 0.44f : 0.06f;
                }
            }

            Vector3 desiredPlanarPos;
            float moveSpeed;
            float currentY = 0f;
            float gkTopSpeed = Profile != null ? Profile.EffectiveTopSpeed : 6.3f;

            bool isTeammateBackpass = IsTeammateBackpassIncoming();

            if (_diveTimer > 0f && !isTeammateBackpass)
            {
                _diveTimer -= dt;
                desiredPlanarPos = _diveTargetPos;
                moveSpeed = 10.3f; // 전체 템포에 맞춰 탄력 있는 다이빙 속도

                float phase = 1f - Mathf.Clamp01(_diveTimer / Mathf.Max(0.05f, _diveTotalDuration));
                currentY = Mathf.Sin(phase * Mathf.PI) * _diveJumpHeight;
            }
            else if (isTeammateBackpass && ball.Rb != null)
            {
                // 아군 백패스 수신: 골라인 앞 안전 위치에서 공의 진행 궤적을 정확히 가로막아 발로 깔끔하게 트래핑!
                _diveTimer = 0f;
                Vector3 ballPos = ball.transform.position;
                Vector3 bVel = new Vector3(ball.Rb.linearVelocity.x, 0f, ball.Rb.linearVelocity.z);
                float bSpeed = bVel.magnitude;

                Vector3 interceptSpot = ballPos + bVel * Mathf.Clamp(bSpeed * 0.032f, 0.06f, 0.30f);
                if (bVel.x * defendingGoalSign > 2.2f && PredictGoalPlaneCrossing(out Vector3 crossPt, out float crossT, 0.95f) && crossT < 2.2f)
                {
                    // 골라인 앞 2.2m 안전 선상에서 백패스를 정확히 정면 차단!
                    float safeMeetX = defendingGoalSign * (ShotCalculator.PitchHalfLength - 2.25f);
                    float tToSafe = Mathf.Abs(bVel.x) > 0.25f ? Mathf.Clamp((safeMeetX - ballPos.x) / bVel.x, 0f, 1.4f) : 0f;
                    Vector3 safeMeet = ballPos + bVel * tToSafe;
                    safeMeet.x = safeMeetX;
                    safeMeet.z = Mathf.Lerp(safeMeet.z, crossPt.z, 0.35f);
                    interceptSpot = safeMeet;
                }

                interceptSpot.x = defendingGoalSign > 0
                    ? Mathf.Clamp(interceptSpot.x, ShotCalculator.PitchHalfLength - 15.8f, ShotCalculator.PitchHalfLength - 2.1f)
                    : Mathf.Clamp(interceptSpot.x, -ShotCalculator.PitchHalfLength + 2.1f, -ShotCalculator.PitchHalfLength + 15.8f);
                interceptSpot.z = Mathf.Clamp(interceptSpot.z, -19.0f, 19.0f);
                interceptSpot.y = 0f;

                desiredPlanarPos = interceptSpot;
                moveSpeed = Mathf.Max(gkTopSpeed * 1.42f, 9.8f);
            }
            else if (_manualRushOutActive && ball != null)
            {
                // FIFA [W] 홀드 골키퍼 전진(GK Rush Out): 골라인을 박차고 나와 공/상대 공격수와의 각도를 좁히며 전력 돌진!
                Vector3 ballPos = ball.transform.position;
                Vector3 targetPos = new Vector3(ballPos.x, 0f, ballPos.z);

                float maxOutX = 19.5f;
                targetPos.x = defendingGoalSign > 0
                    ? Mathf.Clamp(targetPos.x, ShotCalculator.PitchHalfLength - maxOutX, ShotCalculator.PitchHalfLength - 0.85f)
                    : Mathf.Clamp(targetPos.x, -ShotCalculator.PitchHalfLength + 0.85f, -ShotCalculator.PitchHalfLength + maxOutX);
                targetPos.z = Mathf.Clamp(targetPos.z, -ShotCalculator.PitchHalfWidth + 4.5f, ShotCalculator.PitchHalfWidth - 4.5f);

                desiredPlanarPos = targetPos;
                moveSpeed = gkTopSpeed * 1.18f;
            }
            else
            {
                // 골키퍼 기본 포지셔닝 (공의 예상 골라인 궤적까지 함께 고려하여 장거리 슛을 미리 따라감!)
                Vector3 ballPos = ball.transform.position;
                Vector3 fromGoalToBall = ballPos - _homeGoalCenter;
                fromGoalToBall.y = 0f;
                float distFromGoal = fromGoalToBall.magnitude;
                Vector3 bisectorDir = fromGoalToBall.sqrMagnitude > 0.01f
                    ? fromGoalToBall.normalized
                    : new Vector3(-defendingGoalSign, 0f, 0f);

                float stepOut;
                if (distFromGoal < 10.5f)
                    stepOut = Mathf.Lerp(3.25f, 2.20f, distFromGoal / 10.5f);
                else if (distFromGoal < 26.0f)
                    stepOut = Mathf.Lerp(2.20f, 1.35f, (distFromGoal - 10.5f) / 15.5f);
                else
                    stepOut = 1.20f;

                Vector3 guardPos = _homeGoalCenter + bisectorDir * stepOut;

                // 장거리 슛이 날아오는 중이면 골라인 통과 예상 Z위치 쪽으로 미리 사이드 스텝 이동!
                if (ball.CurrentOwner == null && ball.Rb != null && ball.Rb.linearVelocity.x * defendingGoalSign > 6.0f &&
                    PredictGoalPlaneCrossing(out Vector3 trackCross, out float _, 0.70f))
                {
                    guardPos.z = Mathf.Lerp(guardPos.z, trackCross.z, 0.65f);
                }

                float maxGuardZ = ShotCalculator.GoalHalfWidth - 0.65f;
                guardPos.z = Mathf.Clamp(guardPos.z, -maxGuardZ, maxGuardZ);
                guardPos.x = defendingGoalSign > 0
                    ? Mathf.Clamp(guardPos.x, ShotCalculator.PitchHalfLength - 3.6f, ShotCalculator.PitchHalfLength - 0.85f)
                    : Mathf.Clamp(guardPos.x, -ShotCalculator.PitchHalfLength + 0.85f, -ShotCalculator.PitchHalfLength + 3.6f);

                desiredPlanarPos = new Vector3(guardPos.x, 0f, guardPos.z);
                moveSpeed = gkTopSpeed * 0.90f;

                // 상대팀이 찬 공(패스·스루패스·크로스·느린 슛)이 우리 페널티 박스 안으로 굴러/날아 들어오면
                // 멀리 차버리지 않고 직접 다가가 양손으로 안전하게 캐치하도록 능동 마중 이동!
                if (ball.CurrentOwner == null && !ball.IsHeldByGoalkeeper && ball.Rb != null && IsBallFromOpponent() && IsInsideOwnPenaltyBox(ballPos))
                {
                    Vector3 bVel = ball.Rb.linearVelocity;
                    float bSpeed = bVel.magnitude;
                    float ballDistToGoal = Vector2.Distance(
                        new Vector2(ballPos.x, ballPos.z),
                        new Vector2(_homeGoalCenter.x, _homeGoalCenter.z));
                    bool headingTowardBox = (bVel.x * defendingGoalSign >= -1.5f) || bSpeed < 7.5f;
                    bool canClaimFirst = ballDistToGoal <= 14.5f && IsKeeperCloserToBallThanOpponents(ballPos);

                    if (headingTowardBox && canClaimFirst && (!ball.IsSuperShotActive || bSpeed < 16.0f))
                    {
                        Vector3 leadPos = ballPos + new Vector3(bVel.x, 0f, bVel.z) * Mathf.Clamp(bSpeed * 0.025f, 0f, 0.25f);
                        leadPos.x = defendingGoalSign > 0
                            ? Mathf.Clamp(leadPos.x, ShotCalculator.PitchHalfLength - 15.6f, ShotCalculator.PitchHalfLength - 0.85f)
                            : Mathf.Clamp(leadPos.x, -ShotCalculator.PitchHalfLength + 0.85f, -ShotCalculator.PitchHalfLength + 15.6f);
                        leadPos.z = Mathf.Clamp(leadPos.z, -18.5f, 18.5f);
                        desiredPlanarPos = new Vector3(leadPos.x, 0f, leadPos.z);
                        moveSpeed = gkTopSpeed * 1.12f;
                    }
                }
            }

            Vector3 prevPlanar = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 nextPlanar = Vector3.MoveTowards(prevPlanar, desiredPlanarPos, moveSpeed * dt);
            transform.position = new Vector3(nextPlanar.x, currentY, nextPlanar.z);
            _currentVelocity = dt > 0.0001f ? (nextPlanar - prevPlanar) / dt : Vector3.zero;

            // 항상 공 방향 주시
            Vector3 lookDir = ball.transform.position - transform.position;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir.normalized), dt * 13f);
            }

            if (visualRig != null)
                visualRig.UpdateProceduralAnimation(_currentVelocity, false, dt);

            CheckParryOrClear();

            if (ball != null)
            {
                _prevBallPlanarPos = new Vector2(ball.transform.position.x, ball.transform.position.z);
                _hasPrevBallPos = true;
            }
        }

        private bool IsTeammateBackpassIncoming()
        {
            if (ball == null || ball.CurrentOwner != null || ball.IsHeldByGoalkeeper || ball.Rb == null)
                return false;
            if (IsBallFromOpponent())
                return false;

            bool fromTeammate = ball.LastTouchTeamSign == -defendingGoalSign
                || (ball.LastTouchPlayer != null && ball.LastTouchPlayer.attackingGoalSign != defendingGoalSign);
            if (!fromTeammate)
                return false;

            Vector3 bp = ball.transform.position;
            Vector3 vel = ball.Rb.linearVelocity;
            bool inOwnHalf = bp.x * defendingGoalSign > 2.0f;
            bool headingToOwnGoal = vel.x * defendingGoalSign > 0.35f;
            return (inOwnHalf && headingToOwnGoal) || IsInsideOwnPenaltyBox(bp);
        }

        private static float DistancePointToSegment2D(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float sqrLen = ab.sqrMagnitude;
            if (sqrLen < 0.0001f)
                return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / sqrLen);
            return Vector2.Distance(p, a + ab * t);
        }

        private bool IsBallFromOpponent()
        {
            if (ball == null) return false;
            if (ball.LastTouchTeamSign == defendingGoalSign)
                return true;
            if (ball.LastTouchPlayer != null && ball.LastTouchPlayer.attackingGoalSign == defendingGoalSign)
                return true;
            return false;
        }

        private bool IsInsideOwnPenaltyBox(Vector3 pos)
        {
            bool insideX = defendingGoalSign > 0
                ? pos.x >= ShotCalculator.PitchHalfLength - 16.5f
                : pos.x <= -ShotCalculator.PitchHalfLength + 16.5f;
            return insideX && Mathf.Abs(pos.z) <= 20.16f;
        }

        private bool IsKeeperCloserToBallThanOpponents(Vector3 ballPos)
        {
            float keeperDist = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(ballPos.x, ballPos.z));

            if (OpponentOutfield != null)
            {
                for (int i = 0; i < OpponentOutfield.Count; i++)
                {
                    SoccerPlayerController opp = OpponentOutfield[i];
                    if (opp == null || opp.IsSentOff) continue;
                    float oppDist = Vector2.Distance(
                        new Vector2(opp.transform.position.x, opp.transform.position.z),
                        new Vector2(ballPos.x, ballPos.z));
                    if (oppDist < keeperDist - 0.85f)
                        return false;
                }
            }
            return true;
        }

        private void CheckParryOrClear()
        {
            if (_saveCooldown > 0f || _isHoldingBall || _isPerformingGodHand || ball == null || ball.Rb == null || ball.IsLockedForCinematic)
                return;

            // FIFA [W] 골키퍼 전진(Rush Out) 중 상대 공격수 발앞 1.90m 이내로 돌진했을 때 과감히 몸을 날려 공을 낚아챔!
            if (_manualRushOutActive && ball.CurrentOwner != null && ball.CurrentOwner.attackingGoalSign == defendingGoalSign)
            {
                float rushDist = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(ball.transform.position.x, ball.transform.position.z));
                if (rushDist <= 1.90f && ball.HeightAboveGround <= 1.65f)
                {
                    SoccerPlayerController oppCarrier = ball.CurrentOwner;
                    oppCarrier.ApplyBriefStumble((oppCarrier.transform.position - transform.position).normalized * 3.0f, 0.48f);
                    ball.ReleaseFromOwner(oppCarrier, 0.60f);
                    _manualRushOutActive = false;
                    StartCatchFromNormalSave(isDivingSave: true);
                    return;
                }
            }

            if (ball.CurrentOwner != null)
                return;

            Vector3 ballPos = ball.transform.position;
            float speed = ball.Rb.linearVelocity.magnitude;
            bool fromOpponent = IsBallFromOpponent();
            bool inOwnBox = IsInsideOwnPenaltyBox(transform.position) || IsInsideOwnPenaltyBox(ballPos);

            // 키퍼 몸통~양손 글러브 3D 세이브/캐치 캡슐 범위 계산 (고속 백패스 프레임 관통 방지를 위해 이전 프레임~현재 선분 거리도 함께 체크!)
            float keeperCenterY = transform.position.y + 1.16f;
            float dy = Mathf.Abs(ballPos.y - keeperCenterY);
            Vector2 keeperXZ = new Vector2(transform.position.x, transform.position.z);
            Vector2 ballXZ = new Vector2(ballPos.x, ballPos.z);
            float planarDist = Vector2.Distance(keeperXZ, ballXZ);
            float sweptPlanarDist = _hasPrevBallPos
                ? Mathf.Min(planarDist, DistancePointToSegment2D(keeperXZ, _prevBallPlanarPos, ballXZ))
                : planarDist;

            // 1. 상대팀이 찬 공(슛·패스·스루패스·크로스·굴절 루즈볼 포함)이 골키퍼에게 왔을 때:
            //    멀리 차내거나 펀칭하지 않고 페널티 박스 안에서 양손으로 안전하게 캐치!!
            if (fromOpponent && inOwnBox)
            {
                bool headingToGoal = ball.Rb.linearVelocity.x * defendingGoalSign > 0.25f;
                if (ball.IsSuperShotActive)
                {
                    if (!headingToGoal)
                        return;

                    float maxPlanarReach = _fullGloveStretchOnCurrentShot
                        ? (_diveTimer > 0f ? 1.56f : 1.34f)
                        : 0.62f;
                    float maxVerticalHalfSpan = _fullGloveStretchOnCurrentShot ? 1.28f : 0.72f;

                    if (planarDist <= maxPlanarReach && dy <= maxVerticalHalfSpan)
                    {
                        bool isDivingSave = _diveTimer > 0f || speed > 21f;
                        if (DynamicSoccerCamera.Instance != null)
                            DynamicSoccerCamera.Instance.TriggerImpactShake(0.18f, 0.14f);
                        OnSaveMade?.Invoke(this, isDivingSave);
                        StartCatchFromNormalSave(isDivingSave);
                        return;
                    }
                }
                else
                {
                    // 상대의 패스·스루패스·크로스·느린 공: 박스 안에서 골키퍼 손에 닿으면 100% 양손 캐치!
                    bool canReachPassOrLoose = sweptPlanarDist <= 1.78f && dy <= 1.48f;
                    if (canReachPassOrLoose && (headingToGoal || speed <= 11.0f || planarDist <= 1.48f))
                    {
                        StartCatchFromNormalSave(isDivingSave: false);
                        return;
                    }
                }
                return;
            }

            // 2. 아군 백패스 수신 (속도 제한 없음!):
            //    강한 땅볼 패스나 백패스가 키퍼 발옆을 스쳐 자책골로 들어가는 현상을 100% 차단하고 발로 안전하게 트래핑!
            bool fromTeammate = !fromOpponent && (ball.LastTouchTeamSign == -defendingGoalSign
                || (ball.LastTouchPlayer != null && ball.LastTouchPlayer.attackingGoalSign != defendingGoalSign));
            if (fromTeammate)
            {
                float distToOwnGoalLine = ShotCalculator.PitchHalfLength - ballPos.x * defendingGoalSign;
                bool urgentGoalLineSave = distToOwnGoalLine <= 3.2f
                    && Mathf.Abs(ballPos.z) <= ShotCalculator.GoalHalfWidth + 0.85f
                    && ball.Rb.linearVelocity.x * defendingGoalSign > 0.15f
                    && sweptPlanarDist <= 4.5f;
                bool normalFootTrap = sweptPlanarDist <= 2.35f && ball.HeightAboveGround <= 2.25f;

                if (normalFootTrap || urgentGoalLineSave)
                {
                    // 먼저 공을 골라인 앞 안전 지점에 즉시 세워 자책골 원천 차단!
                    Vector3 safePos = transform.position;
                    safePos.x = defendingGoalSign > 0
                        ? Mathf.Clamp(safePos.x, ShotCalculator.PitchHalfLength - 16.0f, ShotCalculator.PitchHalfLength - 2.2f)
                        : Mathf.Clamp(safePos.x, -ShotCalculator.PitchHalfLength + 2.2f, -ShotCalculator.PitchHalfLength + 16.0f);
                    safePos.y = 0f;
                    transform.position = safePos;

                    ball.Rb.linearVelocity = Vector3.zero;
                    ball.Rb.angularVelocity = Vector3.zero;
                    Vector3 footSpot = transform.position + new Vector3(-defendingGoalSign * 0.62f, SoccerBall.BallRadius, 0f);
                    ball.transform.position = footSpot;

                    if (defendingGoalSign < 0)
                    {
                        // 플레이어 팀 골키퍼: 발밑 트래핑 후 즉시 GK 직접 조작(드리블/패스) 모드로 자연스럽게 전환!
                        BeginPlayerKeeperFootControlMode();
                    }
                    else
                    {
                        // AI 팀 골키퍼: 안전하게 트래핑한 뒤 가까운 열린 동료에게 짧은 패스 배급!
                        ExecuteKeeperDistribution(isThrow: false, isLob: false, isLongKick: false, preferredDir: new Vector3(-defendingGoalSign, 0f, 0f));
                    }
                    return;
                }
                return;
            }

            // 3. 박스 바깥 또는 주인 없는 중립 루즈볼 처리
            if (sweptPlanarDist <= 1.65f && dy <= 1.35f && speed <= 18.0f)
            {
                if (inOwnBox && ball.LastTouchTeamSign == 0)
                {
                    StartCatchFromNormalSave(isDivingSave: false);
                    return;
                }

                ExecuteKeeperDistribution(isThrow: false, isLob: false, isLongKick: false, preferredDir: new Vector3(-defendingGoalSign, 0f, 0f));
            }
        }
    }
}
