using System.Collections.Generic;
using Soccer3D.Visuals;
using UnityEngine;

namespace Soccer3D.Gameplay
{
    public enum RefereeCardType
    {
        None = 0,
        Yellow = 1,
        SecondYellowRed = 2,
        DirectRed = 3
    }

    /// <summary>
    /// 3D 축구 심판(Referee):
    /// - 물리 콜라이더를 전혀 두지 않아 공·선수와 절대 충돌하지 않으며,
    /// - 공의 이동 경로(예측 궤적 포함)와 다가오는 22명 선수들을 실시간으로 민첩하게 회피해 경기에 직접적인 방해를 주지 않는다.
    /// - 거친 태클 반칙 발생 시 반칙 지점으로 달려가 휘슬을 불고 3D 옐로카드/레드카드를 하늘로 높이 치켜드는 연출을 수행한다.
    /// </summary>
    public class RefereeController : MonoBehaviour
    {
        private SoccerBall _ball;
        private IReadOnlyList<SoccerPlayerController> _allPlayers;
        private GoalkeeperAI _blueKeeper;
        private GoalkeeperAI _redKeeper;

        private Vector3 _planarVelocity;
        private float _walkCycle;

        // 반칙 판정 카드 제시 · 선수 항의 대응 · VAR 온필드 리뷰 · 판정 번복 연출 상태
        private bool _isShowingCardSequence;
        private bool _isInProtestArgument;
        private bool _isInVarReview;
        private bool _isInOverturnGesture;
        private float _cardSeqTimer;
        private float _cardSeqDuration;
        private Vector3 _cardTargetPos;
        private Transform _cardOffenderTransform;
        private RefereeCardType _activeCardType = RefereeCardType.None;
        private bool _isPlayingActive = true;

        // 터치라인 중앙 3D VAR 온필드 모니터 스탠드 (콜라이더 0개!)
        private Transform _varMonitorRoot;
        public Vector3 VarMonitorWorldPos => new Vector3(0f, 0f, -ShotCalculator.PitchHalfWidth - 1.65f);

        // 3D 심판 프로시저럴 리깅 파츠 (콜라이더 0개 — 완전 비간섭!)
        private Transform _bodyRoot;
        private Transform _spine;
        private Transform _head;
        private Transform _leftHip;
        private Transform _leftKnee;
        private Transform _rightHip;
        private Transform _rightKnee;
        private Transform _leftShoulder;
        private Transform _leftElbow;
        private Transform _rightShoulder;
        private Transform _rightElbow;
        private GameObject _yellowCardMesh;
        private GameObject _redCardMesh;
        private Renderer _yellowCardRenderer;
        private Renderer _redCardRenderer;

        // 심판 대각선 포지셔닝 선호 부호 (실제 FIFA 대각선 주심 시스템)
        private float _diagonalSideSign = 1f;
        private float _dodgeUrgency;

        public void Initialize(
            SoccerBall ball,
            IReadOnlyList<SoccerPlayerController> allPlayers,
            GoalkeeperAI blueKeeper,
            GoalkeeperAI redKeeper)
        {
            _ball = ball;
            _allPlayers = allPlayers;
            _blueKeeper = blueKeeper;
            _redKeeper = redKeeper;

            BuildRefereeVisual();
            BuildSidelineVarMonitorStand();
            ResetForKickoff();
        }

        public void SetMatchPlaying(bool playing)
        {
            _isPlayingActive = playing;
        }

        public void ResetForKickoff()
        {
            _isShowingCardSequence = false;
            _activeCardType = RefereeCardType.None;
            _cardSeqTimer = 0f;
            _planarVelocity = Vector3.zero;
            SetHeldCardVisual(RefereeCardType.None);
            transform.position = new Vector3(-2.5f, 0f, -12.5f);
            transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
        }

        /// <summary>
        /// 반칙 발생 시 심판이 반칙 선수 앞으로 달려가 휘슬을 불고 3D 옐로/레드카드를 높이 들어올리는 연출 시작!
        /// </summary>
        public void BeginCardSequence(Vector3 foulSpot, SoccerPlayerController offender, RefereeCardType cardType, float duration = 2.0f)
        {
            _isShowingCardSequence = true;
            _cardSeqTimer = 0f;
            _cardSeqDuration = Mathf.Max(1.1f, duration);
            _activeCardType = cardType;
            _cardOffenderTransform = offender != null ? offender.transform : null;

            Vector3 offenderPos = _cardOffenderTransform != null ? _cardOffenderTransform.position : foulSpot;
            Vector3 fromRef = transform.position - offenderPos;
            fromRef.y = 0f;
            if (fromRef.sqrMagnitude < 0.04f)
                fromRef = new Vector3(0f, 0f, -1f);
            else
                fromRef.Normalize();

            // 반칙 선수 정면 ~2.6m 앞(관중석 카메라 쪽으로 살짝 비켜서 카드가 잘 보이도록!)
            Vector3 standDir = Vector3.Slerp(fromRef, new Vector3(fromRef.x, 0f, -0.75f).normalized, 0.35f).normalized;
            _cardTargetPos = offenderPos + standDir * 2.55f;
            _cardTargetPos.x = Mathf.Clamp(_cardTargetPos.x, -ShotCalculator.PitchHalfLength + 2.5f, ShotCalculator.PitchHalfLength - 2.5f);
            _cardTargetPos.z = Mathf.Clamp(_cardTargetPos.z, -ShotCalculator.PitchHalfWidth + 2.5f, ShotCalculator.PitchHalfWidth - 2.5f);
            _cardTargetPos.y = 0f;

            // 심판이 반칙 지점에서 너무 멀면 빠르게 화면 안으로 접근하도록 적당히 위치 보정
            float dist = Vector3.Distance(transform.position, _cardTargetPos);
            if (dist > 14f)
            {
                Vector3 toRef = (transform.position - _cardTargetPos).normalized;
                transform.position = _cardTargetPos + toRef * 9.5f;
            }

            SetHeldCardVisual(RefereeCardType.None);
        }

        public void BeginProtestArgumentPhase(Transform protester, RefereeCardType cardType, float duration = 3.2f)
        {
            _isShowingCardSequence = true;
            _isInProtestArgument = true;
            _cardSeqTimer = 0f;
            _cardSeqDuration = Mathf.Max(1.2f, duration);
            _activeCardType = cardType;
            _cardOffenderTransform = protester;
            _planarVelocity = Vector3.zero;

            if (protester != null)
            {
                // 항의하는 선수 바로 정면 1.95m 위치에서 단호하게 대치!
                Vector3 fwd = protester.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.right;
                fwd.Normalize();
                Vector3 standPos = protester.position + fwd * 1.95f;
                standPos.x = Mathf.Clamp(standPos.x, -ShotCalculator.PitchHalfLength + 2.2f, ShotCalculator.PitchHalfLength - 2.2f);
                standPos.z = Mathf.Clamp(standPos.z, -ShotCalculator.PitchHalfWidth + 2.2f, ShotCalculator.PitchHalfWidth - 2.2f);
                standPos.y = 0f;
                transform.position = standPos;
                Vector3 lookBack = protester.position - standPos;
                lookBack.y = 0f;
                if (lookBack.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(lookBack.normalized, Vector3.up);
            }
            SetHeldCardVisual(cardType);
        }

        /// <summary>
        /// 심판이 항의를 듣다가 애매하다고 판단해 양손으로 FIFA VAR 네모 TV 사인을 그린 뒤,
        /// 터치라인 VAR 모니터 앞으로 이동해 화면을 정밀 판독하는 연출 시작!
        /// </summary>
        public void BeginVarReviewSequence(float duration = 3.2f)
        {
            _isShowingCardSequence = true;
            _isInProtestArgument = false;
            _isInVarReview = true;
            _isInOverturnGesture = false;
            _cardSeqTimer = 0f;
            _cardSeqDuration = Mathf.Max(1.2f, duration);
            _activeCardType = RefereeCardType.None;
            _planarVelocity = Vector3.zero;
            SetHeldCardVisual(RefereeCardType.None);

            // 터치라인 VAR 모니터 바로 앞(1.45m)에 배치해 모니터 화면을 응시!
            Vector3 monPos = VarMonitorWorldPos;
            transform.position = new Vector3(monPos.x, 0f, monPos.z + 1.45f);
            transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
        }

        /// <summary>
        /// 심판이 항의를 수용하거나 VAR 결과 판정을 번복할 때 양팔을 X자로 교차했다가 펼치며 '노 파울 / 취소!'를 선언!
        /// </summary>
        public void BeginOverturnGesture(Transform protester, float duration = 1.6f)
        {
            _isShowingCardSequence = true;
            _isInProtestArgument = false;
            _isInVarReview = false;
            _isInOverturnGesture = true;
            _cardSeqTimer = 0f;
            _cardSeqDuration = Mathf.Max(0.8f, duration);
            _activeCardType = RefereeCardType.None;
            _cardOffenderTransform = protester;
            _planarVelocity = Vector3.zero;
            SetHeldCardVisual(RefereeCardType.None);
        }

        public void EndCardSequence()
        {
            _isShowingCardSequence = false;
            _isInProtestArgument = false;
            _isInVarReview = false;
            _isInOverturnGesture = false;
            _activeCardType = RefereeCardType.None;
            SetHeldCardVisual(RefereeCardType.None);
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);

            if (_isShowingCardSequence)
            {
                UpdateCardSequence(dt);
                return;
            }

            if (!_isPlayingActive || _ball == null)
            {
                _planarVelocity = Vector3.Lerp(_planarVelocity, Vector3.zero, dt * 8f);
                UpdateRefereeAnimation(dt, showCardPhase: 0f, blowingWhistle: false);
                return;
            }

            UpdateLiveMatchMovement(dt);
            UpdateRefereeAnimation(dt, showCardPhase: 0f, blowingWhistle: false);
        }

        private void UpdateCardSequence(float dt)
        {
            _cardSeqTimer += dt;
            float t = Mathf.Clamp01(_cardSeqTimer / Mathf.Max(0.1f, _cardSeqDuration));

            if (_isInVarReview)
            {
                _planarVelocity = Vector3.zero;
                SetHeldCardVisual(RefereeCardType.None);
                UpdateVarReviewRefereeAnim(t);
                if (_cardSeqTimer >= _cardSeqDuration)
                    EndCardSequence();
                return;
            }

            if (_isInOverturnGesture)
            {
                _planarVelocity = Vector3.zero;
                SetHeldCardVisual(RefereeCardType.None);
                if (_cardOffenderTransform != null)
                {
                    Vector3 lookDir = _cardOffenderTransform.position - transform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir.normalized, Vector3.up), dt * 12f);
                }
                UpdateOverturnRefereeAnim(t);
                if (_cardSeqTimer >= _cardSeqDuration)
                    EndCardSequence();
                return;
            }

            if (_isInProtestArgument)
            {
                _planarVelocity = Vector3.zero;
                if (_cardOffenderTransform != null)
                {
                    Vector3 lookDir = _cardOffenderTransform.position - transform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir.normalized, Vector3.up), dt * 12f);
                }
                SetHeldCardVisual(t < 0.45f ? _activeCardType : RefereeCardType.None);
                UpdateProtestArgumentRefereeAnim(t);
                if (_cardSeqTimer >= _cardSeqDuration)
                    EndCardSequence();
                return;
            }

            Vector3 toSpot = _cardTargetPos - transform.position;
            toSpot.y = 0f;
            float dist = toSpot.magnitude;

            if (dist > 0.35f && t < 0.45f)
            {
                Vector3 moveDir = toSpot / dist;
                float spd = Mathf.Clamp(dist * 3.8f, 4.5f, 10.5f);
                _planarVelocity = Vector3.Lerp(_planarVelocity, moveDir * spd, dt * 12f);
                transform.position += _planarVelocity * dt;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), dt * 14f);
                SetHeldCardVisual(RefereeCardType.None);
                UpdateRefereeAnimation(dt, showCardPhase: 0f, blowingWhistle: true);
            }
            else
            {
                _planarVelocity = Vector3.Lerp(_planarVelocity, Vector3.zero, dt * 14f);
                Vector3 lookTarget = _cardOffenderTransform != null ? _cardOffenderTransform.position : (_cardTargetPos + Vector3.forward);
                Vector3 lookDir = lookTarget - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir.normalized, Vector3.up), dt * 14f);

                bool showCard = _activeCardType != RefereeCardType.None && t >= 0.25f;
                if (showCard)
                {
                    if (_activeCardType == RefereeCardType.SecondYellowRed)
                    {
                        // 경고 누적 퇴장: 먼저 옐로카드 제시(0.25~0.58) -> 이어서 레드카드 높이 치켜듦(0.58~1.00)!
                        SetHeldCardVisual(t < 0.58f ? RefereeCardType.Yellow : RefereeCardType.DirectRed);
                    }
                    else
                    {
                        SetHeldCardVisual(_activeCardType);
                    }
                }
                else
                {
                    SetHeldCardVisual(RefereeCardType.None);
                }

                float raisePhase = showCard ? Mathf.Clamp01((t - 0.25f) / 0.16f) : 0f;
                UpdateRefereeAnimation(dt, showCardPhase: raisePhase, blowingWhistle: t < 0.35f);
            }

            if (_cardSeqTimer >= _cardSeqDuration)
                EndCardSequence();
        }

        private void UpdateLiveMatchMovement(float dt)
        {
            Vector3 myPos = transform.position;
            Vector3 ballPos = _ball.transform.position;
            Vector3 ballVel = (_ball.Rb != null && !_ball.Rb.isKinematic) ? _ball.Rb.linearVelocity : Vector3.zero;
            Vector3 ballVelFlat = new Vector3(ballVel.x, 0f, ballVel.z);

            // 1) FIFA 대각선 주심 포지셔닝: 공에서 ~11~14m 떨어진 시야 확보 지점을 유지 (페널티 박스 중앙 혼잡 구역 회피)
            float desiredZSign = ballPos.z >= 4f ? -1f : (ballPos.z <= -4f ? 1f : _diagonalSideSign);
            _diagonalSideSign = desiredZSign;
            float offsetX = ballPos.x >= 0f ? -8.5f : 8.5f;
            Vector3 anchorTarget = new Vector3(
                Mathf.Clamp(ballPos.x + offsetX, -ShotCalculator.PitchHalfLength + 8f, ShotCalculator.PitchHalfLength - 8f),
                0f,
                Mathf.Clamp(ballPos.z + desiredZSign * 11.5f, -ShotCalculator.PitchHalfWidth + 4.5f, ShotCalculator.PitchHalfWidth - 4.5f));

            Vector3 desiredVel = (anchorTarget - myPos);
            desiredVel.y = 0f;
            float distToAnchor = desiredVel.magnitude;
            if (distToAnchor > 1.2f)
                desiredVel = (desiredVel / distToAnchor) * Mathf.Clamp(distToAnchor * 0.85f, 2.2f, 6.8f);
            else
                desiredVel = Vector3.zero;

            // 2) 공 회피 (현재 위치 반경 7.5m + 빠른 패스/슛 예측 직선 궤적 0.7초 앞까지 미리 비켜섬!)
            Vector3 evadeVec = Vector3.zero;
            _dodgeUrgency = 0f;

            Vector3 fromBall = myPos - ballPos;
            fromBall.y = 0f;
            float distBall = fromBall.magnitude;
            if (distBall < 7.8f)
            {
                Vector3 awayDir = distBall > 0.05f ? (fromBall / distBall) : Vector3.back;
                float urgency = Mathf.Pow(1f - Mathf.Clamp01(distBall / 7.8f), 1.35f);
                evadeVec += awayDir * (14.5f * urgency);
                _dodgeUrgency = Mathf.Max(_dodgeUrgency, urgency);
            }

            float ballSpeed = ballVelFlat.magnitude;
            if (ballSpeed > 3.0f)
            {
                Vector3 bDir = ballVelFlat / ballSpeed;
                float lookDist = Mathf.Min(ballSpeed * 0.75f, 26f);
                Vector3 toMe = myPos - new Vector3(ballPos.x, 0f, ballPos.z);
                float along = Vector3.Dot(toMe, bDir);
                if (along > -1.5f && along < lookDist + 2.5f)
                {
                    Vector3 closestPt = new Vector3(ballPos.x, 0f, ballPos.z) + bDir * Mathf.Clamp(along, 0f, lookDist);
                    Vector3 perp = myPos - closestPt;
                    perp.y = 0f;
                    float perpDist = perp.magnitude;
                    if (perpDist < 4.5f)
                    {
                        Vector3 sideDodge = perpDist > 0.05f
                            ? (perp / perpDist)
                            : Vector3.Cross(Vector3.up, bDir).normalized;
                        float pathUrgency = 1f - Mathf.Clamp01(perpDist / 4.5f);
                        evadeVec += sideDodge * (18.0f * (0.45f + pathUrgency));
                        _dodgeUrgency = Mathf.Max(_dodgeUrgency, 0.75f + pathUrgency * 0.25f);
                    }
                }
            }

            // 3) 22명 선수 전원 회피 (다가오는 선수나 질주 경로에서 즉시 옆으로 비켜서 절대 길막/충돌 금지!)
            if (_allPlayers != null)
            {
                for (int i = 0; i < _allPlayers.Count; i++)
                {
                    SoccerPlayerController p = _allPlayers[i];
                    if (p == null || !p.gameObject.activeInHierarchy) continue;
                    AccumulatePlayerAvoidance(myPos, p.transform.position, p.PlanarVelocity, ref evadeVec);
                }
            }
            if (_blueKeeper != null)
                AccumulatePlayerAvoidance(myPos, _blueKeeper.transform.position, Vector3.zero, ref evadeVec);
            if (_redKeeper != null)
                AccumulatePlayerAvoidance(myPos, _redKeeper.transform.position, Vector3.zero, ref evadeVec);

            // 회피가 우선시되도록 합성 (긴급 회피 시 최대 10.8 m/s로 날렵하게 피함!)
            Vector3 combinedVel = evadeVec.sqrMagnitude > 0.25f
                ? Vector3.Lerp(desiredVel, evadeVec, Mathf.Clamp01(0.55f + _dodgeUrgency * 0.45f))
                : desiredVel;
            float maxSpd = _dodgeUrgency > 0.3f ? 10.8f : 7.0f;
            if (combinedVel.magnitude > maxSpd)
                combinedVel = combinedVel.normalized * maxSpd;

            _planarVelocity = Vector3.Lerp(_planarVelocity, combinedVel, 1f - Mathf.Exp(-10f * dt));
            Vector3 nextPos = myPos + _planarVelocity * dt;
            nextPos.x = Mathf.Clamp(nextPos.x, -ShotCalculator.PitchHalfLength + 2.2f, ShotCalculator.PitchHalfLength - 2.2f);
            nextPos.z = Mathf.Clamp(nextPos.z, -ShotCalculator.PitchHalfWidth + 1.8f, ShotCalculator.PitchHalfWidth - 1.8f);
            nextPos.y = 0f;
            transform.position = nextPos;

            // 시선: 빠르게 회피 중이면 이동 방향, 여유로울 때는 공을 주시!
            Vector3 faceDir = _planarVelocity.magnitude > 4.2f
                ? _planarVelocity
                : (new Vector3(ballPos.x, 0f, ballPos.z) - nextPos);
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(faceDir.normalized, Vector3.up),
                    1f - Mathf.Exp(-10f * dt));
            }
        }

        private void AccumulatePlayerAvoidance(Vector3 myPos, Vector3 playerPos, Vector3 playerVel, ref Vector3 evadeVec)
        {
            Vector3 futurePos = playerPos + new Vector3(playerVel.x, 0f, playerVel.z) * 0.35f;
            Vector3 diffNow = myPos - playerPos;
            diffNow.y = 0f;
            float dNow = diffNow.magnitude;

            Vector3 diffFut = myPos - futurePos;
            diffFut.y = 0f;
            float dFut = diffFut.magnitude;

            float minD = Mathf.Min(dNow, dFut);
            if (minD < 5.2f)
            {
                Vector3 away = (dFut < dNow ? diffFut : diffNow);
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;
                float u = Mathf.Pow(1f - Mathf.Clamp01(minD / 5.2f), 1.3f);
                evadeVec += away * (13.5f * u);
                _dodgeUrgency = Mathf.Max(_dodgeUrgency, u);
            }
        }

        private void UpdateVarReviewRefereeAnim(float t)
        {
            if (_bodyRoot == null) return;
            const float baseY = 0.92f;
            _bodyRoot.localPosition = new Vector3(0f, baseY, 0f);
            _leftHip.localRotation = Quaternion.Euler(-4f, 0f, -5f);
            _rightHip.localRotation = Quaternion.Euler(4f, 0f, 5f);
            _leftKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);
            _rightKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);

            if (t < 0.28f || t > 0.78f)
            {
                // FIFA 상징적인 양손 VAR 네모 TV 화면 그리기 제스처!!
                float p = t < 0.28f ? (t / 0.28f) : ((t - 0.78f) / 0.22f);
                float boxDraw = Mathf.Sin(p * Mathf.PI);
                _bodyRoot.localRotation = Quaternion.Euler(-3f, 0f, 0f);
                _spine.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                if (_head != null) _head.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                _leftShoulder.localRotation = Quaternion.Euler(-96f, 18f - boxDraw * 22f, -22f - boxDraw * 24f);
                _rightShoulder.localRotation = Quaternion.Euler(-96f, -18f + boxDraw * 22f, 22f + boxDraw * 24f);
                _leftElbow.localRotation = Quaternion.Euler(-48f, 0f, 0f);
                _rightElbow.localRotation = Quaternion.Euler(-48f, 0f, 0f);
            }
            else
            {
                // VAR 모니터 화면을 진지하게 들여다보며 턱/이어피스 짚고 판독!
                float think = Mathf.Sin((t - 0.28f) * 8f) * 5f;
                _bodyRoot.localRotation = Quaternion.Euler(10f, 0f, 0f);
                _spine.localRotation = Quaternion.Euler(12f, 0f, 0f);
                if (_head != null) _head.localRotation = Quaternion.Euler(6f, think, 0f);
                // 왼손 귀(VAR 부심 교신 이어피스) 짚기 + 오른손 허리/턱
                _leftShoulder.localRotation = Quaternion.Euler(-122f, 18f, -22f);
                _leftElbow.localRotation = Quaternion.Euler(-92f, 0f, 0f);
                _rightShoulder.localRotation = Quaternion.Euler(-22f, 0f, 16f);
                _rightElbow.localRotation = Quaternion.Euler(-52f, 0f, 0f);
            }
        }

        private void UpdateOverturnRefereeAnim(float t)
        {
            if (_bodyRoot == null) return;
            const float baseY = 0.92f;
            float sweep = Mathf.Sin(t * Mathf.PI * 2f);
            _bodyRoot.localPosition = new Vector3(0f, baseY, 0f);
            _bodyRoot.localRotation = Quaternion.Euler(0f, 0f, 0f);
            _spine.localRotation = Quaternion.Euler(-3f, 0f, 0f);
            if (_head != null) _head.localRotation = Quaternion.Euler(0f, sweep * 14f, 0f);
            _leftHip.localRotation = Quaternion.Euler(0f, 0f, -4f);
            _rightHip.localRotation = Quaternion.Euler(0f, 0f, 4f);
            _leftKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);
            _rightKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);
            // 양팔을 가슴 앞에서 교차했다가 양옆으로 시원하게 펼치는 '노 파울 / 판정 번복!' FIFA 세이프 제스처!
            float spread = Mathf.Lerp(18f, 82f, Mathf.Abs(sweep));
            _leftShoulder.localRotation = Quaternion.Euler(-76f, 0f, -spread);
            _rightShoulder.localRotation = Quaternion.Euler(-76f, 0f, spread);
            _leftElbow.localRotation = Quaternion.Euler(-24f, 0f, 0f);
            _rightElbow.localRotation = Quaternion.Euler(-24f, 0f, 0f);
        }

        private void BuildSidelineVarMonitorStand()
        {
            if (_varMonitorRoot != null) return;
            GameObject stand = new GameObject("SidelineVARMonitor_3D");
            stand.transform.position = VarMonitorWorldPos;
            stand.transform.rotation = Quaternion.identity;
            _varMonitorRoot = stand.transform;

            Material darkFrame = MaterialHelper.CreateLitMaterial(new Color(0.08f, 0.10f, 0.14f), smoothness: 0.45f, metallic: 0.4f);
            Material screenGlow = MaterialHelper.CreateHdrUnlitMaterial(new Color(0.16f, 0.72f, 1.0f), 2.4f);
            Material varTrim = MaterialHelper.CreateHdrUnlitMaterial(new Color(1.0f, 0.84f, 0.20f), 2.2f);

            // 스탠드 받침대 + 기둥 + 차양막 + 빛나는 VAR 리뷰 모니터 화면! (콜라이더 0개)
            CreatePart(PrimitiveType.Cube, "VarBase", _varMonitorRoot, new Vector3(0f, 0.06f, 0f), new Vector3(0.85f, 0.12f, 0.65f), darkFrame);
            CreatePart(PrimitiveType.Cylinder, "VarPole", _varMonitorRoot, new Vector3(0f, 0.72f, 0f), new Vector3(0.12f, 0.68f, 0.12f), darkFrame);
            CreatePart(PrimitiveType.Cube, "VarHousing", _varMonitorRoot, new Vector3(0f, 1.48f, 0f), new Vector3(1.18f, 0.76f, 0.24f), darkFrame);
            CreatePart(PrimitiveType.Cube, "VarScreen", _varMonitorRoot, new Vector3(0f, 1.48f, 0.126f), new Vector3(1.02f, 0.60f, 0.02f), screenGlow);
            CreatePart(PrimitiveType.Cube, "VarHoodTop", _varMonitorRoot, new Vector3(0f, 1.88f, 0.18f), new Vector3(1.22f, 0.06f, 0.48f), darkFrame);
            CreatePart(PrimitiveType.Cube, "VarAccent", _varMonitorRoot, new Vector3(0f, 1.84f, 0.40f), new Vector3(1.16f, 0.05f, 0.04f), varTrim);
        }

        private void UpdateProtestArgumentRefereeAnim(float t)
        {
            if (_bodyRoot == null) return;
            const float baseY = 0.92f;
            _bodyRoot.localPosition = new Vector3(0f, baseY, 0f);
            _leftHip.localRotation = Quaternion.Euler(-4f, 0f, -5f);
            _rightHip.localRotation = Quaternion.Euler(4f, 0f, 5f);
            _leftKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);
            _rightKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);

            if (t < 0.45f)
            {
                // 단호하게 팔짱/카드 유지하며 고개 젓고 "판정 번복 없다!" 단호한 태도!
                float shake = Mathf.Sin(t * 20f) * 14f;
                _bodyRoot.localRotation = Quaternion.Euler(-3f, 0f, 0f);
                _spine.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                if (_head != null) _head.localRotation = Quaternion.Euler(0f, shake, 0f);
                _rightShoulder.localRotation = Quaternion.Euler(_activeCardType != RefereeCardType.None ? -156f : -78f, 0f, 14f);
                _rightElbow.localRotation = Quaternion.Euler(_activeCardType != RefereeCardType.None ? -10f : -28f, 0f, 0f);
                _leftShoulder.localRotation = Quaternion.Euler(-24f, 0f, -18f);
                _leftElbow.localRotation = Quaternion.Euler(-62f, 0f, 0f);
            }
            else
            {
                // 오른손을 단호히 휘저으며 "그만! 뒤로 물러서!" 지시 + 프리킥/퇴장 방향 가리킴!
                float wave = Mathf.Sin((t - 0.45f) * 18f) * 22f;
                _bodyRoot.localRotation = Quaternion.Euler(5f, 12f, 0f);
                _spine.localRotation = Quaternion.Euler(6f, 10f, 0f);
                if (_head != null) _head.localRotation = Quaternion.Euler(0f, -8f, 0f);
                _rightShoulder.localRotation = Quaternion.Euler(-96f, wave, 26f + Mathf.Abs(wave) * 0.5f);
                _rightElbow.localRotation = Quaternion.Euler(-16f, 0f, 0f);
                _leftShoulder.localRotation = Quaternion.Euler(-18f, 0f, -16f);
                _leftElbow.localRotation = Quaternion.Euler(-52f, 0f, 0f);
            }
        }

        private void UpdateRefereeAnimation(float dt, float showCardPhase, bool blowingWhistle)
        {
            if (_bodyRoot == null) return;
            float speed = _planarVelocity.magnitude;
            const float baseY = 0.92f;

            if (showCardPhase > 0.01f)
            {
                // 옐로/레드카드 높이 치켜드는 FIFA 주심 공식 포즈!
                float p = showCardPhase * showCardPhase * (3f - 2f * showCardPhase);
                _bodyRoot.localPosition = new Vector3(0f, baseY + 0.03f * p, 0f);
                _bodyRoot.localRotation = Quaternion.Euler(-4f * p, -12f * p, 0f);
                _spine.localRotation = Quaternion.Euler(-6f * p, 0f, 0f);
                _leftHip.localRotation = Quaternion.Euler(-6f * p, 0f, -6f * p);
                _rightHip.localRotation = Quaternion.Euler(6f * p, 0f, 6f * p);
                _leftKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);
                _rightKnee.localRotation = Quaternion.Euler(8f, 0f, 0f);
                // 오른팔 하늘 높이 직각 거상 + 카드 제시!
                _rightShoulder.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, -168f, p), 0f, Mathf.Lerp(10f, 14f, p));
                _rightElbow.localRotation = Quaternion.Euler(Mathf.Lerp(-24f, -6f, p), 0f, 0f);
                // 왼팔은 허리/가슴 옆 안정
                _leftShoulder.localRotation = Quaternion.Euler(-18f * p, 0f, -14f);
                _leftElbow.localRotation = Quaternion.Euler(-48f * p, 0f, 0f);
                return;
            }

            if (speed > 0.25f)
            {
                float strideFreq = Mathf.Lerp(7.0f, 14.5f, Mathf.InverseLerp(0.25f, 9.5f, speed));
                _walkCycle += dt * strideFreq;
                float swing = Mathf.Sin(_walkCycle);
                float bob = Mathf.Abs(Mathf.Cos(_walkCycle)) * 0.055f;
                float hipAng = swing * Mathf.Lerp(20f, 50f, Mathf.InverseLerp(0.5f, 9.0f, speed));

                _bodyRoot.localPosition = new Vector3(0f, baseY + bob, 0f);
                _bodyRoot.localRotation = Quaternion.Lerp(_bodyRoot.localRotation, Quaternion.Euler(speed > 5.5f ? 10f : 5f, 0f, 0f), dt * 10f);
                _spine.localRotation = Quaternion.Euler(speed > 5.5f ? 12f : 6f, -swing * 8f, 0f);
                _leftHip.localRotation = Quaternion.Euler(hipAng, 0f, 0f);
                _rightHip.localRotation = Quaternion.Euler(-hipAng, 0f, 0f);
                _leftKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -swing) * 52f + 8f, 0f, 0f);
                _rightKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, swing) * 52f + 8f, 0f, 0f);

                if (blowingWhistle)
                {
                    _leftShoulder.localRotation = Quaternion.Euler(-118f, 16f, -18f);
                    _leftElbow.localRotation = Quaternion.Euler(-88f, 0f, 0f);
                    _rightShoulder.localRotation = Quaternion.Euler(-hipAng * 0.7f, 0f, 12f);
                    _rightElbow.localRotation = Quaternion.Euler(-48f, 0f, 0f);
                }
                else
                {
                    _leftShoulder.localRotation = Quaternion.Euler(-hipAng * 0.85f, 0f, -12f);
                    _rightShoulder.localRotation = Quaternion.Euler(hipAng * 0.85f, 0f, 12f);
                    _leftElbow.localRotation = Quaternion.Euler(-52f, 0f, 0f);
                    _rightElbow.localRotation = Quaternion.Euler(-52f, 0f, 0f);
                }
            }
            else
            {
                _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, new Vector3(0f, baseY, 0f), dt * 10f);
                _bodyRoot.localRotation = Quaternion.Lerp(_bodyRoot.localRotation, Quaternion.identity, dt * 10f);
                _spine.localRotation = Quaternion.Lerp(_spine.localRotation, Quaternion.Euler(2f, 0f, 0f), dt * 10f);
                _leftHip.localRotation = Quaternion.Lerp(_leftHip.localRotation, Quaternion.Euler(0f, 0f, -3f), dt * 10f);
                _rightHip.localRotation = Quaternion.Lerp(_rightHip.localRotation, Quaternion.Euler(0f, 0f, 3f), dt * 10f);
                _leftKnee.localRotation = Quaternion.Lerp(_leftKnee.localRotation, Quaternion.Euler(6f, 0f, 0f), dt * 10f);
                _rightKnee.localRotation = Quaternion.Lerp(_rightKnee.localRotation, Quaternion.Euler(6f, 0f, 0f), dt * 10f);

                if (blowingWhistle)
                {
                    _leftShoulder.localRotation = Quaternion.Lerp(_leftShoulder.localRotation, Quaternion.Euler(-118f, 16f, -18f), dt * 14f);
                    _leftElbow.localRotation = Quaternion.Lerp(_leftElbow.localRotation, Quaternion.Euler(-88f, 0f, 0f), dt * 14f);
                }
                else
                {
                    _leftShoulder.localRotation = Quaternion.Lerp(_leftShoulder.localRotation, Quaternion.Euler(0f, 0f, -10f), dt * 10f);
                    _leftElbow.localRotation = Quaternion.Lerp(_leftElbow.localRotation, Quaternion.Euler(-18f, 0f, 0f), dt * 10f);
                }
                _rightShoulder.localRotation = Quaternion.Lerp(_rightShoulder.localRotation, Quaternion.Euler(0f, 0f, 10f), dt * 10f);
                _rightElbow.localRotation = Quaternion.Lerp(_rightElbow.localRotation, Quaternion.Euler(-18f, 0f, 0f), dt * 10f);
            }
        }

        private void SetHeldCardVisual(RefereeCardType cardType)
        {
            if (_yellowCardMesh != null)
                _yellowCardMesh.SetActive(cardType == RefereeCardType.Yellow);
            if (_redCardMesh != null)
                _redCardMesh.SetActive(cardType == RefereeCardType.DirectRed || cardType == RefereeCardType.SecondYellowRed);
        }

        private void BuildRefereeVisual()
        {
            // 심판 전용 FIFA 네온 옐로-블랙 유니폼 + 가슴 포켓 + 휘슬 + 3D 옐로/레드카드 (모든 파츠 콜라이더 제거!)
            Material refJersey = MaterialHelper.CreateLitMaterial(new Color(0.92f, 0.96f, 0.18f), smoothness: 0.22f, metallic: 0.02f);
            Material refBlack = MaterialHelper.CreateLitMaterial(new Color(0.08f, 0.09f, 0.11f), smoothness: 0.28f, metallic: 0.04f);
            Material refSkin = MaterialHelper.CreateLitMaterial(new Color(0.90f, 0.72f, 0.58f), smoothness: 0.24f, metallic: 0.0f);
            Material refHair = MaterialHelper.CreateLitMaterial(new Color(0.16f, 0.14f, 0.13f), smoothness: 0.20f, metallic: 0.02f);
            Material refBadge = MaterialHelper.CreateHdrUnlitMaterial(new Color(0.16f, 0.62f, 1.0f), 1.6f);
            Material yellowCardMat = MaterialHelper.CreateHdrUnlitMaterial(new Color(1.0f, 0.88f, 0.08f), 2.4f);
            Material redCardMat = MaterialHelper.CreateHdrUnlitMaterial(new Color(1.0f, 0.12f, 0.10f), 2.6f);

            _bodyRoot = CreateNode("RefBodyRoot", transform, new Vector3(0f, 0.92f, 0f));
            CreatePart(PrimitiveType.Cube, "Pelvis", _bodyRoot, new Vector3(0f, 0.02f, 0f), new Vector3(0.32f, 0.18f, 0.20f), refBlack);

            _spine = CreateNode("RefSpine", _bodyRoot, new Vector3(0f, 0.10f, 0f));
            CreatePart(PrimitiveType.Cube, "Torso", _spine, new Vector3(0f, 0.26f, 0f), new Vector3(0.36f, 0.44f, 0.21f), refJersey);
            CreatePart(PrimitiveType.Cube, "Collar", _spine, new Vector3(0f, 0.48f, 0.01f), new Vector3(0.18f, 0.06f, 0.16f), refBlack);
            CreatePart(PrimitiveType.Cube, "PocketL", _spine, new Vector3(-0.09f, 0.30f, 0.112f), new Vector3(0.08f, 0.09f, 0.015f), refBlack);
            CreatePart(PrimitiveType.Cube, "PocketR", _spine, new Vector3(0.09f, 0.30f, 0.112f), new Vector3(0.08f, 0.09f, 0.015f), refBlack);
            CreatePart(PrimitiveType.Cube, "FifaBadge", _spine, new Vector3(-0.09f, 0.31f, 0.122f), new Vector3(0.055f, 0.065f, 0.01f), refBadge);
            CreatePart(PrimitiveType.Cube, "SideStripeL", _spine, new Vector3(-0.184f, 0.26f, 0f), new Vector3(0.02f, 0.42f, 0.09f), refBlack);
            CreatePart(PrimitiveType.Cube, "SideStripeR", _spine, new Vector3(0.184f, 0.26f, 0f), new Vector3(0.02f, 0.42f, 0.09f), refBlack);

            _head = CreateNode("RefHead", _spine, new Vector3(0f, 0.56f, 0f));
            CreatePart(PrimitiveType.Cylinder, "Neck", _head, new Vector3(0f, -0.02f, 0f), new Vector3(0.09f, 0.05f, 0.09f), refSkin);
            CreatePart(PrimitiveType.Sphere, "Skull", _head, new Vector3(0f, 0.11f, 0f), new Vector3(0.21f, 0.24f, 0.22f), refSkin);
            CreatePart(PrimitiveType.Sphere, "Hair", _head, new Vector3(0f, 0.16f, -0.02f), new Vector3(0.22f, 0.16f, 0.22f), refHair);

            // 양팔 + 오른손 3D 옐로카드 / 레드카드
            _leftShoulder = CreateNode("RefLeftShoulder", _spine, new Vector3(-0.23f, 0.43f, 0f));
            CreatePart(PrimitiveType.Capsule, "SleeveL", _leftShoulder, new Vector3(0f, -0.08f, 0f), new Vector3(0.11f, 0.10f, 0.11f), refJersey);
            CreatePart(PrimitiveType.Capsule, "UpperArmL", _leftShoulder, new Vector3(0f, -0.17f, 0f), new Vector3(0.085f, 0.13f, 0.085f), refSkin);
            _leftElbow = CreateNode("RefLeftElbow", _leftShoulder, new Vector3(0f, -0.28f, 0f));
            CreatePart(PrimitiveType.Capsule, "ForeArmL", _leftElbow, new Vector3(0f, -0.13f, 0f), new Vector3(0.075f, 0.13f, 0.075f), refSkin);
            CreatePart(PrimitiveType.Sphere, "HandL", _leftElbow, new Vector3(0f, -0.27f, 0f), new Vector3(0.085f, 0.095f, 0.065f), refSkin);

            _rightShoulder = CreateNode("RefRightShoulder", _spine, new Vector3(0.23f, 0.43f, 0f));
            CreatePart(PrimitiveType.Capsule, "SleeveR", _rightShoulder, new Vector3(0f, -0.08f, 0f), new Vector3(0.11f, 0.10f, 0.11f), refJersey);
            CreatePart(PrimitiveType.Capsule, "UpperArmR", _rightShoulder, new Vector3(0f, -0.17f, 0f), new Vector3(0.085f, 0.13f, 0.085f), refSkin);
            _rightElbow = CreateNode("RefRightElbow", _rightShoulder, new Vector3(0f, -0.28f, 0f));
            CreatePart(PrimitiveType.Capsule, "ForeArmR", _rightElbow, new Vector3(0f, -0.13f, 0f), new Vector3(0.075f, 0.13f, 0.075f), refSkin);
            CreatePart(PrimitiveType.Sphere, "HandR", _rightElbow, new Vector3(0f, -0.27f, 0f), new Vector3(0.085f, 0.095f, 0.065f), refSkin);

            // 카메라에서도 한눈에 또렷하게 보이는 3D 옐로/레드카드!
            _yellowCardMesh = CreatePart(PrimitiveType.Cube, "RefYellowCard3D", _rightElbow,
                new Vector3(0f, -0.44f, 0.02f), new Vector3(0.24f, 0.34f, 0.022f), yellowCardMat);
            _redCardMesh = CreatePart(PrimitiveType.Cube, "RefRedCard3D", _rightElbow,
                new Vector3(0f, -0.44f, 0.02f), new Vector3(0.24f, 0.34f, 0.022f), redCardMat);
            _yellowCardRenderer = _yellowCardMesh.GetComponent<Renderer>();
            _redCardRenderer = _redCardMesh.GetComponent<Renderer>();
            if (_yellowCardRenderer != null) _yellowCardRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (_redCardRenderer != null) _redCardRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetHeldCardVisual(RefereeCardType.None);

            // 양다리 + 검정 심판 스타킹 + 노란 띠 + 축구화
            _leftHip = CreateNode("RefLeftHip", _bodyRoot, new Vector3(-0.10f, -0.05f, 0f));
            CreatePart(PrimitiveType.Capsule, "ShortL", _leftHip, new Vector3(0f, -0.12f, 0f), new Vector3(0.145f, 0.13f, 0.145f), refBlack);
            CreatePart(PrimitiveType.Capsule, "ThighL", _leftHip, new Vector3(0f, -0.26f, 0f), new Vector3(0.115f, 0.16f, 0.115f), refSkin);
            _leftKnee = CreateNode("RefLeftKnee", _leftHip, new Vector3(0f, -0.42f, 0f));
            CreatePart(PrimitiveType.Capsule, "SockL", _leftKnee, new Vector3(0f, -0.20f, 0f), new Vector3(0.095f, 0.20f, 0.095f), refBlack);
            CreatePart(PrimitiveType.Cylinder, "SockBandL", _leftKnee, new Vector3(0f, -0.05f, 0f), new Vector3(0.102f, 0.02f, 0.102f), refJersey);
            CreatePart(PrimitiveType.Cube, "BootL", _leftKnee, new Vector3(0f, -0.42f, 0.06f), new Vector3(0.10f, 0.08f, 0.24f), refBlack);

            _rightHip = CreateNode("RefRightHip", _bodyRoot, new Vector3(0.10f, -0.05f, 0f));
            CreatePart(PrimitiveType.Capsule, "ShortR", _rightHip, new Vector3(0f, -0.12f, 0f), new Vector3(0.145f, 0.13f, 0.145f), refBlack);
            CreatePart(PrimitiveType.Capsule, "ThighR", _rightHip, new Vector3(0f, -0.26f, 0f), new Vector3(0.115f, 0.16f, 0.115f), refSkin);
            _rightKnee = CreateNode("RefRightKnee", _rightHip, new Vector3(0f, -0.42f, 0f));
            CreatePart(PrimitiveType.Capsule, "SockR", _rightKnee, new Vector3(0f, -0.20f, 0f), new Vector3(0.095f, 0.20f, 0.095f), refBlack);
            CreatePart(PrimitiveType.Cylinder, "SockBandR", _rightKnee, new Vector3(0f, -0.05f, 0f), new Vector3(0.102f, 0.02f, 0.102f), refJersey);
            CreatePart(PrimitiveType.Cube, "BootR", _rightKnee, new Vector3(0f, -0.42f, 0.06f), new Vector3(0.10f, 0.08f, 0.24f), refBlack);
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
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return go;
        }
    }
}
