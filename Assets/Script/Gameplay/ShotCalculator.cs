using Soccer3D.CameraSystem;
using Soccer3D.Data;
using UnityEngine;

namespace Soccer3D.Gameplay
{
    public struct ComputedShotResult
    {
        public ShotMetadata metadata;
        public Vector3 launchVelocity;
        public Vector3 magnusAcceleration;
        public float curveDuration;
        public Vector3 spinAngularVelocity;
        public string feedbackSummary;
    }

    public static class ShotCalculator
    {
        public const float PitchHalfLength = 52.5f; // FIFA 정규 규격 105m (반장 52.5m)
        public const float PitchHalfWidth = 34.0f;  // FIFA 정규 규격 68m  (반폭 34.0m)
        public const float GoalHalfWidth = 3.66f;   // FIFA 정규 골문 너비 7.32m (반폭 3.66m)
        public const float GoalHeight = 2.44f;      // FIFA 정규 골문 높이 2.44m

        /// <summary>
        /// 현재 선수 자세와 공 높이/거리를 바탕으로 오버헤드킥 또는 아크로바틱 발리 가능 여부 판정
        /// </summary>
        public static bool CheckAcrobaticOpportunity(
            SoccerPlayerController player,
            SoccerBall ball,
            Vector3 goalCenterPos,
            bool holdingAcrobaticKey,
            out ShotType acrobaticType,
            bool requireMouseAimOnBall = true)
        {
            acrobaticType = ShotType.Normal;
            if (player == null || ball == null) return false;

            // 드리블 완전 소유 상태(지상)가 아니고 공이 떠 있어야 함
            float h = ball.HeightAboveGround;
            if (h < 0.48f || h > 2.95f)
                return false;

            PlayerProfile p = player.Profile;
            float acroNorm = p != null ? Mathf.InverseLerp(45f, 99f, p.acrobatics) : 0.5f;
            float reachRadius = 1.55f + (p != null ? p.AerialReachBonus : 0f) * 0.35f + acroNorm * 0.40f;

            Vector3 playerPlanar = new Vector3(player.transform.position.x, 0f, player.transform.position.z);
            Vector3 ballPlanar = new Vector3(ball.transform.position.x, 0f, ball.transform.position.z);
            float planarDist = Vector3.Distance(playerPlanar, ballPlanar);

            if (planarDist > reachRadius)
                return false;

            // 1인칭 플레이어는 마우스 에임(+)이 공에 올라가 있을 때만 아크로바틱 슛 발동! (에임이 공에 안 들어가 있으면 발동 안 됨)
            if (!player.isAI && requireMouseAimOnBall && !player.CheckMouseAimOnBall())
                return false;

            Vector3 toGoal = (goalCenterPos - player.transform.position);
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f) toGoal = Vector3.right;
            toGoal.Normalize();

            Vector3 fwd = player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = toGoal;
            fwd.Normalize();

            float facingGoalDot = Vector3.Dot(fwd, toGoal);

            // 오버헤드킥 조건 (아크로바틱 골이 많이 나오도록 판정을 넉넉하고 직관적으로 설계!):
            // 1) 골문을 등지거나 옆으로 선 자세 (각도 약 52도 이상, dot < 0.62)
            // 2) 공이 가슴/어깨 높이 이상(>= 1.02m) 떠 있을 때 (셀프 플릭 Q / 로빙 A 직후 포함!)
            // 3) C키(아크로바틱 자세 키)를 누른 상태
            if (facingGoalDot < 0.62f || h >= 0.90f || holdingAcrobaticKey)
            {
                acrobaticType = ShotType.OverheadKick;
                return true;
            }

            // 골문을 정면으로 보며 낮게 뜬 공(0.48~1.02m)은 시저스 아크로바틱 발리!
            acrobaticType = ShotType.AcrobaticVolley;
            return true;
        }

        /// <summary>
        /// 선수의 몸 기준 공 위치·각도·감아차기 방향을 분석해 실제 타격 발(오른발/왼발) 결정
        /// </summary>
        public static PreferredFoot DetermineStrikingFoot(
            SoccerPlayerController shooter,
            Vector3 ballPos,
            Vector3 goalCenter,
            ShotType shotType,
            Vector2 moveAimInput)
        {
            PlayerProfile p = shooter.Profile;
            PreferredFoot pref = p != null ? p.preferredFoot : PreferredFoot.Right;

            Vector3 toGoal = (goalCenter - shooter.transform.position);
            toGoal.y = 0f;
            if (toGoal.sqrMagnitude < 0.01f) toGoal = Vector3.right;
            toGoal.Normalize();

            // 공격 방향 기준 오른쪽 단위벡터 (수평면)
            Vector3 attackRight = Vector3.Cross(Vector3.up, toGoal).normalized;
            float ballSideOffset = Vector3.Dot(ballPos - shooter.transform.position, attackRight);

            // 감아차기(Z+D)는 인사이드 컬 특성상 경기장 좌측(측면)에서 우측 골문으로 감을 때 오른발,
            // 우측 측면에서 감을 때 왼발이 자연스럽게 나감 (단, 공이 확실히 한쪽 발 앞에 있으면 그 발 사용)
            if (shotType == ShotType.FinesseCurve)
            {
                if (Mathf.Abs(ballSideOffset) > 0.22f)
                    return ballSideOffset >= 0f ? PreferredFoot.Right : PreferredFoot.Left;

                // 공격 방향 기준 선수가 좌측 하프스페이스에 있으면 오른발 감아차기, 우측이면 왼발 감아차기 유리
                float fieldSide = Vector3.Dot(shooter.transform.position - goalCenter, attackRight);
                if (Mathf.Abs(fieldSide) > 2.4f)
                    return fieldSide < 0f ? PreferredFoot.Right : PreferredFoot.Left;

                return pref;
            }

            // 일반 슛 / 오버헤드킥: 공이 몸 중심에서 어느 발 쪽으로 치우쳐 있는지 + 진행 방향 기반 판정
            if (ballSideOffset > 0.14f)
                return PreferredFoot.Right;
            if (ballSideOffset < -0.14f)
                return PreferredFoot.Left;

            // 애매한 중앙에 있을 때는 이동 방향이 약발 쪽으로 급격히 꺾여 있으면 약발이 걸릴 수 있음
            float lateralMove = Vector3.Dot(new Vector3(moveAimInput.x, 0f, moveAimInput.y), attackRight);
            if (pref == PreferredFoot.Right && lateralMove < -0.65f && Random.value < 0.55f)
                return PreferredFoot.Left;
            if (pref == PreferredFoot.Left && lateralMove > 0.65f && Random.value < 0.55f)
                return PreferredFoot.Right;

            return pref;
        }

        /// <summary>
        /// 스탯(골결정력·슛파워·중거리·커브·아크로바틱), 거리, 주발/약발, 게이지 차징을 모두 반영하여 최종 슈팅 물리 산출
        /// </summary>
        public static ComputedShotResult ComputeShot(
            SoccerPlayerController shooter,
            SoccerBall ball,
            GoalkeeperAI opposingKeeper,
            int targetGoalSign, // +1 = 오른쪽(+X) 골문, -1 = 왼쪽(-X) 골문
            ShotType shotType,
            float charge01,
            Vector2 aimInput,
            float customCurveBias = 0f)
        {
            PlayerProfile prof = shooter.Profile;
            Vector3 startPos = ball.transform.position;
            Vector3 goalCenter = new Vector3(targetGoalSign * PitchHalfLength, 0f, 0f);

            float distToGoal = Vector2.Distance(
                new Vector2(startPos.x, startPos.z),
                new Vector2(goalCenter.x, goalCenter.z));

            // 1. 타격 발 & 주발/약발 판정 (FC온라인 기준 양발 5-5 선수는 양발 모두 약발 페널티 없음!)
            PreferredFoot footUsed = DetermineStrikingFoot(shooter, startPos, goalCenter, shotType, aimInput);
            int weakStars = prof != null ? prof.weakFootStars : 3;
            bool usedWeakFoot = (prof != null) && (footUsed != prof.preferredFoot) && (weakStars < 5);

            // 2. 슛 종류 및 거리에 따른 핵심 스탯 가중치 계산
            float finNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.finishing) : 0.6f;
            float powNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.shotPower) : 0.6f;
            float longNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.longShots) : 0.6f;
            float curveNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.curve) : 0.6f;
            float acroNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.acrobatics) : 0.6f;

            // 중거리 비중 (14m 이내 0 -> 30m 이상 1) 및 초장거리 페널티 (105m 정규 구장 밸런스)
            float longRangeWeight = Mathf.InverseLerp(14.0f, 30.0f, distToGoal);
            float ultraLongPenalty = Mathf.InverseLerp(31.0f, 56.0f, distToGoal) * 0.42f;

            float statAccuracy01;
            switch (shotType)
            {
                case ShotType.FinesseCurve:
                    // 감아차기: 커브 + 중거리(원거리일수록 크게 작용) + 골결정력 반영!
                    statAccuracy01 = curveNorm * 0.50f
                                   + Mathf.Lerp(finNorm, longNorm, Mathf.Max(0.45f, longRangeWeight)) * 0.50f;
                    break;

                case ShotType.OverheadKick:
                case ShotType.AcrobaticVolley:
                    statAccuracy01 = acroNorm * 0.72f + finNorm * 0.20f + powNorm * 0.08f;
                    break;
                case ShotType.CloneShot:
                    // 분신 슛(↓↓ D D): 결정력 + 중거리 + 커브를 종합 반영하며 기본 정확도 보너스 부여
                    statAccuracy01 = finNorm * 0.44f + longNorm * 0.28f + curveNorm * 0.28f + 0.14f;
                    break;
                case ShotType.FireTornado:
                    // 파이어 토네이도(Z+D × 2): 아크로바틱 + 슛파워 + 골결정력을 폭발적으로 결합한 초필살 아크로바틱 슛!
                    statAccuracy01 = acroNorm * 0.42f + finNorm * 0.34f + powNorm * 0.24f + 0.18f;
                    break;
                case ShotType.ChipShot:
                    // 칩 슛(Q+D): 골결정력 + 커브 + 패스 감각 반영
                    statAccuracy01 = finNorm * 0.56f + curveNorm * 0.28f + longNorm * 0.16f + 0.08f;
                    break;
                case ShotType.LowDriven:
                    // 낮게 깔아차기(C+D): 골결정력 + 슛파워로 하단 구석 정밀 타격
                    statAccuracy01 = finNorm * 0.62f + powNorm * 0.26f + longNorm * 0.12f + 0.06f;
                    break;
                default:
                    // 일반 파워 슛: 근거리면 골결정력, 원거리면 중거리 슛 스탯이 정확도 좌우
                    statAccuracy01 = Mathf.Lerp(finNorm, longNorm, longRangeWeight) * 0.75f + powNorm * 0.25f;
                    break;
            }

            // 게이지 스위트 스팟 (0.35 ~ 0.88 구간이 이상적, 풀차징 오버히트면 살짝 들뜸) + 초장거리 오차 반영
            float gaugePenalty = charge01 > 0.94f ? 0.14f : 0f;
            statAccuracy01 = Mathf.Clamp(statAccuracy01 - gaugePenalty - ultraLongPenalty, 0.08f, 1.12f);

            // 약발 페널티! (FC온라인 기준 약발 수치 차등 적용: 5 양발 0%, 4 -0.10, 3 -0.24, 2 -0.38, 1 -0.48)
            float weakFootPenalty = 0f;
            if (usedWeakFoot)
            {
                weakFootPenalty = weakStars switch
                {
                    >= 5 => 0.00f,
                    4 => 0.10f,
                    3 => 0.24f,
                    2 => 0.38f,
                    _ => 0.48f
                };
                statAccuracy01 = Mathf.Max(0.08f, statAccuracy01 - weakFootPenalty);
            }

            // 3. 골문 내 목표 지점 선정 (1인칭 시점 에임 + 포켓몬고 드래그 커브 + 스탯 기반 사각지대 보정!)
            Vector3 toGoalPlanar = goalCenter - new Vector3(startPos.x, 0f, startPos.z);
            if (toGoalPlanar.sqrMagnitude < 0.01f) toGoalPlanar = Vector3.right * targetGoalSign;
            toGoalPlanar.Normalize();
            Vector3 attackRight = Vector3.Cross(Vector3.up, toGoalPlanar).normalized; // 골문을 바라볼 때 화면 우측 방향 벡터
            float screenRightZSign = Mathf.Abs(attackRight.z) > 0.01f ? Mathf.Sign(attackRight.z) : -targetGoalSign;
            float keeperZ = opposingKeeper != null ? opposingKeeper.transform.position.z : 0f;

            float desiredSideZ;
            bool usedFirstPersonCrosshairZ = false;
            float crosshairLookedZ = 0f;
            bool hasCrosshairGoalIntersect = false;

            if (!shooter.isAI)
            {
                // 1인칭 시점: 플레이어 눈(크로스헤어)이 바라보는 골라인 교차 지점 계산!
                Vector3 eyePos = shooter.GetFirstPersonEyePosition();
                Vector3 lookDir = shooter.GetFirstPersonAimDirection();
                if (lookDir.x * targetGoalSign > 0.18f)
                {
                    float tGoal = (goalCenter.x - eyePos.x) / lookDir.x;
                    float lookedZ = eyePos.z + lookDir.z * tGoal;
                    crosshairLookedZ = lookedZ;
                    hasCrosshairGoalIntersect = Mathf.Abs(lookedZ) <= 11.0f;

                    if (Mathf.Abs(lookedZ) <= 9.0f && Mathf.Abs(lookedZ) > 0.75f)
                    {
                        desiredSideZ = Mathf.Clamp(lookedZ, -3.28f, 3.28f);
                        usedFirstPersonCrosshairZ = true;
                    }
                    else
                    {
                        desiredSideZ = 0f;
                    }
                }
                else
                {
                    desiredSideZ = 0f;
                }

                // 좌/우 화살표(←/→)로 코스를 꺾어 찼을 때 화면 좌측(+Z)/우측(-Z) 포스트 조준 반영!
                bool isBroadcastView = DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
                if (isBroadcastView && Mathf.Abs(aimInput.y) > 0.25f)
                {
                    desiredSideZ = Mathf.Sign(aimInput.y) * Random.Range(2.25f, 3.22f);
                    usedFirstPersonCrosshairZ = true;
                }
                else if (!usedFirstPersonCrosshairZ && Mathf.Abs(aimInput.x) > 0.25f)
                {
                    float screenSideToWorldZ = Mathf.Sign(aimInput.x) * screenRightZSign;
                    desiredSideZ = screenSideToWorldZ * Random.Range(2.30f, 3.25f);
                    usedFirstPersonCrosshairZ = true;
                }
            }            else
            {
                desiredSideZ = 0f;
            }

            // 포켓몬고 스타일 드래그 & 드롭 감아차기: 드래그한 화면 방향(좌/우) 구석 사각지대로 확실하게 감겨 꽂히도록 최우선 반영!
            if (shotType == ShotType.FinesseCurve && Mathf.Abs(customCurveBias) > 0.01f)
            {
                float dragDirSign = Mathf.Sign(customCurveBias); // +1 = 우측 스와이프, -1 = 좌측 스와이프
                float cornerZ = dragDirSign * screenRightZSign * Random.Range(2.58f, 3.26f);
                if (hasCrosshairGoalIntersect && Mathf.Sign(crosshairLookedZ) == Mathf.Sign(cornerZ) && Mathf.Abs(crosshairLookedZ) > 1.85f)
                {
                    desiredSideZ = Mathf.Clamp(Mathf.Lerp(cornerZ, crosshairLookedZ, 0.35f), -3.28f, 3.28f);
                }
                else
                {
                    desiredSideZ = cornerZ;
                }
            }
            else if (!usedFirstPersonCrosshairZ)
            {
                if (shooter.isAI && Mathf.Abs(aimInput.y) > 0.25f)
                {
                    desiredSideZ = Mathf.Sign(aimInput.y) * Random.Range(2.25f, 3.22f);
                }
                else if (shotType == ShotType.FinesseCurve)
                {
                    // AI/기본 감아차기: 주발 인사이드 컬 방향으로 파 포스트 안쪽 코너 조준!
                    float curlDirSign = (footUsed == PreferredFoot.Right ? -1f : 1f) * screenRightZSign;
                    if (Mathf.Abs(curlDirSign) < 0.01f) curlDirSign = keeperZ >= 0f ? -1f : 1f;
                    desiredSideZ = curlDirSign * Random.Range(2.15f, 3.05f);
                }
                else
                {
                    // 정면/일반 슛은 조준을 따로 안 하면 골문 안쪽으로 들어가되 키퍼 세이브 반경과 정면 승부!
                    float openSideSign = keeperZ >= 0f ? -1f : 1f;
                    desiredSideZ = openSideSign * Random.Range(1.45f, 2.95f);
                }
            }

            // 스탯이 낮으면 정중앙(키퍼 정면)으로 몰리거나 바깥으로 빗나갈 오차가 커짐
            float cornerPrecision = Mathf.Clamp01(statAccuracy01);
            float baseTargetZ = Mathf.Lerp(desiredSideZ * 0.42f, desiredSideZ, cornerPrecision);

            float idealHeight;
            if (shotType == ShotType.OverheadKick)
                idealHeight = Random.Range(1.48f, 2.12f); // 상단 사각 꽂히기!
            else if (shotType == ShotType.FinesseCurve)
                idealHeight = Random.Range(1.38f, 2.08f);
            else if (shotType == ShotType.CloneShot)
                idealHeight = Random.Range(1.08f, 1.98f);
            else if (shotType == ShotType.FireTornado)
                idealHeight = Random.Range(1.38f, 2.12f); // 크로스바 아래로 꽂히는 화염 궤적!
            else if (shotType == ShotType.ChipShot)
                idealHeight = Random.Range(1.45f, 2.02f); // 키퍼 머리 위로 띄워 크로스바 밑으로 뚝 떨어지는 칩 슛!
            else if (shotType == ShotType.LowDriven)
                idealHeight = Random.Range(0.22f, 0.40f); // 잔디를 스치며 하단 구석으로 꽂히는 땅볼 강슛!
            else
                idealHeight = Mathf.Lerp(0.50f, 2.02f, Mathf.Clamp01(charge01 * 0.85f + 0.15f));

            // 오차 산포 (스탯 낮거나 약발이거나 초장거리일수록 좌우/상하 빗나감 증가)
            float maxErrorZ = Mathf.Lerp(3.05f, 0.20f, cornerPrecision) + ultraLongPenalty * 2.4f;
            float maxErrorY = Mathf.Lerp(1.42f, 0.14f, cornerPrecision) + ultraLongPenalty * 0.9f;

            if (usedWeakFoot)
            {
                maxErrorZ += 1.35f;
                maxErrorY += 0.62f;
            }

            // 아크로바틱 슛은 유저 요청대로 골이 시원시원하게 많이 들어가도록 오차 상한 완화!
            bool isAcrobaticShot = (shotType == ShotType.OverheadKick || shotType == ShotType.AcrobaticVolley);
            if (isAcrobaticShot)
            {
                float acroErrScale = Mathf.Lerp(1.85f, 0.52f, acroNorm);
                if (usedWeakFoot) acroErrScale *= 1.25f;
                maxErrorZ *= acroErrScale;
                maxErrorY *= acroErrScale;
            }

            float finalZ = baseTargetZ + Random.Range(-maxErrorZ, maxErrorZ);
            float finalY = shotType == ShotType.LowDriven
                ? Mathf.Clamp(idealHeight + Random.Range(-0.08f, 0.14f), 0.20f, 0.56f)
                : Mathf.Max(0.28f, idealHeight + Random.Range(-maxErrorY * 0.55f, maxErrorY));

            if (isAcrobaticShot)
            {
                float mishitChance = Mathf.Clamp01((0.72f - acroNorm) * 0.85f) + (usedWeakFoot ? 0.12f : 0f);
                if (Random.value < mishitChance)
                {
                    float shankSide = Random.value < 0.5f ? -1f : 1f;
                    finalZ += shankSide * Random.Range(2.4f, 5.2f);
                    finalY += Random.Range(0.75f, 2.55f);
                    statAccuracy01 *= 0.45f;
                }
            }

            Vector3 finalTarget = new Vector3(
                goalCenter.x + targetGoalSign * 0.35f, // 골라인 안쪽 깊숙이 목표
                finalY,
                finalZ
            );

            // 4. 슛 스피드 산출 (슛 파워 스탯 + 체중 파워 보너스 + 슛 타입 배율)
            float baseSpeed = Mathf.Lerp(20.5f, 34.5f, powNorm);
            if (prof != null)
                baseSpeed *= (1f + prof.HeavyShotBonus);

            float chargeBoost = Mathf.Lerp(0.82f, 1.14f, charge01);
            float shotSpeed = baseSpeed * chargeBoost;

            if (shotType == ShotType.OverheadKick)
                shotSpeed *= Mathf.Lerp(0.84f, 1.12f, acroNorm);
            else if (shotType == ShotType.AcrobaticVolley)
                shotSpeed *= Mathf.Lerp(0.84f, 1.07f, acroNorm);
            else if (shotType == ShotType.FinesseCurve)
                shotSpeed *= 0.92f;
            else if (shotType == ShotType.CloneShot)
                shotSpeed *= 1.08f;
            else if (shotType == ShotType.FireTornado)
                shotSpeed *= 1.15f;
            else if (shotType == ShotType.ChipShot)
                shotSpeed *= 0.62f;
            else if (shotType == ShotType.LowDriven)
                shotSpeed *= 1.12f;

            if (usedWeakFoot && shotType != ShotType.FireTornado)
                shotSpeed *= 0.89f;

            float maxClampSpeed = shotType == ShotType.FireTornado
                ? 43.5f
                : (shotType == ShotType.LowDriven ? 41.5f : (shotType == ShotType.ChipShot ? 20.5f : 39.5f));
            float minClampSpeed = shotType == ShotType.ChipShot ? 12.0f : 17.5f;
            shotSpeed = Mathf.Clamp(shotSpeed, minClampSpeed, maxClampSpeed);

            // 5. 마그누스 커브 가속도 계산 (특히 감아차기 Z+D!) — 105m 구장 거리에 맞춰 자연스러운 체공시간 산출
            float flightTime = Mathf.Clamp(distToGoal / Mathf.Max(13f, shotSpeed * 0.92f), 0.30f, 2.15f);
            if (shotType == ShotType.ChipShot)
            {
                // 칩 슛: 전진 속도는 부드럽고 체공 시간을 늘려 골키퍼 머리 위로 높은 포물선(약 3.8~5.2m)을 그린 뒤 골문 안으로 뚝 떨어짐!
                flightTime = Mathf.Clamp(Mathf.Lerp(0.95f, 1.65f, Mathf.InverseLerp(8f, 28f, distToGoal)), 0.92f, 1.75f);
            }
            else if (shotType == ShotType.LowDriven)
            {
                // 낮게 깔아차기: 체공 시간을 짧고 직선적으로 억제해 지면 가까이 레이저처럼 깔려 날아감!
                flightTime = Mathf.Clamp(distToGoal / Mathf.Max(22f, shotSpeed * 0.98f), 0.24f, 1.35f);
            }
            Vector3 magnusAccel = Vector3.zero;
            Vector3 spinVel = Random.insideUnitSphere * 8f;

            if (shotType == ShotType.FinesseCurve)
            {
                // 감아차기(Z+D): 차는 발 기준으로 바깥에서 안쪽으로 자연스럽게 휘어 감기는 마그누스 커브
                float curlSign = Mathf.Abs(customCurveBias) > 0.01f
                    ? Mathf.Sign(customCurveBias)
                    : ((footUsed == PreferredFoot.Right) ? -1f : 1f);

                float curveMultiplier = Mathf.Abs(customCurveBias) > 0.01f
                    ? Mathf.Clamp(Mathf.Abs(customCurveBias), 0.85f, 1.35f)
                    : 1.0f;
                float distCurveScale = Mathf.Lerp(1.05f, 0.56f, Mathf.InverseLerp(18f, 38f, distToGoal));
                float curveStrength = Mathf.Lerp(5.8f, 12.2f, curveNorm) * curveMultiplier * distCurveScale;
                if (usedWeakFoot) curveStrength *= 0.68f;

                // 부메랑처럼 과도하게 꺾이지 않는 실제 축구 인사이드 궤적 + 자연스러운 탑스핀 드롭
                magnusAccel = attackRight * (curlSign * curveStrength) + Vector3.down * (curveStrength * 0.14f);
                spinVel = Vector3.up * (curlSign * 38f);
            }
            else if (shotType == ShotType.OverheadKick || shotType == ShotType.AcrobaticVolley)
            {
                // 강렬한 드롭 탑스핀으로 크로스바 아래로 꽂히는 궤적!
                magnusAccel = Vector3.down * Mathf.Lerp(2.5f, 6.5f, acroNorm);
                spinVel = attackRight * 32f;
            }
            else if (shotType == ShotType.CloneShot)
            {
                // 분신 슛: 선택된 분신 위치(좌/중/우)에 따라 커브 혹은 고속 드롭 궤적!
                if (Mathf.Abs(customCurveBias) > 0.05f)
                {
                    float curlSign = Mathf.Sign(customCurveBias);
                    float distCurveScale = Mathf.Lerp(1.05f, 0.58f, Mathf.InverseLerp(18f, 38f, distToGoal));
                    float curveStrength = Mathf.Lerp(5.6f, 10.4f, curveNorm) * Mathf.Clamp(Mathf.Abs(customCurveBias), 0.75f, 1.20f) * distCurveScale;
                    magnusAccel = attackRight * (curlSign * curveStrength) + Vector3.down * 2.2f;
                    spinVel = Vector3.up * (curlSign * 36f);
                }
                else
                {
                    magnusAccel = Vector3.down * Mathf.Lerp(3.2f, 6.2f, powNorm);
                    spinVel = attackRight * 28f;
                }
            }
            else if (shotType == ShotType.FireTornado)
            {
                // 파이어 토네이도: 불꽃 소용돌이 회전을 실어 크로스바 밑으로 강렬하게 꽂히는 화염 드롭 + 회전 궤적!
                float spinSide = (footUsed == PreferredFoot.Right) ? -1f : 1f;
                magnusAccel = Vector3.down * Mathf.Lerp(4.4f, 7.6f, acroNorm) + attackRight * (spinSide * Mathf.Lerp(2.4f, 5.2f, curveNorm));
                spinVel = attackRight * 42f + Vector3.up * (spinSide * 34f);
            }
            else if (shotType == ShotType.ChipShot)
            {
                // 칩 슛: 부드러운 백스핀(약간의 중력 보조 드롭)으로 포물선 정점 후 골문 안으로 사뿐히 낙하!
                magnusAccel = Vector3.down * 1.4f;
                spinVel = -attackRight * 26f;
            }
            else if (shotType == ShotType.LowDriven)
            {
                // 낮게 깔아차기: 약간의 탑스핀으로 절대 뜨지 않고 잔디 위로 묵직하게 깔리는 궤적!
                magnusAccel = Vector3.down * 2.2f;
                spinVel = attackRight * 22f;
            }
            else
            {
                // 일반 슛도 커브 스탯에 비례한 약간의 자연스러운 아웃프론트/인프론트 휨 부여
                float subtleCurl = (footUsed == PreferredFoot.Right ? 1f : -1f) * Mathf.Lerp(1.0f, 5.0f, curveNorm);
                magnusAccel = attackRight * subtleCurl;
                spinVel = Vector3.up * (-subtleCurl * 4f);
            }

            // 6. 선형 공기저항(linearDamping = 0.22)과 중력+마그누스 가속도를 역산한 초기 발사 속도 산출
            // 단, 하프라인 뒤나 초장거리에서 찼을 때 비현실적인 초고속 대포알로 증폭되지 않도록 물리 상한 및 감쇠 적용!
            bool fromBehindHalfway = (startPos.x * targetGoalSign) <= 0f || distToGoal >= 48.0f;
            float k = ball.Rb != null ? Mathf.Max(0.001f, ball.Rb.linearDamping) : 0.22f;
            float alpha = (1f - Mathf.Exp(-k * flightTime)) / k;
            Vector3 totalAccel = Physics.gravity + magnusAccel;
            Vector3 launchVel = ((finalTarget - startPos) - totalAccel * ((flightTime - alpha) / k)) / Mathf.Max(0.05f, alpha);

            if (fromBehindHalfway || distToGoal > 34.0f)
            {
                // 장거리 및 하프라인 뒤 슈팅은 초기 발사 속도가 비정상적으로 뻥튀기되지 않게 제한하고, 날아갈수록 점점 감속되도록 유도!
                float longScale = fromBehindHalfway
                    ? Mathf.Lerp(0.84f, 0.72f, Mathf.InverseLerp(48f, 85f, distToGoal))
                    : Mathf.Lerp(1.04f, 0.88f, Mathf.InverseLerp(34f, 48f, distToGoal));
                float maxAllowedSpeed = shotSpeed * longScale;
                if (launchVel.magnitude > maxAllowedSpeed)
                    launchVel = launchVel.normalized * maxAllowedSpeed;

                float maxAllowedLiftY = fromBehindHalfway ? 7.4f : 9.6f;
                if (launchVel.y > maxAllowedLiftY)
                    launchVel.y = maxAllowedLiftY;

                if (fromBehindHalfway)
                    statAccuracy01 *= 0.38f;
            }
            else
            {
                float maxVelMult = shotType == ShotType.ChipShot
                    ? 1.55f
                    : (shotType == ShotType.FinesseCurve ? 1.24f : 1.12f);
                if (launchVel.magnitude > shotSpeed * maxVelMult)
                    launchVel = launchVel.normalized * (shotSpeed * maxVelMult);
            }

            // 랜덤 임팩트 VFX 선정 (파이어 토네이도는 무조건 불꽃 VFX 고정!)
            ImpactVfxType[] vfxPool = (ImpactVfxType[])System.Enum.GetValues(typeof(ImpactVfxType));
            ImpactVfxType chosenVfx = shotType == ShotType.FireTornado
                ? ImpactVfxType.BlazingFire
                : vfxPool[Random.Range(0, vfxPool.Length)];

            ShotMetadata meta = new ShotMetadata
            {
                shooter = shooter,
                shotType = shotType,
                vfxType = chosenVfx,
                footUsed = footUsed,
                usedWeakFoot = usedWeakFoot,
                shotQuality01 = statAccuracy01,
                initialSpeedMps = launchVel.magnitude,
                targetPoint = finalTarget,
                targetTeamGoal = targetGoalSign
            };

            // 실시간 타격 피드백 문구 생성
            string footLabel = footUsed == PreferredFoot.Right ? "오른발" : "왼발";
            string footStatus = usedWeakFoot
                ? $"⚠️ 약발({footLabel}) 정확도 하락!"
                : $"✅ 주발({footLabel}) 임팩트!";

            int kmh = Mathf.RoundToInt(launchVel.magnitude * 3.6f);
            string shotName = GetShotKoreanName(shotType);
            string vfxName = GetVfxKoreanName(chosenVfx);

            string statNote = "";
            if (shotType == ShotType.FinesseCurve && prof != null)
                statNote = $" [커브 {prof.curve} · 중거리 {prof.longShots}]";
            else if ((shotType == ShotType.OverheadKick || shotType == ShotType.AcrobaticVolley) && prof != null)
                statNote = $" [아크로바틱 {prof.acrobatics} · 결정력 {prof.finishing}]";
            else if (prof != null)
                statNote = distToGoal >= 15f ? $" [중거리 {prof.longShots} · 파워 {prof.shotPower}]" : $" [결정력 {prof.finishing} · 파워 {prof.shotPower}]";

            string summary = $"{vfxName} {shotName}! ({kmh} km/h) | {footStatus}{statNote}";

            return new ComputedShotResult
            {
                metadata = meta,
                launchVelocity = launchVel,
                magnusAcceleration = magnusAccel,
                curveDuration = flightTime * 1.08f,
                spinAngularVelocity = spinVel,
                feedbackSummary = summary
            };
        }

        /// <summary>
        /// 크로스 침투 다이빙 헤딩 & 1인칭 점프 헤딩 슈팅 물리 산출 (신장·몸싸움·골결정력 반영!)
        /// </summary>
        public static ComputedShotResult ComputeHeaderShot(
            SoccerPlayerController shooter,
            SoccerBall ball,
            GoalkeeperAI opposingKeeper,
            int targetGoalSign)
        {
            PlayerProfile prof = shooter.Profile;
            Vector3 startPos = ball.transform.position;
            Vector3 goalCenter = new Vector3(targetGoalSign * PitchHalfLength, 0f, 0f);
            float distToGoal = Vector2.Distance(
                new Vector2(startPos.x, startPos.z),
                new Vector2(goalCenter.x, goalCenter.z));

            float finNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.finishing) : 0.65f;
            float physNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.physical) : 0.65f;
            float heightBonus = prof != null ? Mathf.InverseLerp(168f, 198f, prof.heightCm) * 0.16f : 0.08f;

            float statAccuracy01 = Mathf.Clamp(finNorm * 0.52f + physNorm * 0.36f + heightBonus + 0.08f, 0.22f, 1.10f);
            float keeperZ = opposingKeeper != null ? opposingKeeper.transform.position.z : 0f;

            float desiredSideZ;
            if (!shooter.isAI)
            {
                Vector3 eyePos = shooter.GetFirstPersonEyePosition();
                Vector3 lookDir = shooter.GetFirstPersonAimDirection();
                if (lookDir.x * targetGoalSign > 0.18f)
                {
                    float tGoal = (goalCenter.x - eyePos.x) / lookDir.x;
                    float lookedZ = eyePos.z + lookDir.z * tGoal;
                    desiredSideZ = Mathf.Abs(lookedZ) <= 9.0f
                        ? Mathf.Clamp(lookedZ, -3.15f, 3.15f)
                        : ((keeperZ >= 0f ? -1f : 1f) * Random.Range(2.10f, 3.10f));
                }
                else
                {
                    desiredSideZ = (keeperZ >= 0f ? -1f : 1f) * Random.Range(2.10f, 3.10f);
                }
            }
            else
            {
                float openSide = keeperZ >= 0f ? -1f : 1f;
                desiredSideZ = openSide * Random.Range(2.05f, 3.15f);
            }

            float maxErrZ = Mathf.Lerp(1.85f, 0.22f, Mathf.Clamp01(statAccuracy01));
            float finalZ = desiredSideZ + Random.Range(-maxErrZ, maxErrZ);
            float finalY = Random.Range(0.55f, 1.95f); // 바운드/구석 내리꽂는 헤딩 탄도

            Vector3 finalTarget = new Vector3(
                goalCenter.x + targetGoalSign * 0.35f,
                finalY,
                finalZ);

            float speed = Mathf.Lerp(21.5f, 30.5f, physNorm * 0.6f + finNorm * 0.4f);
            float flightTime = Mathf.Clamp(distToGoal / Mathf.Max(13f, speed * 0.92f), 0.26f, 1.45f);

            Vector3 magnusAccel = Vector3.down * 3.8f; // 내리꽂히는 파워 헤더 드롭
            float k = ball.Rb != null ? Mathf.Max(0.001f, ball.Rb.linearDamping) : 0.22f;
            float alpha = (1f - Mathf.Exp(-k * flightTime)) / k;
            Vector3 totalAccel = Physics.gravity + magnusAccel;
            Vector3 launchVel = ((finalTarget - startPos) - totalAccel * ((flightTime - alpha) / k)) / Mathf.Max(0.05f, alpha);

            ImpactVfxType[] vfxPool = (ImpactVfxType[])System.Enum.GetValues(typeof(ImpactVfxType));
            ImpactVfxType chosenVfx = vfxPool[Random.Range(0, vfxPool.Length)];

            ShotMetadata meta = new ShotMetadata
            {
                shooter = shooter,
                shotType = ShotType.AcrobaticVolley,
                vfxType = chosenVfx,
                footUsed = prof != null ? prof.preferredFoot : PreferredFoot.Right,
                usedWeakFoot = false,
                shotQuality01 = statAccuracy01,
                initialSpeedMps = launchVel.magnitude,
                targetPoint = finalTarget,
                targetTeamGoal = targetGoalSign
            };

            int kmh = Mathf.RoundToInt(launchVel.magnitude * 3.6f);
            string vfxName = GetVfxKoreanName(chosenVfx);
            string pName = prof != null ? prof.playerName : "선수";
            string statInfo = prof != null ? $" [신장 {prof.heightCm}cm · 피지컬 {prof.physical}]" : "";
            string summary = $"💥 {vfxName} 타점 점프 헤딩슛! ({kmh} km/h) | {pName}{statInfo}";

            return new ComputedShotResult
            {
                metadata = meta,
                launchVelocity = launchVel,
                magnusAcceleration = magnusAccel,
                curveDuration = flightTime,
                spinAngularVelocity = Random.insideUnitSphere * 14f,
                feedbackSummary = summary
            };
        }

        /// <summary>
        /// 선형 공기저항(linearDamping)과 중력을 정확히 보정하여 목표 지점(targetPos)에 flightTime 후 정확히 도달하는 패스/크로스 초기 속도 산출
        /// </summary>
        public static Vector3 ComputeDampedBallisticVelocity(SoccerBall ball, Vector3 startPos, Vector3 targetPos, float flightTime)
        {
            float t = Mathf.Max(0.12f, flightTime);
            float k = (ball != null && ball.Rb != null) ? Mathf.Max(0.001f, ball.Rb.linearDamping) : 0.22f;
            float alpha = (1f - Mathf.Exp(-k * t)) / k;
            return ((targetPos - startPos) - Physics.gravity * ((t - alpha) / k)) / Mathf.Max(0.04f, alpha);
        }

        /// <summary>
        /// EA FC / FIFA 24~25 Composed Ballistics 프리킥 타점(spinPoint: x 좌우[-1..+1], y 상하[-1..+1]) 기반
        /// 실제 탄도(초기 속도 · 마그누스 커브/톱스핀 드롭 · 비행 시간 · 구질 이름)를 계산한다.
        /// 3D 실시간 궤적 미리보기 라인과 실제 슈팅 발사가 100% 동일한 물리 공식을 공유한다!
        /// </summary>
        public static void ComputeFreeKickSpinPhysics(
            PlayerProfile prof,
            Vector3 startPos,
            int targetGoalSign,
            Vector3 aimedGoalPoint,
            Vector2 spinPoint,
            float charge01,
            float linearDamping,
            out Vector3 launchVel,
            out Vector3 magnusAccel,
            out Vector3 spinVel,
            out float flightTime,
            out string shotStyleKor,
            out bool isCurveLike)
        {
            Vector3 goalCenter = new Vector3(targetGoalSign * PitchHalfLength, 0f, 0f);
            float distToGoal = Vector2.Distance(
                new Vector2(startPos.x, startPos.z),
                new Vector2(goalCenter.x, goalCenter.z));

            PreferredFoot footUsed = prof != null ? prof.preferredFoot : PreferredFoot.Right;
            float powNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.shotPower) : 0.72f;
            float longNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.longShots) : 0.72f;
            float curveNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.curve) : 0.72f;

            Vector3 toGoalPlanar = (goalCenter - startPos);
            toGoalPlanar.y = 0f;
            if (toGoalPlanar.sqrMagnitude < 0.01f) toGoalPlanar = Vector3.right * targetGoalSign;
            toGoalPlanar.Normalize();
            Vector3 attackRight = Vector3.Cross(Vector3.up, toGoalPlanar).normalized;

            float sx = Mathf.Clamp(spinPoint.x, -1f, 1f);
            float sy = Mathf.Clamp(spinPoint.y, -1f, 1f);
            float absSx = Mathf.Abs(sx);
            float absSy = Mathf.Abs(sy);

            // 공 타점(키커 시점 기준) -> 물리 커브 방향:
            // 공의 오른쪽(+sx)을 감아 차면 왼쪽(-attackRight)으로 휘어 감김! (오른발 인사이드 감아차기 = +sx -> 좌측 커브)
            // 공의 왼쪽(-sx)을 차면 오른쪽(+attackRight)으로 휘어 감김! (왼발 인사이드 또는 오른발 트리벨라)
            float curlDir = -sx;
            bool isKnuckle = absSx < 0.22f && absSy < 0.22f;
            bool isLowDriven = sy > 0.34f && absSx < 0.48f;
            bool isTopspinDip = sy < -0.26f && absSx < 0.42f;
            bool isRightFoot = footUsed == PreferredFoot.Right;
            bool isTrivela = absSx >= 0.22f && ((isRightFoot && sx < -0.22f) || (!isRightFoot && sx > 0.22f));
            isCurveLike = absSx >= 0.22f;

            if (isLowDriven)
                shotStyleKor = "낮은 깔아차기 (수비벽 밑)";
            else if (isKnuckle)
                shotStyleKor = "무회전 너클볼";
            else if (isTopspinDip)
                shotStyleKor = "톱스핀 드롭 슛";
            else if (isTrivela)
                shotStyleKor = "아웃프런트 트리벨라";
            else
                shotStyleKor = "인사이드 감아차기";

            float effCharge = Mathf.Clamp01(charge01);
            float baseSpeed = Mathf.Lerp(21.0f, 34.5f, powNorm) * Mathf.Lerp(0.76f, 1.16f, effCharge);
            if (prof != null)
                baseSpeed *= (1f + prof.HeavyShotBonus);
            if (isCurveLike)
                baseSpeed *= Mathf.Lerp(0.95f, 0.85f, absSx);
            else if (isLowDriven)
                baseSpeed *= 1.07f;
            else if (isKnuckle)
                baseSpeed *= 1.04f;

            float shotSpeed = Mathf.Clamp(baseSpeed, 18.0f, 39.0f);
            flightTime = Mathf.Clamp(distToGoal / Mathf.Max(13f, shotSpeed * 0.89f), 0.36f, 1.90f);

            float distCurveScale = Mathf.Lerp(1.08f, 0.62f, Mathf.InverseLerp(18f, 38f, distToGoal));
            float lateralCurveMag = Mathf.Lerp(7.0f, 15.2f, curveNorm) * absSx * distCurveScale;
            if (isTrivela) lateralCurveMag *= 0.90f;

            // 상하 타점: 아래쪽(-sy) 타격 시 강한 톱스핀(하강 가속 증가 -> 수비벽 위를 넘어 뚝 떨어짐!), 위쪽(+sy) 타격 시 낮고 평평한 드라이브!
            float topspinDipMag = sy < 0f
                ? Mathf.Lerp(3.2f, 12.2f, (-sy)) * Mathf.Lerp(0.75f, 1.15f, longNorm)
                : Mathf.Lerp(2.4f, 0.4f, sy);
            if (isKnuckle)
                topspinDipMag = Mathf.Lerp(4.2f, 8.6f, longNorm);

            magnusAccel = attackRight * (Mathf.Sign(curlDir) * lateralCurveMag) + Vector3.down * topspinDipMag;
            spinVel = Vector3.up * (curlDir * 44f) + attackRight * (Mathf.Clamp(-sy, -1f, 1f) * 32f);
            if (isKnuckle) spinVel *= 0.14f;

            Vector3 targetPt = aimedGoalPoint;
            if (isLowDriven)
                targetPt.y = Mathf.Clamp(aimedGoalPoint.y * 0.42f, 0.24f, 0.62f);

            float k = Mathf.Max(0.001f, linearDamping);
            float alpha = (1f - Mathf.Exp(-k * flightTime)) / k;
            Vector3 totalAccel = Physics.gravity + magnusAccel;
            launchVel = ((targetPt - startPos) - totalAccel * ((flightTime - alpha) / k)) / Mathf.Max(0.05f, alpha);
        }

        /// <summary>
        /// 반칙 선언 후 직접 프리킥(Direct Free Kick) 물리 산출:
        /// EA FC / FIFA Composed Ballistics 타점 스핀(감아차기·트리벨라·톱스핀 드롭·너클볼·낮은 깔아차기) + 타임드 피니싱 지원!
        /// </summary>
        public static ComputedShotResult ComputeFreeKickShot(
            SoccerPlayerController shooter,
            SoccerBall ball,
            int targetGoalSign,
            Vector3 aimedGoalPoint,
            bool isCurveShot,
            float charge01,
            float customCurveBias = 0f,
            Vector2? fkSpinPoint = null,
            float timedFinishBonus = 0f)
        {
            PlayerProfile prof = shooter.Profile;
            Vector3 startPos = ball.transform.position;
            Vector3 goalCenter = new Vector3(targetGoalSign * PitchHalfLength, 0f, 0f);

            float distToGoal = Vector2.Distance(
                new Vector2(startPos.x, startPos.z),
                new Vector2(goalCenter.x, goalCenter.z));

            // 세트피스 프리킥은 선수가 주발 각도로 도움닫기를 잡으므로 주발 타격!
            PreferredFoot footUsed = prof != null ? prof.preferredFoot : PreferredFoot.Right;

            float finNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.finishing) : 0.65f;
            float powNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.shotPower) : 0.65f;
            float longNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.longShots) : 0.65f;
            float curveNorm = prof != null ? Mathf.InverseLerp(45f, 99f, prof.curve) : 0.65f;

            bool isPenalty = distToGoal <= 13.0f;
            bool useFifaSpin = !isPenalty && fkSpinPoint.HasValue;

            ShotType shotType = (isCurveShot || (useFifaSpin && Mathf.Abs(fkSpinPoint.Value.x) >= 0.22f))
                ? ShotType.FinesseCurve
                : ShotType.Normal;
            float statAccuracy01 = isPenalty
                ? (finNorm * 0.65f + powNorm * 0.35f + 0.08f)
                : (shotType == ShotType.FinesseCurve
                    ? (curveNorm * 0.58f + longNorm * 0.27f + finNorm * 0.15f)
                    : (longNorm * 0.42f + powNorm * 0.33f + finNorm * 0.25f));

            bool overcharged = charge01 > 0.94f;
            if (overcharged)
                statAccuracy01 -= 0.16f;
            if (timedFinishBonus > 0f)
                statAccuracy01 += 0.16f * timedFinishBonus;

            Vector3 toGoalPlanar = (goalCenter - startPos);
            toGoalPlanar.y = 0f;
            if (toGoalPlanar.sqrMagnitude < 0.01f) toGoalPlanar = Vector3.right * targetGoalSign;
            toGoalPlanar.Normalize();
            Vector3 attackRight = Vector3.Cross(Vector3.up, toGoalPlanar).normalized;
            float screenRightZSign = Mathf.Abs(attackRight.z) > 0.01f ? Mathf.Sign(attackRight.z) : -targetGoalSign;

            float targetAimZ = aimedGoalPoint.z;
            if (!useFifaSpin && isCurveShot && Mathf.Abs(customCurveBias) > 0.01f && Mathf.Abs(targetAimZ) < 1.8f)
            {
                targetAimZ = Mathf.Sign(customCurveBias) * screenRightZSign * Random.Range(2.45f, 3.18f);
            }

            float precision = Mathf.Clamp01(statAccuracy01 + 0.10f);
            float errScale = timedFinishBonus > 0.5f ? 0.36f : (timedFinishBonus > 0f ? 0.68f : 1.0f);
            float maxErrZ = Mathf.Lerp(1.35f, 0.08f, precision) * errScale;
            float maxErrY = Mathf.Lerp(0.68f, 0.06f, precision) * errScale;

            float finalZ = targetAimZ + Random.Range(-maxErrZ, maxErrZ);
            float finalY = Mathf.Max(0.24f, aimedGoalPoint.y + Random.Range(-maxErrY * 0.5f, maxErrY) + (overcharged ? 0.48f : 0f));

            Vector3 finalTarget = new Vector3(
                goalCenter.x + targetGoalSign * 0.38f,
                finalY,
                finalZ
            );

            Vector3 launchVel;
            Vector3 magnusAccel;
            Vector3 spinVel;
            float flightTime;
            string fkLabel;
            float k = ball.Rb != null ? Mathf.Max(0.001f, ball.Rb.linearDamping) : 0.22f;

            if (useFifaSpin)
            {
                ComputeFreeKickSpinPhysics(
                    prof, startPos, targetGoalSign, finalTarget, fkSpinPoint.Value,
                    Mathf.Clamp01(charge01 + timedFinishBonus * 0.08f), k,
                    out launchVel, out magnusAccel, out spinVel, out flightTime,
                    out fkLabel, out bool curveLike);
                if (curveLike) shotType = ShotType.FinesseCurve;
                if (timedFinishBonus > 0.5f)
                    magnusAccel *= 1.12f;
            }
            else
            {
                float baseSpeed = Mathf.Lerp(21.5f, 35.0f, powNorm) * Mathf.Lerp(0.84f, 1.15f, charge01);
                if (prof != null)
                    baseSpeed *= (1f + prof.HeavyShotBonus);
                if (isCurveShot)
                    baseSpeed *= 0.87f;

                float shotSpeed = Mathf.Clamp(baseSpeed, 18.5f, 38.5f);
                flightTime = Mathf.Clamp(distToGoal / Mathf.Max(13f, shotSpeed * 0.90f), 0.36f, 1.95f);

                if (isCurveShot)
                {
                    float curlSign = Mathf.Abs(customCurveBias) > 0.01f
                        ? Mathf.Sign(customCurveBias)
                        : ((footUsed == PreferredFoot.Right) ? -1f : 1f);
                    float mult = Mathf.Abs(customCurveBias) > 0.01f
                        ? Mathf.Clamp(Mathf.Abs(customCurveBias), 0.85f, 1.35f)
                        : 1.0f;
                    float distCurveScale = Mathf.Lerp(1.05f, 0.58f, Mathf.InverseLerp(18f, 38f, distToGoal));
                    float curveStrength = Mathf.Lerp(6.2f, 12.8f, curveNorm) * mult * distCurveScale;
                    magnusAccel = attackRight * (curlSign * curveStrength) + Vector3.down * (curveStrength * 0.15f);
                    spinVel = Vector3.up * (curlSign * 38f);
                }
                else
                {
                    float dip = Mathf.Lerp(2.5f, 6.8f, longNorm);
                    float subtleSide = Random.Range(-2.2f, 2.2f);
                    magnusAccel = Vector3.down * dip + attackRight * subtleSide;
                    spinVel = attackRight * 18f;
                }

                float alpha = (1f - Mathf.Exp(-k * flightTime)) / k;
                Vector3 totalAccel = Physics.gravity + magnusAccel;
                launchVel = ((finalTarget - startPos) - totalAccel * ((flightTime - alpha) / k)) / Mathf.Max(0.05f, alpha);
                fkLabel = isPenalty
                    ? (isCurveShot ? "감아차기 페널티킥(PK)" : "파워 페널티킥(PK)")
                    : (isCurveShot ? "감아차기 프리킥" : "파워 프리킥");
            }

            ImpactVfxType[] vfxPool = (ImpactVfxType[])System.Enum.GetValues(typeof(ImpactVfxType));
            ImpactVfxType chosenVfx = vfxPool[Random.Range(0, vfxPool.Length)];

            ShotMetadata meta = new ShotMetadata
            {
                shooter = shooter,
                shotType = shotType,
                vfxType = chosenVfx,
                footUsed = footUsed,
                usedWeakFoot = false,
                shotQuality01 = Mathf.Clamp(statAccuracy01 + 0.06f, 0.15f, 1.25f),
                initialSpeedMps = launchVel.magnitude,
                targetPoint = finalTarget,
                targetTeamGoal = targetGoalSign
            };

            int kmh = Mathf.RoundToInt(launchVel.magnitude * 3.6f);
            string vfxName = GetVfxKoreanName(chosenVfx);
            string footLabel = footUsed == PreferredFoot.Right ? "오른발" : "왼발";
            string timedTag = timedFinishBonus > 0.5f ? " 🟢 [그린 타임드!!]" : "";
            string statNote = isPenalty && prof != null
                ? $" [결정력 {prof.finishing} · 파워 {prof.shotPower}]"
                : (shotType == ShotType.FinesseCurve && prof != null
                    ? $" [커브 {prof.curve} · 중거리 {prof.longShots}]"
                    : (prof != null ? $" [중거리 {prof.longShots} · 파워 {prof.shotPower}]" : ""));

            string summary = $"🎯 {vfxName} {fkLabel}! ({kmh} km/h){timedTag} | ✅ 주발({footLabel}){statNote}";

            return new ComputedShotResult
            {
                metadata = meta,
                launchVelocity = launchVel,
                magnusAcceleration = magnusAccel,
                curveDuration = flightTime * 1.08f,
                spinAngularVelocity = spinVel,
                feedbackSummary = summary
            };
        }

        /// <summary>
        /// 썬더일레븐 22인 고유 필살기 슈팅 물리 탄도 산출 (우리 팀 플레이어 전용!)
        /// </summary>
        public static ComputedShotResult ComputeHissatsuShot(
            SoccerPlayerController shooter,
            SoccerBall ball,
            GoalkeeperAI opposingKeeper,
            int targetGoalSign,
            PlayerHissatsuType skill,
            Vector2 aimInput)
        {
            PlayerProfile prof = shooter.Profile;
            Vector3 startPos = ball.transform.position;
            Vector3 goalCenter = new Vector3(targetGoalSign * PitchHalfLength, 0f, 0f);
            float distToGoal = Vector2.Distance(new Vector2(startPos.x, startPos.z), new Vector2(goalCenter.x, goalCenter.z));

            Vector3 toGoalPlanar = goalCenter - new Vector3(startPos.x, 0f, startPos.z);
            if (toGoalPlanar.sqrMagnitude < 0.01f) toGoalPlanar = Vector3.right * targetGoalSign;
            toGoalPlanar.Normalize();
            Vector3 attackRight = Vector3.Cross(Vector3.up, toGoalPlanar).normalized;
            float screenRightZSign = Mathf.Abs(attackRight.z) > 0.01f ? Mathf.Sign(attackRight.z) : -targetGoalSign;
            float keeperZ = opposingKeeper != null ? opposingKeeper.transform.position.z : 0f;

            // 코너 목표 선정: 방향키 입력 우선, 미입력 시 골키퍼 반대쪽 사각지대 코너 조준!
            float openSideSign = keeperZ >= 0f ? -1f : 1f;
            float targetZ;
            if (Mathf.Abs(aimInput.y) > 0.25f)
                targetZ = Mathf.Sign(aimInput.y) * Random.Range(2.65f, 3.30f);
            else if (skill == PlayerHissatsuType.BananaShot)
                targetZ = screenRightZSign * Random.Range(2.80f, 3.32f); // 야말 왼발 파포스트 사각지대!
            else
                targetZ = openSideSign * Random.Range(2.55f, 3.25f);

            float targetY = Random.Range(1.48f, 2.14f);
            float shotSpeed = 39.5f;
            Vector3 magnusAccel = Vector3.down * 4.2f;
            Vector3 spinVel = attackRight * 34f;
            ImpactVfxType vfxType = ImpactVfxType.BlazingFire;
            PreferredFoot foot = prof != null ? prof.preferredFoot : PreferredFoot.Right;

            switch (skill)
            {
                case PlayerHissatsuType.WolfLegend: // 음바페: 초음속 늑대 빔 직선 강슛
                    shotSpeed = 46.5f;
                    targetY = Random.Range(1.15f, 1.98f);
                    magnusAccel = Vector3.down * 3.4f;
                    vfxType = ImpactVfxType.NeonLaser;
                    break;

                case PlayerHissatsuType.BananaShot: // 라민 야말: 초극강 왼발 파포스트 메가 바나나 커브!
                    shotSpeed = 40.5f;
                    targetY = Random.Range(1.55f, 2.18f);
                    float bananaCurl = (foot == PreferredFoot.Left ? 1f : -1f);
                    magnusAccel = attackRight * (bananaCurl * 24.5f) + Vector3.down * 2.8f;
                    spinVel = Vector3.up * (bananaCurl * 64f);
                    vfxType = ImpactVfxType.GoldenLightning;
                    break;

                case PlayerHissatsuType.EmperorPenguin2: // 주드 벨링엄: 보라빛 황제 펭귄 급강하 캐논 슛
                    shotSpeed = 44.5f;
                    targetY = Random.Range(1.25f, 2.04f);
                    magnusAccel = Vector3.down * 8.2f + attackRight * (openSideSign * 5.2f);
                    vfxType = ImpactVfxType.CosmicPlasma;
                    break;

                case PlayerHissatsuType.EternalBlizzard: // 콜 파머: 절대영도 눈보라 초정밀 왼발 레이저 커브
                    shotSpeed = 44.0f;
                    targetY = Random.Range(1.38f, 2.12f);
                    magnusAccel = attackRight * 10.5f + Vector3.down * 3.4f;
                    spinVel = Vector3.up * 56f;
                    vfxType = ImpactVfxType.NeonLaser;
                    break;

                case PlayerHissatsuType.BakunetsuStorm: // 호나우두 R9: 화염 마신 메테오 대폭발 강슛
                    shotSpeed = 48.0f;
                    targetY = Random.Range(1.42f, 2.14f);
                    magnusAccel = Vector3.down * 8.6f;
                    vfxType = ImpactVfxType.BlazingFire;
                    break;

                case PlayerHissatsuType.FireTornado: // 호날두: 공중 화염 회오리 궁극 슛
                    shotSpeed = 47.5f;
                    targetY = Random.Range(1.48f, 2.16f);
                    magnusAccel = Vector3.down * 8.2f - attackRight * 5.8f;
                    spinVel = attackRight * 52f - Vector3.up * 44f;
                    vfxType = ImpactVfxType.BlazingFire;
                    break;

                case PlayerHissatsuType.GodKnows: // 리오넬 메시: 대천사 황금 날개 절대 왼발 감아차기 슛
                    shotSpeed = 45.0f;
                    targetY = Random.Range(1.62f, 2.18f);
                    magnusAccel = attackRight * 15.5f + Vector3.down * 4.6f;
                    spinVel = Vector3.up * 58f;
                    vfxType = ImpactVfxType.GoldenLightning;
                    break;

                case PlayerHissatsuType.TigerDrive: // 마테우스: 하프라인에서도 그물을 찢는 초장거리 타이거 캐논 슛!
                    shotSpeed = 50.0f;
                    targetY = Random.Range(1.52f, 2.14f);
                    magnusAccel = Vector3.down * 6.4f;
                    vfxType = ImpactVfxType.GoldenLightning;
                    break;

                case PlayerHissatsuType.HeavensTime: // 페드리: 황금 시간 정지 후 초정밀 골든 커브 슛!
                    shotSpeed = 44.5f;
                    targetY = Random.Range(1.52f, 2.16f);
                    magnusAccel = attackRight * (-13.5f) + Vector3.down * 4.2f;
                    spinVel = Vector3.up * (-56f);
                    vfxType = ImpactVfxType.GoldenLightning;
                    break;

                case PlayerHissatsuType.WindGodsDance: // 비티냐: 에메랄드 쌍회오리 중거리 태풍 슛!
                    shotSpeed = 45.5f;
                    targetY = Random.Range(1.42f, 2.14f);
                    magnusAccel = attackRight * (openSideSign * 11.2f) + Vector3.down * 5.8f;
                    spinVel = Vector3.up * (openSideSign * 58f);
                    vfxType = ImpactVfxType.EmeraldSonic;
                    break;

                case PlayerHissatsuType.BunshinFeint: // 마라도나: 4인 잔상 분신 왼발 환상 감아차기 슛!
                    shotSpeed = 46.0f;
                    targetY = Random.Range(1.56f, 2.18f);
                    magnusAccel = attackRight * 16.5f + Vector3.down * 4.8f;
                    spinVel = Vector3.up * 62f;
                    vfxType = ImpactVfxType.CosmicPlasma;
                    break;

                case PlayerHissatsuType.LightningAccel: // 사비: 6연발 낙뢰 초광속 번개 캐논 중거리 슛!
                    shotSpeed = 47.5f;
                    targetY = Random.Range(1.38f, 2.12f);
                    magnusAccel = Vector3.down * 6.8f + attackRight * (-6.5f);
                    spinVel = attackRight * 46f;
                    vfxType = ImpactVfxType.NeonLaser;
                    break;

                case PlayerHissatsuType.TenkuuOtoshi: // 펠레: 우주 은하수 공중 초급강하 유성 슛!
                    shotSpeed = 48.5f;
                    targetY = Random.Range(1.42f, 2.14f);
                    magnusAccel = Vector3.down * 11.5f;
                    spinVel = attackRight * 60f;
                    vfxType = ImpactVfxType.CosmicPlasma;
                    break;
            }

            Vector3 finalTarget = new Vector3(
                goalCenter.x + targetGoalSign * 0.40f,
                targetY,
                Mathf.Clamp(targetZ, -3.32f, 3.32f));

            bool isLongCannon = skill == PlayerHissatsuType.TigerDrive;
            float flightTime = Mathf.Clamp(distToGoal / Mathf.Max(18f, shotSpeed * 0.94f), 0.25f, isLongCannon ? 1.42f : 1.72f);

            float k = ball.Rb != null ? Mathf.Max(0.001f, ball.Rb.linearDamping) : 0.22f;
            float alpha = (1f - Mathf.Exp(-k * flightTime)) / k;
            Vector3 totalAccel = Physics.gravity + magnusAccel;
            Vector3 launchVel = ((finalTarget - startPos) - totalAccel * ((flightTime - alpha) / k)) / Mathf.Max(0.05f, alpha);

            float maxAllowed = isLongCannon ? 53.0f : 49.5f;
            if (launchVel.magnitude > maxAllowed)
                launchVel = launchVel.normalized * maxAllowed;

            ShotType sType = skill == PlayerHissatsuType.FireTornado ? ShotType.FireTornado : ShotType.HissatsuSuper;
            ShotMetadata meta = new ShotMetadata
            {
                shooter = shooter,
                shotType = sType,
                vfxType = vfxType,
                footUsed = foot,
                usedWeakFoot = false,
                shotQuality01 = 1.12f,
                initialSpeedMps = launchVel.magnitude,
                targetPoint = finalTarget,
                targetTeamGoal = targetGoalSign
            };

            string skillTitle = (prof != null && !string.IsNullOrEmpty(prof.skillNameKor)) ? prof.skillNameKor : "필살 슛";
            int kmh = Mathf.RoundToInt(launchVel.magnitude * 3.6f);
            return new ComputedShotResult
            {
                metadata = meta,
                launchVelocity = launchVel,
                magnusAcceleration = magnusAccel,
                curveDuration = flightTime * 1.10f,
                spinAngularVelocity = spinVel,
                feedbackSummary = $"⚡ [{skillTitle}!!] ({kmh} km/h)"
            };
        }

        public static string GetShotKoreanName(ShotType type)
        {
            switch (type)
            {
                case ShotType.OverheadKick: return "오버헤드킥";
                case ShotType.AcrobaticVolley: return "아크로바틱 시저스 발리";
                case ShotType.FinesseCurve: return "감아차기 슛";
                case ShotType.CloneShot: return "분신 슛";
                case ShotType.FireTornado: return "파이어 토네이도";
                case ShotType.ChipShot: return "칩 슛";
                case ShotType.LowDriven: return "낮게 깔아차기";
                case ShotType.HissatsuSuper: return "필살 슛";
                default: return "파워 슈팅";
            }
        }

        public static string GetVfxKoreanName(ImpactVfxType vfx)
        {
            switch (vfx)
            {
                case ImpactVfxType.BlazingFire: return "🔥 인페르노 불꽃";
                case ImpactVfxType.NeonLaser: return "⚡ 네온 레이저";
                case ImpactVfxType.CosmicPlasma: return "💜 코즈믹 플라즈마";
                case ImpactVfxType.GoldenLightning: return "⚡ 골든 썬더";
                case ImpactVfxType.EmeraldSonic: return "🐉 소닉 드래곤";
                default: return "✨ 슈퍼";
            }
        }
    }
}
