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
    }
}
