using System.Collections.Generic;
using NUnit.Framework;
using Soccer3D.Data;
using Soccer3D.Gameplay;
using UnityEngine;

namespace Soccer3D.Tests.EditMode
{
    [TestFixture]
    public class DribbleSimulationTests
    {
        private readonly List<GameObject> _createdObjects = new List<GameObject>();

        private static PlayerProfile CreateTestProfile(
            int pace = 88,
            int agility = 88,
            int dribbling = 88,
            int ballControl = 88,
            int balance = 85,
            int physical = 78,
            int defense = 55,
            int reactions = 86,
            int stars = 5,
            AcceleRateType? acceleRate = AcceleRateType.Controlled,
            int heightCm = 178,
            int weightKg = 74)
        {
            var profile = new PlayerProfile
            {
                playerName = "SimTestPlayer",
                positionCode = "ST",
                positionLine = PositionLine.Forward,
                heightCm = heightCm,
                weightKg = weightKg,
                preferredFoot = PreferredFoot.Right,
                weakFootStars = 4,
                pace = pace,
                agility = agility,
                finishing = 85,
                shotPower = 84,
                longShots = 80,
                curve = 82,
                acrobatics = 82,
                passing = 84,
                defense = defense,
                physical = physical,
                reactions = reactions,
                overall = 87
            };
            profile.WithDribbleProfile(dribbling, ballControl, balance, stars, acceleRate);
            return profile;
        }

        private SoccerBall CreateTestBall(Vector3 pos)
        {
            var go = new GameObject("SimTestBall");
            _createdObjects.Add(go);
            var ball = go.AddComponent<SoccerBall>();
            ball.EnsurePhysicsComponents();
            ball.ResetAtPosition(pos);
            return ball;
        }

        private SoccerPlayerController CreateSimPlayer(
            string name,
            PlayerProfile profile,
            SoccerBall ball,
            Vector3 position,
            int goalSign = 1,
            bool aiControlled = false,
            int seed = 12345)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            go.transform.position = position;
            var player = go.AddComponent<SoccerPlayerController>();
            player.InitializeForSimulation(profile, ball, aiControlled, goalSign);
            player.transform.position = position;
            player.SetDeterministicMode(true, seed);
            return player;
        }

        private static void LinkOpponents(SoccerPlayerController a, SoccerPlayerController b)
        {
            if (!a.opponents.Contains(b)) a.opponents.Add(b);
            if (!b.opponents.Contains(a)) b.opponents.Add(a);
            a.opponent = b;
            b.opponent = a;
        }

        private static void AssertVector3Finite(Vector3 v, string label)
        {
            Assert.IsTrue(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z),
                $"{label} contains NaN/Infinity: {v}");
        }

        private static void AssertQuaternionFinite(Quaternion q, string label)
        {
            Assert.IsTrue(float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w),
                $"{label} contains NaN/Infinity: {q}");
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                    Object.DestroyImmediate(_createdObjects[i]);
            }
            _createdObjects.Clear();
        }

        [Test]
        public void MovingDribble_HasNonGluingTouchOscillation_AndNoTeleportSpikes()
        {
            foreach (bool sprint in new[] { false, true })
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer(
                    sprint ? "SprintCarrier" : "NormalCarrier",
                    CreateTestProfile(),
                    ball,
                    Vector3.zero);

                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                float minDist = float.MaxValue;
                float maxDist = 0f;
                int touchCount = 0;
                Vector3 prevBallPos = carrier.DribbleBallWorldPosition;

                var input = new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintHeld = sprint,
                    useBroadcastRelativeInput = true
                };

                const float dt = 0.02f;
                for (int i = 0; i < 65; i++)
                {
                    DribbleStepMetrics m = carrier.StepDribbleSimulation(dt, input);
                    Assert.AreSame(carrier, ball.CurrentOwner, $"Carrier lost ball unexpectedly on step {i} (sprint={sprint})");

                    if (m.touchTriggeredThisStep)
                        touchCount++;

                    if (i >= 6 && m.playerPlanarSpeedMps >= 1.5f)
                    {
                        minDist = Mathf.Min(minDist, m.ballPlayerDistanceMeters);
                        maxDist = Mathf.Max(maxDist, m.ballPlayerDistanceMeters);
                    }

                    Vector3 curBallPos = carrier.DribbleBallWorldPosition;
                    if (i >= 2)
                    {
                        float stepMove = Vector3.Distance(prevBallPos, curBallPos);
                        float maxAllowed = Mathf.Max(m.ballPlanarSpeedMps, m.playerPlanarSpeedMps) * dt + 0.15f;
                        Assert.LessOrEqual(stepMove, maxAllowed,
                            $"Teleport spike detected at step {i} (sprint={sprint}): moved {stepMove:F3}m > {maxAllowed:F3}m");
                    }
                    prevBallPos = curBallPos;
                }

                Assert.GreaterOrEqual(touchCount, 2, $"Expected >= 2 dribble touches over 1.3s (sprint={sprint})");
                Assert.GreaterOrEqual(maxDist - minDist, 0.10f,
                    $"Ball appears glued to foot (sprint={sprint}): maxDist={maxDist:F3}, minDist={minDist:F3}");
            }
        }

        [Test]
        public void DribbleStances_TargetTouchSeparationOrdering_SprintGreaterThanNormalGreaterThanCloseControl()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController carrier = CreateSimPlayer("StanceCarrier", CreateTestProfile(), ball, Vector3.zero);
            SoccerPlayerController farOpp = CreateSimPlayer("FarOpp", CreateTestProfile(), ball, new Vector3(20f, 0f, 0f), goalSign: -1);
            LinkOpponents(carrier, farOpp);

            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            float StepAndReadTarget(DribbleInputState input, DribbleStance expectedStance)
            {
                DribbleStepMetrics metrics = default;
                for (int i = 0; i < 25; i++)
                    metrics = carrier.StepDribbleSimulation(0.02f, input);
                Assert.AreEqual(expectedStance, carrier.ActiveDribbleStance);
                return metrics.targetTouchDistanceMeters;
            }

            float sprintDist = StepAndReadTarget(new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                useBroadcastRelativeInput = true
            }, DribbleStance.Sprint);

            float normalDist = StepAndReadTarget(new DribbleInputState
            {
                moveInput = Vector2.right,
                useBroadcastRelativeInput = true
            }, DribbleStance.Normal);

            float precisionDist = StepAndReadTarget(new DribbleInputState
            {
                moveInput = Vector2.right,
                shieldOrPrecisionHeld = true,
                useBroadcastRelativeInput = true
            }, DribbleStance.PrecisionFaceUp);

            farOpp.transform.position = carrier.transform.position + new Vector3(1.6f, 0f, 0f);
            float shieldDist = StepAndReadTarget(new DribbleInputState
            {
                moveInput = Vector2.right,
                shieldOrPrecisionHeld = true,
                useBroadcastRelativeInput = true
            }, DribbleStance.Shielding);

            Assert.Greater(sprintDist, normalDist, "Sprint target touch distance must exceed Normal");
            Assert.Greater(normalDist, precisionDist, "Normal target touch distance must exceed PrecisionFaceUp");
            Assert.Greater(normalDist, shieldDist, "Normal target touch distance must exceed Shielding");
        }

        [Test]
        public void EffectiveTopSpeedAndAcceleRateType_ReflectInSimulatedVelocity()
        {
            // 1) Fast vs slow EffectiveTopSpeed
            PlayerProfile fastProf = CreateTestProfile(pace: 98, agility: 92, dribbling: 92, weightKg: 64);
            PlayerProfile slowProf = CreateTestProfile(pace: 55, agility: 72, dribbling: 76, weightKg: 90);
            Assert.Greater(fastProf.EffectiveTopSpeed, slowProf.EffectiveTopSpeed + 1.5f);

            SoccerBall fastBall = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerBall slowBall = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController fastPlayer = CreateSimPlayer("Fast", fastProf, fastBall, Vector3.zero);
            SoccerPlayerController slowPlayer = CreateSimPlayer("Slow", slowProf, slowBall, Vector3.zero);
            fastBall.SetOwner(fastPlayer);
            fastPlayer.SnapOwnedBallImmediate();
            slowBall.SetOwner(slowPlayer);
            slowPlayer.SnapOwnedBallImmediate();

            var sprintInput = new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                useBroadcastRelativeInput = true
            };

            DribbleStepMetrics fastMetrics = default;
            DribbleStepMetrics slowMetrics = default;
            for (int i = 0; i < 75; i++)
            {
                fastMetrics = fastPlayer.StepDribbleSimulation(0.02f, sprintInput);
                slowMetrics = slowPlayer.StepDribbleSimulation(0.02f, sprintInput);
            }

            Assert.Greater(fastMetrics.playerPlanarSpeedMps, slowMetrics.playerPlanarSpeedMps + 1.0f);
            Assert.LessOrEqual(fastMetrics.playerPlanarSpeedMps, fastProf.EffectiveTopSpeed + 0.05f);
            Assert.LessOrEqual(slowMetrics.playerPlanarSpeedMps, slowProf.EffectiveTopSpeed + 0.05f);

            // 2) Explosive vs Lengthy early acceleration
            PlayerProfile expProf = CreateTestProfile(pace: 90, agility: 88, dribbling: 90, acceleRate: AcceleRateType.Explosive);
            PlayerProfile lenProf = CreateTestProfile(pace: 90, agility: 88, dribbling: 90, acceleRate: AcceleRateType.Lengthy);

            SoccerBall expBall = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerBall lenBall = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController expPlayer = CreateSimPlayer("Explosive", expProf, expBall, Vector3.zero);
            SoccerPlayerController lenPlayer = CreateSimPlayer("Lengthy", lenProf, lenBall, Vector3.zero);
            expBall.SetOwner(expPlayer);
            expPlayer.SnapOwnedBallImmediate();
            lenBall.SetOwner(lenPlayer);
            lenPlayer.SnapOwnedBallImmediate();

            DribbleStepMetrics expEarly = default;
            DribbleStepMetrics lenEarly = default;
            for (int i = 0; i < 14; i++) // 0.28s early sprint
            {
                expEarly = expPlayer.StepDribbleSimulation(0.02f, sprintInput);
                lenEarly = lenPlayer.StepDribbleSimulation(0.02f, sprintInput);
            }

            Assert.Greater(expEarly.playerPlanarSpeedMps, lenEarly.playerPlanarSpeedMps + 0.35f,
                $"Explosive ({expEarly.playerPlanarSpeedMps:F2}) should accelerate faster than Lengthy ({lenEarly.playerPlanarSpeedMps:F2}) in early 0.28s");
        }

        [Test]
        public void SharpTurns90And180_RedirectWithTurnSpeedFloorAndPursuitWithoutSnapping()
        {
            float RunTurnTest(Vector2 postTurnDir, out float speedRightAfterTurn, out float maxBallStepDelta)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("TurnCarrier", CreateTestProfile(), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                var fwdInput = new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintHeld = true,
                    useBroadcastRelativeInput = true
                };
                for (int i = 0; i < 30; i++)
                    carrier.StepDribbleSimulation(0.02f, fwdInput);

                float preTurnSpeed = carrier.PlanarVelocity.magnitude;
                Assert.Greater(preTurnSpeed, 5.5f);

                var turnInput = new DribbleInputState
                {
                    moveInput = postTurnDir,
                    sprintHeld = false,
                    useBroadcastRelativeInput = true
                };

                speedRightAfterTurn = 0f;
                maxBallStepDelta = 0f;
                Vector3 prevBall = carrier.DribbleBallWorldPosition;

                for (int i = 0; i < 30; i++)
                {
                    DribbleStepMetrics m = carrier.StepDribbleSimulation(0.02f, turnInput);
                    if (i == 1)
                        speedRightAfterTurn = m.playerPlanarSpeedMps;

                    Vector3 curBall = carrier.DribbleBallWorldPosition;
                    maxBallStepDelta = Mathf.Max(maxBallStepDelta, Vector3.Distance(prevBall, curBall));
                    prevBall = curBall;
                    Assert.AreSame(carrier, ball.CurrentOwner, $"Ball lost during turn at step {i}");
                }

                Vector3 expectedDir = new Vector3(postTurnDir.x, 0f, postTurnDir.y).normalized;
                float align = Vector3.Dot(carrier.PlanarVelocity.normalized, expectedDir);
                Assert.Greater(align, 0.90f, $"Player should align to new turn direction {expectedDir}, dot={align:F2}");
                return preTurnSpeed;
            }

            RunTurnTest(Vector2.up, out float speedAfter90, out float maxDelta90);
            RunTurnTest(Vector2.left, out float speedAfter180, out float maxDelta180);

            Assert.Greater(speedAfter90, 1.5f, "90 deg turn should preserve turn speed floor");
            Assert.Less(speedAfter180, speedAfter90, "180 deg pivot cutback should brake more than 90 deg turn");
            Assert.Less(maxDelta90, 0.45f, "No per-step snap spike during 90 deg turn");
            Assert.Less(maxDelta180, 0.45f, "No per-step snap spike during 180 deg turn");
        }

        [Test]
        public void OpponentProximity_CompressesTouchDistanceAndBiasesLateralPocketAwayFromDefender()
        {
            // Open space (>= 12m)
            SoccerBall openBall = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController openCarrier = CreateSimPlayer("OpenCarrier", CreateTestProfile(), openBall, Vector3.zero);
            SoccerPlayerController farOpp = CreateSimPlayer("FarOpp", CreateTestProfile(), openBall, new Vector3(14f, 0f, 0f), goalSign: -1);
            LinkOpponents(openCarrier, farOpp);
            openBall.SetOwner(openCarrier);
            openCarrier.SnapOwnedBallImmediate();

            // Frontal pressure at 2.5m (slightly to carrier's right: -Z since fwd is +X)
            SoccerBall pressBall = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController pressCarrier = CreateSimPlayer("PressCarrier", CreateTestProfile(), pressBall, Vector3.zero);
            SoccerPlayerController nearOpp = CreateSimPlayer("NearOpp", CreateTestProfile(), pressBall, new Vector3(2.4f, 0f, -0.7f), goalSign: -1);
            LinkOpponents(pressCarrier, nearOpp);
            pressBall.SetOwner(pressCarrier);
            pressCarrier.SnapOwnedBallImmediate();

            var input = new DribbleInputState
            {
                moveInput = Vector2.right,
                useBroadcastRelativeInput = true
            };

            DribbleStepMetrics openMetrics = default;
            DribbleStepMetrics pressMetrics = default;
            for (int i = 0; i < 6; i++)
            {
                // Keep nearOpp at constant 2.5m frontal-right offset to measure steady pressure response
                nearOpp.transform.position = pressCarrier.transform.position + new Vector3(2.35f, 0f, -0.85f);
                openMetrics = openCarrier.StepDribbleSimulation(0.02f, input);
                pressMetrics = pressCarrier.StepDribbleSimulation(0.02f, input);
            }

            Assert.GreaterOrEqual(pressCarrier.CurrentPressureSnapshot.pressure01, 0.55f,
                "Frontal opponent at ~2.5m should produce pressure01 >= 0.55");
            Assert.IsTrue(pressCarrier.CurrentPressureSnapshot.isUnderPressure);
            Assert.Less(pressMetrics.targetTouchDistanceMeters, openMetrics.targetTouchDistanceMeters,
                "Target touch distance under 2.5m pressure must be strictly smaller than in open space");

            // Lateral pocket bias: opponent is on carrier's right (z < 0), so ball pocket should shift away (+Z)
            for (int i = 0; i < 12; i++)
            {
                nearOpp.transform.position = pressCarrier.transform.position + new Vector3(2.15f, 0f, -1.0f);
                pressCarrier.StepDribbleSimulation(0.02f, input);
            }
            Assert.Greater(pressCarrier.DribbleBallWorldPosition.z - pressCarrier.transform.position.z, 0.02f,
                "Ball pocket should bias laterally away from pressing defender on carrier's right (-Z -> +Z)");
        }

        [Test]
        public void ShieldingVsPrecisionFaceUp_SwitchesAt2Point2mThreshold()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero);
            SoccerPlayerController opp = CreateSimPlayer("Opp", CreateTestProfile(), ball, new Vector3(1.8f, 0f, 0f), goalSign: -1);
            LinkOpponents(carrier, opp);

            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            var cInput = new DribbleInputState
            {
                moveInput = Vector2.right,
                shieldOrPrecisionHeld = true,
                useBroadcastRelativeInput = true
            };

            carrier.StepDribbleSimulation(0.02f, cInput);
            Assert.AreEqual(DribbleStance.Shielding, carrier.ActiveDribbleStance);
            Assert.IsTrue(carrier.IsShieldingBall);
            Assert.IsFalse(carrier.IsPrecisionDribbling);

            opp.transform.position = carrier.transform.position + new Vector3(2.6f, 0f, 0f);
            carrier.StepDribbleSimulation(0.02f, cInput);
            Assert.AreEqual(DribbleStance.PrecisionFaceUp, carrier.ActiveDribbleStance);
            Assert.IsTrue(carrier.IsPrecisionDribbling);
            Assert.IsFalse(carrier.IsShieldingBall);
        }

        [Test]
        public void ResolveDribbleContest_ExposedBallTriggersStealOrDeflection_WithoutDualOwnershipOrPingPong()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            PlayerProfile weakCarrierProf = CreateTestProfile(
                pace: 75, agility: 70, dribbling: 52, ballControl: 52, balance: 50, physical: 52, reactions: 55);
            PlayerProfile eliteDefProf = CreateTestProfile(
                pace: 85, agility: 82, dribbling: 74, ballControl: 76, balance: 85, physical: 94, defense: 96, reactions: 94);

            SoccerPlayerController carrier = CreateSimPlayer("WeakCarrier", weakCarrierProf, ball, Vector3.zero, goalSign: 1, seed: 77);
            SoccerPlayerController defender = CreateSimPlayer("EliteDefender", eliteDefProf, ball, new Vector3(0.95f, 0f, 0f), goalSign: -1, seed: 77);
            LinkOpponents(carrier, defender);

            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            DribbleContestOutcome observedOutcome = DribbleContestOutcome.None;
            SoccerPlayerController observedChallenger = null;
            carrier.OnDribbleContestResolved += (outcome, chal) =>
            {
                if (outcome == DribbleContestOutcome.DefenderStoleClean || outcome == DribbleContestOutcome.LooseBallDeflection)
                {
                    observedOutcome = outcome;
                    observedChallenger = chal;
                }
            };

            var fwdInput = new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                useBroadcastRelativeInput = true
            };

            for (int i = 0; i < 40 && observedOutcome == DribbleContestOutcome.None; i++)
            {
                defender.transform.position = carrier.DribbleBallWorldPosition + new Vector3(0.35f, -SoccerBall.BallRadius, 0f);
                carrier.StepDribbleSimulation(0.02f, fwdInput);
            }

            Assert.IsTrue(
                observedOutcome == DribbleContestOutcome.DefenderStoleClean ||
                observedOutcome == DribbleContestOutcome.LooseBallDeflection,
                $"Expected steal or deflection on exposed ball, got {observedOutcome}");
            Assert.AreSame(defender, observedChallenger);
            Assert.AreNotSame(carrier, ball.CurrentOwner, "Former carrier must not retain ownership after losing contest");

            if (observedOutcome == DribbleContestOutcome.DefenderStoleClean)
                Assert.AreSame(defender, ball.CurrentOwner, "Defender should cleanly own ball on DefenderStoleClean");
            else
                Assert.IsNull(ball.CurrentOwner, "Ball should be loose on LooseBallDeflection");

            // Anti-ping-pong guardrail: immediate subsequent step must not let carrier re-claim
            Assert.IsFalse(ball.CanBeClaimedBy(carrier), "Carrier should be under pickup lockout to prevent ping-pong");
            carrier.StepDribbleSimulation(0.02f, fwdInput);
            Assert.AreNotSame(carrier, ball.CurrentOwner, "Carrier must not immediately re-claim after losing contest");
        }

        [Test]
        public void ResolveDribbleContest_RespectsHardExclusions()
        {
            var fwdInput = new DribbleInputState { moveInput = Vector2.right, useBroadcastRelativeInput = true };

            // 1) Teammate exclusion
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController mate = CreateSimPlayer("Mate", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: 1);
                carrier.opponents.Add(mate); // even if mistakenly listed in opponents, same teamSign must exclude!
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 15; i++)
                {
                    mate.transform.position = carrier.DribbleBallWorldPosition;
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                }
                Assert.AreEqual(0, contestEvents, "Teammate must never trigger dribble contest");
                Assert.AreSame(carrier, ball.CurrentOwner);
            }

            // 2) Disabled defender exclusion
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController disabledDef = CreateSimPlayer("DisabledDef", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, disabledDef);
                disabledDef.SetControlsEnabled(false);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 15; i++)
                {
                    disabledDef.transform.position = carrier.DribbleBallWorldPosition;
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                }
                Assert.AreEqual(0, contestEvents, "Disabled defender must be excluded from contest");
            }

            // 3) Stunned defender exclusion
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController stunnedDef = CreateSimPlayer("StunnedDef", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, stunnedDef);
                stunnedDef.ApplyBriefStumble(Vector3.zero, 1.0f);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 15; i++)
                {
                    stunnedDef.transform.position = carrier.DribbleBallWorldPosition;
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                }
                Assert.AreEqual(0, contestEvents, "Stunned defender must be excluded from contest");
            }

            // 4) Airborne carrier exclusion (JumpHeightOffset >= 0.30f)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("AirCarrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController def = CreateSimPlayer("Def", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, def);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                carrier.TriggerManualJump();
                for (int i = 0; i < 5; i++)
                    carrier.StepDribbleSimulation(0.02f, new DribbleInputState { useBroadcastRelativeInput = true });
                Assert.GreaterOrEqual(carrier.JumpHeightOffset, 0.30f);

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                def.transform.position = carrier.DribbleBallWorldPosition;
                carrier.StepDribbleSimulation(0.02f, fwdInput);
                Assert.AreEqual(0, contestEvents, "Airborne carrier (>= 0.30m) must be excluded from ground dribble contest");
            }

            // 5) Goalkeeper-held exclusion
            {
                SoccerBall ball = CreateTestBall(Vector3.zero);
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController def = CreateSimPlayer("Def", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, def);
                ball.SetKeeperHoldLock(true, heldInHands: true);

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                carrier.StepDribbleSimulation(0.02f, fwdInput);
                Assert.AreEqual(0, contestEvents, "Keeper-held ball must never trigger dribble contest");
            }
        }

        [Test]
        public void FcOnlineInputs_ZStopZTechQStopKnockOnAndECSuperCancel_TransitionCleanly()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController carrier = CreateSimPlayer("FcCarrier", CreateTestProfile(), ball, Vector3.zero);
            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            // Z without direction => BallStopFaceGoal
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                technicalOrFinessePressedThisFrame = true,
                technicalOrFinesseHeld = true,
                useBroadcastRelativeInput = true
            });
            Assert.AreEqual(DribbleStance.BallStopFaceGoal, carrier.ActiveDribbleStance);

            // Z + direction => Technical
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                moveInput = Vector2.right,
                technicalOrFinesseHeld = true,
                useBroadcastRelativeInput = true
            });
            Assert.AreEqual(DribbleStance.Technical, carrier.ActiveDribbleStance);

            // Q without direction => BallStopInPlace
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                stopOrInfiltratePressedThisFrame = true,
                stopOrInfiltrateHeld = true,
                useBroadcastRelativeInput = true
            });
            Assert.AreEqual(DribbleStance.BallStopInPlace, carrier.ActiveDribbleStance);

            // E + C Super Cancel cancels active shot charge without launching shot
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                moveInput = Vector2.right,
                shootPressedThisFrame = true,
                shootHeld = true,
                useBroadcastRelativeInput = true
            });
            Assert.IsTrue(carrier.IsChargingShot, "Holding D should initiate shot charge");

            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                shieldOrPrecisionHeld = true,
                useBroadcastRelativeInput = true
            });
            Assert.IsFalse(carrier.IsChargingShot, "E+C Super Cancel must abort shot charge");
            Assert.AreSame(carrier, ball.CurrentOwner, "Super Cancel must keep ball with carrier");

            // E + Shift Knock-On burst releases ball ahead with momentum
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                skillOrKnockShiftPressedThisFrame = true,
                skillOrKnockShiftHeld = true,
                useBroadcastRelativeInput = true
            });
            Assert.AreEqual(DribbleStance.KnockOnBurst, carrier.ActiveDribbleStance);
            Assert.IsNull(ball.CurrentOwner, "Knock-On burst should release ball ahead");
            Assert.Greater(ball.EffectiveVelocity.x, carrier.Profile.EffectiveTopSpeed);
        }

        [Test]
        public void SkillMoves_ShiftDirCShiftCZAndStarGating_ExecuteAndClampProperly()
        {
            // 5-star player: C+Z (DragBack), C+Shift (LaCroqueta), Shift+Back+ArrowTap (MarseilleRoulette)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController p5 = CreateSimPlayer("FiveStar", CreateTestProfile(stars: 5), ball, Vector3.zero);
                ball.SetOwner(p5);
                p5.SnapOwnedBallImmediate();

                p5.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    shieldOrPrecisionHeld = true,
                    technicalOrFinessePressedThisFrame = true,
                    technicalOrFinesseHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.AreEqual(DribbleStance.SkillMove, p5.ActiveDribbleStance, "C+Z should trigger DragBack skill move");
                Assert.IsTrue(p5.IsPerformingSkillMove);
            }

            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController p5 = CreateSimPlayer("FiveStarCroqueta", CreateTestProfile(stars: 5), ball, Vector3.zero);
                ball.SetOwner(p5);
                p5.SnapOwnedBallImmediate();

                p5.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    shieldOrPrecisionHeld = true,
                    skillOrKnockShiftPressedThisFrame = true,
                    skillOrKnockShiftHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.AreEqual(DribbleStance.SkillMove, p5.ActiveDribbleStance, "C+Shift should trigger LaCroqueta skill move");
            }

            // 1-star player: requesting 4-star skill via C+Shift still executes safely clamped to 1-star (BallRoll)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController p1 = CreateSimPlayer("OneStar", CreateTestProfile(stars: 1), ball, Vector3.zero);
                ball.SetOwner(p1);
                p1.SnapOwnedBallImmediate();

                p1.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.left,
                    skillOrKnockShiftPressedThisFrame = true,
                    skillOrKnockShiftHeld = true,
                    directionTappedThisFrame = true,
                    useBroadcastRelativeInput = true
                });
                Assert.AreEqual(DribbleStance.SkillMove, p1.ActiveDribbleStance,
                    "1-star player requesting Shift+Back should clamp gracefully to 1-star skill move");
                Assert.AreSame(p1, ball.CurrentOwner);
            }
        }

        [Test]
        public void FakeShotCancel_DToSAndAToS_WorksForSameFrameChargingAndPendingDrivenWindow()
        {
            // 1) Same-frame D+S without movement -> Fake Shot Stop
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("SameFrameStop", CreateTestProfile(), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintHeld = true,
                    useBroadcastRelativeInput = true
                });
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    shootPressedThisFrame = true,
                    shootHeld = true,
                    passPressedThisFrame = true,
                    passHeld = true,
                    useBroadcastRelativeInput = true
                });

                Assert.AreSame(carrier, ball.CurrentOwner, "Same-frame D+S must not launch shot or pass");
                Assert.AreEqual(0f, carrier.PlanarVelocity.magnitude, 0.01f, "Fake Shot Stop should halt player velocity");
            }

            // 2) Active D charge -> S cancel
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("ChargeCancel", CreateTestProfile(), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shootPressedThisFrame = true,
                    shootHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsTrue(carrier.IsChargingShot);

                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.up,
                    shootHeld = true,
                    passPressedThisFrame = true,
                    passHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsFalse(carrier.IsChargingShot);
                Assert.AreSame(carrier, ball.CurrentOwner, "D charge -> S fake shot must retain ball");
            }

            // 3) _pendingDrivenShotTimer window (D press -> D release -> S press)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("DrivenWindowCancel", CreateTestProfile(), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                // Frame 1: press D
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shootPressedThisFrame = true,
                    shootHeld = true,
                    useBroadcastRelativeInput = true
                });
                // Frame 2: release D (arms _pendingDrivenShotTimer = 0.14s)
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shootReleasedThisFrame = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsFalse(carrier.IsChargingShot);

                // Frame 3: press S inside pending driven window
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.up,
                    passPressedThisFrame = true,
                    passHeld = true,
                    useBroadcastRelativeInput = true
                });

                // Advance 0.25s to verify queued driven shot was truly cancelled and does NOT fire late
                for (int i = 0; i < 12; i++)
                    carrier.StepDribbleSimulation(0.02f, new DribbleInputState { useBroadcastRelativeInput = true });

                Assert.AreSame(carrier, ball.CurrentOwner,
                    "D->S inside _pendingDrivenShotTimer window must cancel queued shot permanently");
            }

            // 4) A -> S Cross Fake
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("CrossFake", CreateTestProfile(), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    lobPressedThisFrame = true,
                    lobHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsTrue(carrier.IsChargingCross);

                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.up,
                    lobHeld = true,
                    passPressedThisFrame = true,
                    passHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsFalse(carrier.IsChargingPass);
                Assert.AreSame(carrier, ball.CurrentOwner, "A->S Cross Fake must cancel lob cross and retain ball");
            }
        }

        [Test]
        public void FirstTouchBuffer028s_AndHeavyTouch_ExecuteOnBallTrap()
        {
            // 1) First-touch 0.28s input buffer: prime buffer while ball is outside reach, then clear input before ball enters reach
            {
                SoccerBall ball = CreateTestBall(new Vector3(2.2f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController receiver = CreateSimPlayer("BufferedReceiver", CreateTestProfile(), ball, Vector3.zero);

                // Step 1: outside reach, hold Right + E (primes 0.28s buffer)
                receiver.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsNull(ball.CurrentOwner);

                // Advance 0.10s with NO input, then move ball inside claim radius (0.80m)
                for (int i = 0; i < 5; i++)
                    receiver.StepDribbleSimulation(0.02f, new DribbleInputState { useBroadcastRelativeInput = true });

                ball.transform.position = receiver.transform.position + new Vector3(0.75f, SoccerBall.BallRadius, 0f);
                ball.Rb.position = ball.transform.position;

                DribbleStepMetrics m = receiver.StepDribbleSimulation(0.02f, new DribbleInputState { useBroadcastRelativeInput = true });
                Assert.AreSame(receiver, ball.CurrentOwner, "Player should claim loose ball inside claim radius");
                Assert.IsTrue(m.touchTriggeredThisStep, "First-touch trap should emit touch trigger");
                Assert.IsTrue(receiver.IsSprintingNow, "Buffered E+Dir within 0.28s should trigger sprint first-touch");
                Assert.GreaterOrEqual(m.targetTouchDistanceMeters, 1.15f);
            }

            // 2) Heavy touch: high-speed incoming ball (>= 16 m/s) while sprinting with lower ballControl
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.75f, SoccerBall.BallRadius, 0f));
                PlayerProfile lowCtrl = CreateTestProfile(ballControl: 58, dribbling: 68);
                SoccerPlayerController receiver = CreateSimPlayer("HeavyTouchPlayer", lowCtrl, ball, Vector3.zero);

                ball.ReleaseWithMomentum(null, new Vector3(-18.0f, 0f, 0f), 0f);
                DribbleStepMetrics m = receiver.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintHeld = true,
                    useBroadcastRelativeInput = true
                });

                Assert.AreSame(receiver, ball.CurrentOwner, "Player should trap fast pass (< maxTrapSpeed)");
                Assert.GreaterOrEqual(m.targetTouchDistanceMeters, 1.10f, "Heavy touch should push ball far ahead (>= 1.10m)");
                Assert.GreaterOrEqual(receiver.DribbleBallPlanarVelocity.magnitude, 4.5f,
                    "Heavy touch should impart strong forward ball velocity");
            }
        }

        [Test]
        public void MultiSecondStressTest_TenSecondsRapidTurnsAndInputs_ZeroNaNsOrInfinities()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController carrier = CreateSimPlayer("StressCarrier", CreateTestProfile(stars: 5), ball, Vector3.zero, goalSign: 1, seed: 999);
            SoccerPlayerController opp = CreateSimPlayer("StressOpp", CreateTestProfile(defense: 75), ball, new Vector3(3.2f, 0f, 1.0f), goalSign: -1, seed: 999);
            LinkOpponents(carrier, opp);

            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            Vector2[] dirs = { Vector2.right, Vector2.up, Vector2.left, Vector2.down, new Vector2(0.7f, 0.7f) };

            for (int step = 0; step < 550; step++) // 11.0s at 50Hz
            {
                int phase = (step / 25) % 6;
                Vector2 dir = dirs[(step / 18) % dirs.Length];
                var input = new DribbleInputState
                {
                    moveInput = dir,
                    sprintHeld = phase == 1,
                    shieldOrPrecisionHeld = phase == 2,
                    technicalOrFinesseHeld = phase == 3,
                    stopOrInfiltrateHeld = phase == 4 && step % 25 < 10,
                    skillOrKnockShiftPressedThisFrame = step % 45 == 10,
                    skillOrKnockShiftHeld = step % 45 == 10,
                    directionTappedThisFrame = step % 45 == 10,
                    shootPressedThisFrame = step % 70 == 5,
                    shootHeld = step % 70 == 5,
                    passPressedThisFrame = step % 70 == 6,
                    useBroadcastRelativeInput = true
                };

                // Keep opponent orbiting near carrier at safe pressure distance (2.6m)
                opp.transform.position = carrier.transform.position + new Vector3(
                    Mathf.Cos(step * 0.05f) * 2.6f,
                    0f,
                    Mathf.Sin(step * 0.05f) * 2.6f);

                // Re-claim if knock-on released the ball far
                if (ball.CurrentOwner == null && Vector3.Distance(ball.transform.position, carrier.transform.position) > 2.5f)
                {
                    ball.transform.position = carrier.transform.position + Vector3.right * 0.45f + Vector3.up * SoccerBall.BallRadius;
                    ball.SetOwner(carrier);
                    carrier.SnapOwnedBallImmediate();
                }

                DribbleStepMetrics m = carrier.StepDribbleSimulation(0.02f, input);

                AssertVector3Finite(carrier.transform.position, $"carrier.position@{step}");
                AssertQuaternionFinite(carrier.transform.rotation, $"carrier.rotation@{step}");
                AssertVector3Finite(carrier.PlanarVelocity, $"carrier.PlanarVelocity@{step}");
                AssertVector3Finite(carrier.DribbleBallWorldPosition, $"carrier.DribbleBallWorldPosition@{step}");
                AssertVector3Finite(carrier.DribbleBallPlanarVelocity, $"carrier.DribbleBallPlanarVelocity@{step}");
                AssertVector3Finite(ball.transform.position, $"ball.position@{step}");
                Assert.IsTrue(float.IsFinite(m.playerPlanarSpeedMps));
                Assert.IsTrue(float.IsFinite(m.ballPlanarSpeedMps));
                Assert.IsTrue(float.IsFinite(m.ballPlayerDistanceMeters));
                Assert.IsTrue(float.IsFinite(m.targetTouchDistanceMeters));
                Assert.IsTrue(float.IsFinite(m.touchPeriodSeconds));
                Assert.IsTrue(float.IsFinite(m.pressure01));
                Assert.IsTrue(float.IsFinite(carrier.CurrentPressureSnapshot.nearestDistanceMeters));
            }
        }

        [Test]
        public void SkillMove_CZAndCShift_ClearsShieldingAndPrecisionWhileCHeld()
        {
            // 1) C+Z (DragBack) with defender <= 2.2m: IsShieldingBall & IsPrecisionDribbling stay false during skill while C remains held
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("CZCarrier", CreateTestProfile(stars: 5), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController closeDef = CreateSimPlayer("CloseDef", CreateTestProfile(), ball, new Vector3(1.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, closeDef);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                // Hold C first -> Shielding active
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    shieldOrPrecisionHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsTrue(carrier.IsShieldingBall, "Precondition: C held near defender should activate Shielding");

                // Trigger C+Z DragBack
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    shieldOrPrecisionHeld = true,
                    technicalOrFinessePressedThisFrame = true,
                    technicalOrFinesseHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsTrue(carrier.IsPerformingSkillMove);
                Assert.AreEqual(DribbleStance.SkillMove, carrier.ActiveDribbleStance);
                Assert.IsFalse(carrier.IsShieldingBall, "C+Z trigger frame must clear IsShieldingBall");
                Assert.IsFalse(carrier.IsPrecisionDribbling, "C+Z trigger frame must clear IsPrecisionDribbling");

                // Keep C held on subsequent frames while DragBack executes
                for (int i = 0; i < 6 && carrier.IsPerformingSkillMove; i++)
                {
                    carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                    {
                        shieldOrPrecisionHeld = true,
                        useBroadcastRelativeInput = true
                    });
                    if (carrier.IsPerformingSkillMove)
                    {
                        Assert.IsFalse(carrier.IsShieldingBall, $"IsShieldingBall must not turn back on mid-skill (step {i}) while C is held");
                        Assert.IsFalse(carrier.IsPrecisionDribbling, $"IsPrecisionDribbling must not turn back on mid-skill (step {i}) while C is held");
                        Assert.AreEqual(DribbleStance.SkillMove, carrier.ActiveDribbleStance);
                    }
                }
            }

            // 2) C+Shift (LaCroqueta) in open space (> 2.2m): IsPrecisionDribbling & IsShieldingBall stay false while C remains held
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("CShiftCarrier", CreateTestProfile(stars: 5), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController farDef = CreateSimPlayer("FarDef", CreateTestProfile(), ball, new Vector3(14f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, farDef);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                // Hold C first -> PrecisionFaceUp active
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shieldOrPrecisionHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsTrue(carrier.IsPrecisionDribbling, "Precondition: C held in open space should activate PrecisionFaceUp");

                // Trigger C+Shift LaCroqueta
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shieldOrPrecisionHeld = true,
                    skillOrKnockShiftPressedThisFrame = true,
                    skillOrKnockShiftHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsTrue(carrier.IsPerformingSkillMove);
                Assert.AreEqual(DribbleStance.SkillMove, carrier.ActiveDribbleStance);
                Assert.IsFalse(carrier.IsShieldingBall);
                Assert.IsFalse(carrier.IsPrecisionDribbling);

                // Keep C held on subsequent frames while LaCroqueta executes
                for (int i = 0; i < 6 && carrier.IsPerformingSkillMove; i++)
                {
                    carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                    {
                        moveInput = Vector2.right,
                        shieldOrPrecisionHeld = true,
                        useBroadcastRelativeInput = true
                    });
                    if (carrier.IsPerformingSkillMove)
                    {
                        Assert.IsFalse(carrier.IsShieldingBall, $"IsShieldingBall must stay false during C+Shift skill (step {i})");
                        Assert.IsFalse(carrier.IsPrecisionDribbling, $"IsPrecisionDribbling must stay false during C+Shift skill (step {i})");
                        Assert.AreEqual(DribbleStance.SkillMove, carrier.ActiveDribbleStance);
                    }
                }
            }
        }

        [Test]
        public void TacticalCommands_ZShortTapCallShort_QShortTapInfiltrate_AndQLongHoldBallStopRelease()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController carrier = CreateSimPlayer("TacticalCarrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
            SoccerPlayerController mate = CreateSimPlayer("TacticalMate", CreateTestProfile(), ball, new Vector3(12f, 0f, 2f), goalSign: 1, aiControlled: true);
            carrier.teammates.Add(mate);
            mate.teammates.Add(carrier);

            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            // 1) Z short-tap (< 0.16s) -> CallShort
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                moveInput = Vector2.right,
                technicalOrFinessePressedThisFrame = true,
                technicalOrFinesseHeld = true,
                useBroadcastRelativeInput = true
            });
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                moveInput = Vector2.right,
                technicalOrFinesseReleasedThisFrame = true,
                useBroadcastRelativeInput = true
            });
            Assert.AreEqual(SoccerPlayerController.FifaTacticalCommandKind.CallShort, mate.ActiveTacticalCommand,
                "Short Z tap must trigger CallShort on teammate");

            // Advance past CallShort duration & flick cooldown cleanly
            for (int i = 0; i < 200; i++)
            {
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState { useBroadcastRelativeInput = true });
                mate.StepDribbleSimulation(0.02f, new DribbleInputState { useBroadcastRelativeInput = true });
            }
            Assert.AreEqual(SoccerPlayerController.FifaTacticalCommandKind.None, mate.ActiveTacticalCommand);

            // 2) Q long-hold (BallStopInPlace >= 0.30s) -> release MUST NOT fire InfiltrateRun
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                stopOrInfiltratePressedThisFrame = true,
                stopOrInfiltrateHeld = true,
                useBroadcastRelativeInput = true
            });
            for (int i = 0; i < 16; i++)
            {
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    stopOrInfiltrateHeld = true,
                    useBroadcastRelativeInput = true
                });
            }
            Assert.AreEqual(DribbleStance.BallStopInPlace, carrier.ActiveDribbleStance);

            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                stopOrInfiltrateReleasedThisFrame = true,
                useBroadcastRelativeInput = true
            });
            Assert.AreEqual(SoccerPlayerController.FifaTacticalCommandKind.None, mate.ActiveTacticalCommand,
                "Releasing Q after long BallStopInPlace hold must NOT misfire InfiltrateRun");

            // Wait past flick cooldown
            for (int i = 0; i < 25; i++)
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState { useBroadcastRelativeInput = true });

            // 3) Q short-tap -> InfiltrateRun
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                moveInput = Vector2.right,
                stopOrInfiltratePressedThisFrame = true,
                stopOrInfiltrateHeld = true,
                useBroadcastRelativeInput = true
            });
            carrier.StepDribbleSimulation(0.02f, new DribbleInputState
            {
                moveInput = Vector2.right,
                stopOrInfiltrateReleasedThisFrame = true,
                useBroadcastRelativeInput = true
            });
            Assert.AreEqual(SoccerPlayerController.FifaTacticalCommandKind.InfiltrateRun, mate.ActiveTacticalCommand,
                "Short Q tap must trigger InfiltrateRun on teammate");
        }

        [Test]
        public void EDoubleTapKnockOn_AndCToEExplosiveExitBoost_TriggerCleanly()
        {
            // 1) E×2 double-tap knock-on within 0.28s window
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("DoubleTapE", CreateTestProfile(), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                // Tap 1: press E, then release E
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintPressedThisFrame = true,
                    sprintHeld = true,
                    useBroadcastRelativeInput = true
                });
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintReleasedThisFrame = true,
                    useBroadcastRelativeInput = true
                });

                // Tap 2: press E again within 0.28s -> KnockOnBurst
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintPressedThisFrame = true,
                    sprintHeld = true,
                    useBroadcastRelativeInput = true
                });

                Assert.AreEqual(DribbleStance.KnockOnBurst, carrier.ActiveDribbleStance,
                    "E double-tap within 0.28s should trigger KnockOnBurst");
                Assert.IsNull(ball.CurrentOwner, "E double-tap knock-on should release ball ahead");
                Assert.Greater(ball.EffectiveVelocity.x, carrier.Profile.EffectiveTopSpeed,
                    "Knock-on ball velocity should exceed carrier top speed");
                Assert.IsFalse(ball.CanBeClaimedBy(carrier),
                    "Carrier should have pickup lockout right after E double-tap knock-on");
            }

            // 2) C→E explosive exit boost: hold C >= 0.15s, release C, then press E within 0.20s
            {
                PlayerProfile prof = CreateTestProfile(pace: 88, agility: 88, dribbling: 88, acceleRate: AcceleRateType.Controlled);

                SoccerBall cToEBall = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController cToECarrier = CreateSimPlayer("CToECarrier", prof, cToEBall, Vector3.zero);
                cToEBall.SetOwner(cToECarrier);
                cToECarrier.SnapOwnedBallImmediate();

                SoccerBall baseBall = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController baseCarrier = CreateSimPlayer("BaselineSprint", prof, baseBall, Vector3.zero);
                baseBall.SetOwner(baseCarrier);
                baseCarrier.SnapOwnedBallImmediate();

                // Hold C for 0.20s on cToECarrier while baseCarrier idles
                for (int i = 0; i < 10; i++)
                {
                    cToECarrier.StepDribbleSimulation(0.02f, new DribbleInputState
                    {
                        shieldOrPrecisionHeld = true,
                        useBroadcastRelativeInput = true
                    });
                    baseCarrier.StepDribbleSimulation(0.02f, new DribbleInputState
                    {
                        useBroadcastRelativeInput = true
                    });
                }

                // Release C on cToECarrier
                cToECarrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    shieldOrPrecisionReleasedThisFrame = true,
                    useBroadcastRelativeInput = true
                });
                baseCarrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    useBroadcastRelativeInput = true
                });

                // Both press E + Right for 0.16s (inside 0.40s C→E boost window)
                DribbleStepMetrics cToEMetrics = default;
                DribbleStepMetrics baseMetrics = default;
                for (int i = 0; i < 8; i++)
                {
                    var sprintInput = new DribbleInputState
                    {
                        moveInput = Vector2.right,
                        sprintPressedThisFrame = i == 0,
                        sprintHeld = true,
                        useBroadcastRelativeInput = true
                    };
                    cToEMetrics = cToECarrier.StepDribbleSimulation(0.02f, sprintInput);
                    baseMetrics = baseCarrier.StepDribbleSimulation(0.02f, sprintInput);
                }

                Assert.AreEqual(DribbleStance.Sprint, cToECarrier.ActiveDribbleStance);
                Assert.Greater(cToEMetrics.playerPlanarSpeedMps, baseMetrics.playerPlanarSpeedMps + 0.30f,
                    $"C->E explosive exit ({cToEMetrics.playerPlanarSpeedMps:F2}) should accelerate faster than plain E ({baseMetrics.playerPlanarSpeedMps:F2})");
            }
        }

        [Test]
        public void SameFrameChargeMutualExclusion_AndPendingDrivenShotTimerCancellation_PreventLateShots()
        {
            // 1) Same-frame D+W and D+A mutual exclusion: IsChargingShot and IsChargingPass never simultaneously true
            foreach (bool useLobA in new[] { false, true })
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("MutualExcl", CreateTestProfile(), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shootPressedThisFrame = true,
                    shootHeld = true,
                    throughPressedThisFrame = !useLobA,
                    throughHeld = !useLobA,
                    lobPressedThisFrame = useLobA,
                    lobHeld = useLobA,
                    useBroadcastRelativeInput = true
                });

                Assert.IsFalse(carrier.IsChargingShot && carrier.IsChargingPass,
                    $"Same-frame D+{(useLobA ? "A" : "W")} must keep shot and pass charging mutually exclusive");
                Assert.AreSame(carrier, ball.CurrentOwner);
            }

            // Helper to arm _pendingDrivenShotTimer (D press -> D release) and verify a cancel action prevents OnShotLaunched
            void VerifyPendingDrivenCancelledBy(string label, DribbleInputState cancelInput, bool expectStillOwnedAfterCancel)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer($"DrivenCancel_{label}", CreateTestProfile(stars: 5), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                bool shotLaunched = false;
                ball.OnShotLaunched += _ => shotLaunched = true;

                // Press D
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shootPressedThisFrame = true,
                    shootHeld = true,
                    useBroadcastRelativeInput = true
                });
                // Release D -> arms _pendingDrivenShotTimer = 0.14s
                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shootReleasedThisFrame = true,
                    useBroadcastRelativeInput = true
                });
                Assert.IsFalse(carrier.IsChargingShot);

                // Trigger cancel action inside 0.14s window
                carrier.StepDribbleSimulation(0.02f, cancelInput);

                // Advance 0.30s while stepping loose ball if KnockOn released it
                for (int i = 0; i < 15; i++)
                {
                    carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                    {
                        moveInput = Vector2.right,
                        useBroadcastRelativeInput = true
                    });
                    if (ball.CurrentOwner == null)
                        ball.StepLooseBallPhysics(0.02f, integrateKinematics: true);
                }

                Assert.IsFalse(shotLaunched, $"Pending driven shot must NOT fire late after {label}");
                if (expectStillOwnedAfterCancel)
                    Assert.AreSame(carrier, ball.CurrentOwner, $"Carrier should retain ball after {label}");
            }

            VerifyPendingDrivenCancelledBy("W_ThroughCharge", new DribbleInputState
            {
                moveInput = Vector2.right,
                throughPressedThisFrame = true,
                throughHeld = true,
                useBroadcastRelativeInput = true
            }, expectStillOwnedAfterCancel: false);

            VerifyPendingDrivenCancelledBy("A_LobCharge", new DribbleInputState
            {
                moveInput = Vector2.right,
                lobPressedThisFrame = true,
                lobHeld = true,
                useBroadcastRelativeInput = true
            }, expectStillOwnedAfterCancel: false);

            VerifyPendingDrivenCancelledBy("EC_SuperCancel", new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                shieldOrPrecisionHeld = true,
                useBroadcastRelativeInput = true
            }, expectStillOwnedAfterCancel: true);

            VerifyPendingDrivenCancelledBy("SkillMove_CShift", new DribbleInputState
            {
                moveInput = Vector2.right,
                shieldOrPrecisionHeld = true,
                skillOrKnockShiftPressedThisFrame = true,
                skillOrKnockShiftHeld = true,
                useBroadcastRelativeInput = true
            }, expectStillOwnedAfterCancel: true);

            VerifyPendingDrivenCancelledBy("KnockOn_EShift", new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                skillOrKnockShiftPressedThisFrame = true,
                skillOrKnockShiftHeld = true,
                useBroadcastRelativeInput = true
            }, expectStillOwnedAfterCancel: false);
        }

        [Test]
        public void PickupLockout_CannotBeBypassedByFakeShotOrSkillMove()
        {
            // 1) D+S Fake Shot during ReleaseWithMomentum lockout must not reclaim ball
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("LockFakeShot", CreateTestProfile(), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                ball.ReleaseWithMomentum(carrier, new Vector3(2.0f, 0f, 0f), lockoutSeconds: 0.40f);
                Assert.IsFalse(ball.CanBeClaimedBy(carrier));

                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    shootPressedThisFrame = true,
                    shootHeld = true,
                    passPressedThisFrame = true,
                    passHeld = true,
                    useBroadcastRelativeInput = true
                });

                Assert.IsNull(ball.CurrentOwner, "FakeShot (D+S) must not bypass ReleaseWithMomentum pickup lockout");
                Assert.IsFalse(ball.CanBeClaimedBy(carrier), "Pickup lockout must remain intact after blocked FakeShot");
            }

            // 2) Shift+Dir Skill Move during ReleaseWithMomentum lockout must not reclaim ball
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("LockSkillMove", CreateTestProfile(stars: 5), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                ball.ReleaseWithMomentum(carrier, new Vector3(2.0f, 0f, 0f), lockoutSeconds: 0.40f);
                Assert.IsFalse(ball.CanBeClaimedBy(carrier));

                carrier.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.up,
                    skillOrKnockShiftPressedThisFrame = true,
                    skillOrKnockShiftHeld = true,
                    directionTappedThisFrame = true,
                    useBroadcastRelativeInput = true
                });

                Assert.IsNull(ball.CurrentOwner, "SkillMove (Shift+Dir) must not bypass ReleaseWithMomentum pickup lockout");
                Assert.IsFalse(carrier.IsPerformingSkillMove, "SkillMove should not start while ball is locked out");
                Assert.IsFalse(ball.CanBeClaimedBy(carrier));
            }
        }

        [Test]
        public void SharpTurns90And180_WhileHoldingSprintAndFromShielding_StayControlledWithoutTeleport()
        {
            void AssertTurnControlled(string label, bool holdSprintOnTurn, bool useShield, int preTurnSteps, Vector2 postTurnDir)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer(label, CreateTestProfile(), ball, Vector3.zero);
                if (useShield)
                {
                    SoccerPlayerController opp = CreateSimPlayer($"{label}_Opp", CreateTestProfile(defense: 55), ball, new Vector3(1.6f, 0f, 0f), goalSign: -1);
                    LinkOpponents(carrier, opp);
                }

                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                var preInput = new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintHeld = !useShield,
                    shieldOrPrecisionHeld = useShield,
                    useBroadcastRelativeInput = true
                };
                for (int i = 0; i < preTurnSteps; i++)
                    carrier.StepDribbleSimulation(0.02f, preInput);

                var turnInput = new DribbleInputState
                {
                    moveInput = postTurnDir,
                    sprintHeld = holdSprintOnTurn && !useShield,
                    shieldOrPrecisionHeld = useShield,
                    useBroadcastRelativeInput = true
                };

                Vector3 prevBall = carrier.DribbleBallWorldPosition;
                const float dt = 0.02f;
                for (int i = 0; i < 35; i++)
                {
                    DribbleStepMetrics m = carrier.StepDribbleSimulation(dt, turnInput);
                    Assert.AreSame(carrier, ball.CurrentOwner, $"{label}: lost ball on step {i}");
                    Vector3 curBall = carrier.DribbleBallWorldPosition;
                    float stepMove = Vector3.Distance(prevBall, curBall);
                    float maxAllowed = Mathf.Max(m.ballPlanarSpeedMps, m.playerPlanarSpeedMps) * dt + 0.15f;
                    Assert.LessOrEqual(stepMove, maxAllowed, $"{label}: teleport spike {stepMove:F3}m > {maxAllowed:F3}m at step {i}");
                    prevBall = curBall;
                }

                Vector3 expectedDir = new Vector3(postTurnDir.x, 0f, postTurnDir.y).normalized;
                float align = Vector3.Dot(carrier.PlanarVelocity.normalized, expectedDir);
                Assert.Greater(align, 0.85f, $"{label}: player should align to {expectedDir}, dot={align:F2}");
            }

            // From Sprint while keeping E held (preTurnSteps=20 keeps ball inside foot reach on cut initiation)
            AssertTurnControlled("SprintHeld_90", holdSprintOnTurn: true, useShield: false, preTurnSteps: 20, Vector2.up);
            AssertTurnControlled("SprintHeld_180", holdSprintOnTurn: true, useShield: false, preTurnSteps: 20, Vector2.left);

            // From Shielding (C held near defender)
            AssertTurnControlled("Shield_90", holdSprintOnTurn: false, useShield: true, preTurnSteps: 15, Vector2.up);
            AssertTurnControlled("Shield_180", holdSprintOnTurn: false, useShield: true, preTurnSteps: 15, Vector2.left);
        }

        [Test]
        public void DtSpikesAndNonPositiveDt_AndZeroInitOrNullProfile_NeverProduceNaNs()
        {
            var profiles = new (string name, PlayerProfile profile, float maxExpectedSpeed)[]
            {
                ("Standard", CreateTestProfile(), 9.65f),
                ("ZeroInit", new PlayerProfile(), 9.65f),
                ("NullProfile", null, 7.85f)
            };

            foreach (var (name, prof, maxSpeed) in profiles)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer($"DtEdge_{name}", prof, ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                var moveInput = new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintHeld = true,
                    useBroadcastRelativeInput = true
                };

                // Non-positive and NaN dt should not advance position or produce NaNs
                Vector3 posBefore = carrier.transform.position;
                DribbleStepMetrics m0 = carrier.StepDribbleSimulation(0f, moveInput);
                DribbleStepMetrics mNeg = carrier.StepDribbleSimulation(-0.01f, moveInput);
                DribbleStepMetrics mNaN = carrier.StepDribbleSimulation(float.NaN, moveInput);
                Assert.AreEqual(posBefore, carrier.transform.position, $"{name}: dt<=0/NaN must not move player");
                Assert.IsTrue(float.IsFinite(m0.playerPlanarSpeedMps) && float.IsFinite(mNeg.playerPlanarSpeedMps) && float.IsFinite(mNaN.playerPlanarSpeedMps));

                // dt = 0.25f spike (sub-stepped internally)
                for (int i = 0; i < 6; i++)
                {
                    DribbleStepMetrics mSpike = carrier.StepDribbleSimulation(0.25f, moveInput);
                    AssertVector3Finite(carrier.transform.position, $"{name}.pos@{i}");
                    AssertQuaternionFinite(carrier.transform.rotation, $"{name}.rot@{i}");
                    AssertVector3Finite(carrier.PlanarVelocity, $"{name}.vel@{i}");
                    AssertVector3Finite(carrier.DribbleBallWorldPosition, $"{name}.ball@{i}");
                    Assert.IsTrue(float.IsFinite(mSpike.playerPlanarSpeedMps));
                    Assert.IsTrue(float.IsFinite(mSpike.ballPlanarSpeedMps));
                    Assert.IsTrue(float.IsFinite(mSpike.ballPlayerDistanceMeters));
                    Assert.LessOrEqual(mSpike.playerPlanarSpeedMps, maxSpeed, $"{name}: speed exceeded expected cap");
                }
            }
        }

        [Test]
        public void ResolveDribbleContest_RemainingHardExclusions_PreventSteal()
        {
            var fwdInput = new DribbleInputState { moveInput = Vector2.right, useBroadcastRelativeInput = true };

            // 1) Inactive carrier (!_controlsEnabled)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("InactiveCarrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController def = CreateSimPlayer("Def", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, def);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();
                carrier.SetControlsEnabled(false);

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 10; i++)
                {
                    def.transform.position = carrier.DribbleBallWorldPosition;
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                }
                Assert.AreEqual(0, contestEvents, "Inactive carrier (!_controlsEnabled) must be excluded from contest");
            }

            // 2) Sent-off carrier (IsSentOff)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("SentOffCarrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController def = CreateSimPlayer("Def", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, def);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();
                carrier.ApplyRefereeCard(RefereeCardType.DirectRed, allowSendOff: true);
                Assert.IsTrue(carrier.IsSentOff);

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 10; i++)
                {
                    def.transform.position = carrier.DribbleBallWorldPosition;
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                }
                Assert.AreEqual(0, contestEvents, "Sent-off carrier must be excluded from contest");
            }

            // 3) Sent-off defender (opp.IsSentOff)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController sentOffDef = CreateSimPlayer("SentOffDef", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, sentOffDef);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();
                sentOffDef.ApplyRefereeCard(RefereeCardType.DirectRed, allowSendOff: true);
                Assert.IsTrue(sentOffDef.IsSentOff);

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 10; i++)
                {
                    sentOffDef.transform.position = carrier.DribbleBallWorldPosition;
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                }
                Assert.AreEqual(0, contestEvents, "Sent-off defender must be excluded from contest");
            }

            // 4) Inactive defender GameObject (!activeInHierarchy)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController inactiveGoDef = CreateSimPlayer("InactiveGoDef", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, inactiveGoDef);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();
                inactiveGoDef.gameObject.SetActive(false);

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 10; i++)
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                Assert.AreEqual(0, contestEvents, "Inactive GameObject defender must be excluded from contest");
            }

            // 5) Airborne defender (opp.JumpHeightOffset >= 0.30f)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController airDef = CreateSimPlayer("AirDef", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, airDef);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                airDef.TriggerManualJump();
                for (int i = 0; i < 5; i++)
                    airDef.StepDribbleSimulation(0.02f, new DribbleInputState { useBroadcastRelativeInput = true });
                Assert.GreaterOrEqual(airDef.JumpHeightOffset, 0.30f);

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                airDef.transform.position = carrier.DribbleBallWorldPosition;
                carrier.StepDribbleSimulation(0.02f, fwdInput);
                Assert.AreEqual(0, contestEvents, "Airborne defender (>= 0.30m) must be excluded from contest");
            }

            // 6) Tackling defender (opp._activeTackleTimer > 0f)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController tacklingDef = CreateSimPlayer("TacklingDef", CreateTestProfile(defense: 99), ball, new Vector3(1.8f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, tacklingDef);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                // Trigger slide tackle on off-ball defender (sets _activeTackleTimer = 0.56s)
                tacklingDef.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    lobPressedThisFrame = true,
                    useBroadcastRelativeInput = true
                });

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 10; i++)
                {
                    tacklingDef.transform.position = carrier.DribbleBallWorldPosition;
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                }
                Assert.AreEqual(0, contestEvents, "Actively tackling defender must be excluded from ResolveDribbleContest");
            }

            // 7) Cinematic-locked ball (ball.IsLockedForCinematic)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Carrier", CreateTestProfile(), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController def = CreateSimPlayer("Def", CreateTestProfile(defense: 99), ball, new Vector3(0.6f, 0f, 0f), goalSign: -1);
                LinkOpponents(carrier, def);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();
                ball.IsLockedForCinematic = true;

                int contestEvents = 0;
                carrier.OnDribbleContestResolved += (_, __) => contestEvents++;
                for (int i = 0; i < 10; i++)
                {
                    def.transform.position = carrier.DribbleBallWorldPosition;
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                }
                Assert.AreEqual(0, contestEvents, "Cinematic-locked ball must never trigger dribble contest");
            }
        }

        [Test]
        public void NormalTo180Turn_At100Hz_FiresDiscreteTouchesWithMinimumInterTouchGap_AndNoTeleport()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController carrier = CreateSimPlayer("Turn100Hz", CreateTestProfile(), ball, Vector3.zero);
            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            int eventCountDuringTurn = 0;
            bool recordingEvents = false;
            carrier.OnDribbleTouch += (_, __, ___) =>
            {
                if (recordingEvents)
                    eventCountDuringTurn++;
            };

            const float dt = 0.01f; // 100 Hz
            var fwdInput = new DribbleInputState
            {
                moveInput = Vector2.right,
                useBroadcastRelativeInput = true
            };
            for (int i = 0; i < 40; i++) // 0.40s normal forward dribble
                carrier.StepDribbleSimulation(dt, fwdInput);

            var reverseInput = new DribbleInputState
            {
                moveInput = Vector2.left,
                useBroadcastRelativeInput = true
            };

            recordingEvents = true;
            int touchCount = 0;
            int consecutiveTriggers = 0;
            bool prevStepTouched = false;
            float prevTouchTime = -1f;
            float minInterTouchGap = float.MaxValue;
            Vector3 prevBall = carrier.DribbleBallWorldPosition;

            for (int i = 0; i < 85; i++) // 0.85s @ 100 Hz
            {
                DribbleStepMetrics m = carrier.StepDribbleSimulation(dt, reverseInput);
                Assert.AreSame(carrier, ball.CurrentOwner, $"Lost ball ownership during 100Hz 180-deg turn at step {i}");

                Vector3 curBall = carrier.DribbleBallWorldPosition;
                float stepMove = Vector3.Distance(prevBall, curBall);
                float maxAllowed = Mathf.Max(m.ballPlanarSpeedMps, m.playerPlanarSpeedMps) * dt + 0.15f;
                Assert.LessOrEqual(stepMove, maxAllowed,
                    $"Teleport spike during 100Hz 180-deg turn at step {i}: {stepMove:F3}m > {maxAllowed:F3}m");
                prevBall = curBall;

                if (m.touchTriggeredThisStep)
                {
                    if (prevStepTouched)
                        consecutiveTriggers++;
                    float t = i * dt;
                    if (prevTouchTime >= 0f)
                        minInterTouchGap = Mathf.Min(minInterTouchGap, t - prevTouchTime);
                    prevTouchTime = t;
                    touchCount++;
                }
                prevStepTouched = m.touchTriggeredThisStep;
            }

            Assert.AreEqual(0, consecutiveTriggers, "Dribble touches must never fire on consecutive 100Hz steps");
            Assert.GreaterOrEqual(touchCount, 2, "Expected >= 2 discrete dribble touches during 0.85s 180-deg turn");
            Assert.LessOrEqual(touchCount, 10, $"Expected <= 10 touches over 0.85s at 100Hz, got {touchCount}");
            Assert.AreEqual(touchCount, eventCountDuringTurn, "OnDribbleTouch event count must match touchTriggeredThisStep");
            Assert.GreaterOrEqual(minInterTouchGap, 0.08f - 1e-5f,
                $"Minimum inter-touch gap {minInterTouchGap:F3}s violated >= 0.08s lockout");

            float align = Vector3.Dot(carrier.PlanarVelocity.normalized, Vector3.left);
            Assert.Greater(align, 0.90f, $"Player should align to reversed direction (-X), dot={align:F2}");
        }

        [Test]
        public void FootContactPhysics_BallOnlyAcceleratesOnFootContact_AndDeceleratesWhenSeparated()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController carrier = CreateSimPlayer("FootContactSim", CreateTestProfile(pace: 92, agility: 90, dribbling: 90), ball, Vector3.zero);
            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            var sprintInput = new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                useBroadcastRelativeInput = true
            };

            bool observedFarDecel = false;
            bool observedContactAccel = false;
            float prevBallSpeed = 0f;
            int prevTouches = carrier.TotalFootContactTouches;

            for (int i = 0; i < 80; i++)
            {
                DribbleStepMetrics m = carrier.StepDribbleSimulation(0.02f, sprintInput);
                if (m.ballPlayerDistanceMeters >= 1.00f && !m.touchTriggeredThisStep)
                {
                    Assert.LessOrEqual(m.ballPlanarSpeedMps, prevBallSpeed + 0.001f,
                        $"Ball must strictly decelerate when separated from feet (step {i}, dist={m.ballPlayerDistanceMeters:F2}m)");
                    observedFarDecel = true;
                }
                if (m.touchTriggeredThisStep && carrier.TotalFootContactTouches > prevTouches)
                {
                    Assert.LessOrEqual(carrier.LastFootContactDistance, 0.40f,
                        $"Foot contact must occur within ball+foot contact radius (dist={carrier.LastFootContactDistance:F3}m)");
                    if (m.ballPlanarSpeedMps > prevBallSpeed)
                        observedContactAccel = true;
                    prevTouches = carrier.TotalFootContactTouches;
                }
                prevBallSpeed = m.ballPlanarSpeedMps;
            }

            Assert.IsTrue(observedFarDecel, "Expected ball to travel >= 1.0m ahead and decelerate without foot contact");
            Assert.IsTrue(observedContactAccel, "Expected ball to accelerate strictly on physical foot contact");
            Assert.GreaterOrEqual(carrier.TotalFootContactTouches, 2, "Expected >= 2 physical foot contact touches");
        }

        [Test]
        public void ArrowKeyMindGame_ConsecutiveOppositeCuts_KeepBallTightAndResponsive()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            SoccerPlayerController carrier = CreateSimPlayer("MindGameCarrier", CreateTestProfile(pace: 88, agility: 92, dribbling: 92), ball, Vector3.zero);
            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            const float dt = 0.02f;
            var fwdInput = new DribbleInputState { moveInput = Vector2.right, useBroadcastRelativeInput = true };
            var fakeRightDown = new DribbleInputState { moveInput = new Vector2(0.42f, -0.90f).normalized, useBroadcastRelativeInput = true };
            var cutInLeftUp = new DribbleInputState { moveInput = new Vector2(-0.65f, 0.76f).normalized, useBroadcastRelativeInput = true };

            for (int i = 0; i < 20; i++)
                carrier.StepDribbleSimulation(dt, fwdInput);

            float maxSepDuringCuts = 0f;
            Vector3 prevBall = carrier.DribbleBallWorldPosition;

            void RunCutPhase(DribbleInputState input, int steps, string phaseName)
            {
                for (int i = 0; i < steps; i++)
                {
                    DribbleStepMetrics m = carrier.StepDribbleSimulation(dt, input);
                    Assert.AreSame(carrier, ball.CurrentOwner, $"{phaseName}: lost ownership at step {i}");
                    Vector3 curBall = carrier.DribbleBallWorldPosition;
                    float stepMove = Vector3.Distance(prevBall, curBall);
                    float maxAllowed = Mathf.Max(m.ballPlanarSpeedMps, m.playerPlanarSpeedMps) * dt + 0.15f;
                    Assert.LessOrEqual(stepMove, maxAllowed, $"{phaseName}: teleport spike {stepMove:F3}m > {maxAllowed:F3}m");
                    prevBall = curBall;
                    maxSepDuringCuts = Mathf.Max(maxSepDuringCuts, m.ballPlayerDistanceMeters);
                }
            }

            RunCutPhase(fakeRightDown, 11, "FakeCutRightDown"); // 0.22s
            RunCutPhase(cutInLeftUp, 18, "CutInLeftUp");      // 0.36s

            Vector3 expectedDir = new Vector3(cutInLeftUp.moveInput.x, 0f, cutInLeftUp.moveInput.y).normalized;
            float align = Vector3.Dot(carrier.PlanarVelocity.normalized, expectedDir);
            Assert.Greater(align, 0.85f, $"Player should pivot cleanly onto final cut-in direction, dot={align:F2}");
            Assert.LessOrEqual(maxSepDuringCuts, 0.90f, $"Ball must stay tight underfoot during zig-zag cuts (maxSep={maxSepDuringCuts:F3}m)");
            Assert.GreaterOrEqual(carrier.TotalFootContactTouches, 2, "Expected >= 2 physical foot contact touches across cuts");
        }

        [Test]
        public void Dribble_BallStaysAheadAtMatchedSpeed_AndCollidesWithCarrierAndOtherPlayerBodies()
        {
            // Phase 1: Accelerate from standstill to steady normal dribble — ball stays ahead, >= 0.30m clear, avg ball speed >= 90% player speed
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("SteadyCarrier", CreateTestProfile(pace: 90, agility: 90, dribbling: 90), ball, Vector3.zero);
                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                var fwdInput = new DribbleInputState
                {
                    moveInput = Vector2.right,
                    useBroadcastRelativeInput = true
                };

                float playerSpeedSum = 0f;
                float ballSpeedSum = 0f;
                int steadyCount = 0;

                for (int i = 0; i < 45; i++)
                {
                    DribbleStepMetrics m = carrier.StepDribbleSimulation(0.02f, fwdInput);
                    Assert.AreSame(carrier, ball.CurrentOwner);

                    Vector3 rel = carrier.DribbleBallWorldPosition - carrier.transform.position;
                    float forwardDot = Vector3.Dot(new Vector3(rel.x, 0f, rel.z), Vector3.right);

                    if (i >= 6)
                    {
                        Assert.Greater(forwardDot, 0.12f, $"Ball fell behind carrier at step {i} (forwardDot={forwardDot:F3}m)");
                        Assert.GreaterOrEqual(m.ballPlayerDistanceMeters, 0.30f, $"Ball clipped inside carrier body at step {i} (dist={m.ballPlayerDistanceMeters:F3}m)");
                        Assert.LessOrEqual(m.ballPlayerDistanceMeters, 0.72f, $"Ball separated too far during normal dribble at step {i} (dist={m.ballPlayerDistanceMeters:F3}m)");
                    }
                    if (i >= 20)
                    {
                        playerSpeedSum += m.playerPlanarSpeedMps;
                        ballSpeedSum += m.ballPlanarSpeedMps;
                        steadyCount++;
                    }
                }

                float avgPlayerSpd = playerSpeedSum / steadyCount;
                float avgBallSpd = ballSpeedSum / steadyCount;
                Assert.GreaterOrEqual(avgBallSpd, avgPlayerSpd * 0.90f,
                    $"Steady normal dribble ball speed ({avgBallSpd:F2} m/s) lagged behind player speed ({avgPlayerSpd:F2} m/s)");
            }

            // Phase 2: Dribbled ball collides solidly with a stationary teammate placed directly in front (no clipping/ghosting)
            {
                SoccerBall ball = CreateTestBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                SoccerPlayerController carrier = CreateSimPlayer("Dribbler", CreateTestProfile(pace: 88, agility: 88, dribbling: 88), ball, Vector3.zero, goalSign: 1);
                SoccerPlayerController mate = CreateSimPlayer("StationaryMate", CreateTestProfile(pace: 80, agility: 80, dribbling: 80), ball, new Vector3(1.15f, 0f, 0f), goalSign: 1);
                carrier.teammates.Add(mate);
                mate.teammates.Add(carrier);

                ball.SetOwner(carrier);
                carrier.SnapOwnedBallImmediate();

                var fwdInput = new DribbleInputState
                {
                    moveInput = Vector2.right,
                    useBroadcastRelativeInput = true
                };

                float expectedHitR = mate.BodyCollisionRadius + SoccerBall.BallRadius;
                float minDistToMate = float.MaxValue;
                for (int i = 0; i < 30; i++)
                {
                    carrier.StepDribbleSimulation(0.02f, fwdInput);
                    Vector3 bPos = carrier.DribbleBallWorldPosition;
                    float dMate = Vector2.Distance(
                        new Vector2(bPos.x, bPos.z),
                        new Vector2(mate.transform.position.x, mate.transform.position.z));
                    minDistToMate = Mathf.Min(minDistToMate, dMate);
                }

                Assert.GreaterOrEqual(minDistToMate, expectedHitR - 0.04f,
                    $"Dribbled ball clipped inside other player's body capsule (minDistToMate={minDistToMate:F3}m < hitR={expectedHitR:F3}m)");
            }
        }
    }
}
