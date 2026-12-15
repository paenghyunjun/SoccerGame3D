using System.Collections.Generic;
using NUnit.Framework;
using Soccer3D.Data;
using Soccer3D.Gameplay;
using UnityEngine;

namespace Soccer3D.Tests.EditMode
{
    [TestFixture]
    public class SoccerBallPhysicsTests
    {
        private readonly List<GameObject> _createdObjects = new List<GameObject>();

        private SoccerBall CreateTestBall(Vector3? initialPos = null)
        {
            var go = new GameObject("TestSoccerBall");
            _createdObjects.Add(go);
            SoccerBall ball = go.AddComponent<SoccerBall>();
            ball.EnsurePhysicsComponents();
            ball.ResetAtPosition(initialPos ?? new Vector3(0f, SoccerBall.BallRadius, 0f));
            return ball;
        }

        private SoccerPlayerController CreateStubPlayer(string name, int teamSign = 1)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            var controller = go.AddComponent<SoccerPlayerController>();
            controller.attackingGoalSign = teamSign;
            return controller;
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
        public void StepLooseBallPhysics_NearGrassRollingDrag_IsDtInvariant()
        {
            SoccerBall ballCoarse = CreateTestBall();
            SoccerBall ballFine = CreateTestBall();

            Vector3 v0 = new Vector3(10f, 0f, 0f);
            ballCoarse.ReleaseWithMomentum(null, v0, 0f);
            ballFine.ReleaseWithMomentum(null, v0, 0f);

            // 10 x 0.02s = 0.20s vs 20 x 0.01s = 0.20s (travelDist < 2m <= 26m, pure 0.40 s^-1 drag)
            for (int i = 0; i < 10; i++)
                ballCoarse.StepLooseBallPhysics(0.02f, integrateKinematics: true);
            for (int i = 0; i < 20; i++)
                ballFine.StepLooseBallPhysics(0.01f, integrateKinematics: true);

            float expectedSpeed = v0.x * Mathf.Exp(-ballCoarse.GrassRollingDragCoeff * 0.20f);
            Assert.AreEqual(0.40f, ballCoarse.GrassRollingDragCoeff, 0.0001f);
            Assert.AreEqual(expectedSpeed, ballCoarse.EffectiveVelocity.x, 0.01f);
            Assert.AreEqual(ballCoarse.EffectiveVelocity.x, ballFine.EffectiveVelocity.x, 0.002f,
                "Near grass rolling drag should be dt-invariant between 50Hz and 100Hz");
            Assert.AreEqual(ballCoarse.transform.position.x, ballFine.transform.position.x, 0.02f);
        }

        [Test]
        public void StepLooseBallPhysics_FarGrassRollingDragBeyond28m_IsStrongerAndDtInvariant()
        {
            SoccerBall ballCoarse = CreateTestBall(new Vector3(0f, SoccerBall.BallRadius, 0f));
            SoccerBall ballFine = CreateTestBall(new Vector3(0f, SoccerBall.BallRadius, 0f));

            // Keep speed <= 1.5 m/s so only FarGrassRollingDragCoeff (0.86 s^-1) applies without extra high-speed air decel
            Vector3 v0 = new Vector3(1.4f, 0f, 0f);
            ballCoarse.ReleaseWithMomentum(null, v0, 0f);
            ballFine.ReleaseWithMomentum(null, v0, 0f);

            // Offset ball > 28m from _lastKickOrigin (0, r, 0) while preserving release velocity
            Vector3 farPos = new Vector3(32f, SoccerBall.BallRadius, 0f);
            ballCoarse.transform.position = farPos;
            ballCoarse.Rb.position = farPos;
            ballFine.transform.position = farPos;
            ballFine.Rb.position = farPos;

            for (int i = 0; i < 10; i++)
                ballCoarse.StepLooseBallPhysics(0.02f, integrateKinematics: true);
            for (int i = 0; i < 20; i++)
                ballFine.StepLooseBallPhysics(0.01f, integrateKinematics: true);

            float expectedFarSpeed = v0.x * Mathf.Exp(-ballCoarse.FarGrassRollingDragCoeff * 0.20f);
            float expectedNearSpeed = v0.x * Mathf.Exp(-ballCoarse.GrassRollingDragCoeff * 0.20f);

            Assert.AreEqual(0.86f, ballCoarse.FarGrassRollingDragCoeff, 0.0001f);
            Assert.AreEqual(expectedFarSpeed, ballCoarse.EffectiveVelocity.x, 0.005f);
            Assert.Less(ballCoarse.EffectiveVelocity.x, expectedNearSpeed - 0.05f,
                "Far grass drag (>28m) should decelerate noticeably faster than near grass drag");
            Assert.AreEqual(ballCoarse.EffectiveVelocity.x, ballFine.EffectiveVelocity.x, 0.002f,
                "Far grass rolling drag should be dt-invariant between 50Hz and 100Hz");
        }

        [Test]
        public void StepLooseBallPhysics_AndSyncDribbleState_SyncRollingAngularVelocityAndVisualRotation()
        {
            SoccerBall ball = CreateTestBall();
            Vector3 v0 = new Vector3(6.0f, 0f, 0f);
            ball.ReleaseWithMomentum(null, v0, 0f);

            Quaternion initialRot = ball.transform.rotation;
            ball.StepLooseBallPhysics(0.02f, integrateKinematics: true);

            Vector3 planarVel = new Vector3(ball.EffectiveVelocity.x, 0f, ball.EffectiveVelocity.z);
            Vector3 expectedOmega = Vector3.Cross(Vector3.up, planarVel) / SoccerBall.BallRadius;

            Assert.AreEqual(expectedOmega.x, ball.Rb.angularVelocity.x, 0.05f);
            Assert.AreEqual(expectedOmega.y, ball.Rb.angularVelocity.y, 0.05f);
            Assert.AreEqual(expectedOmega.z, ball.Rb.angularVelocity.z, 0.05f);
            Assert.Greater(Quaternion.Angle(initialRot, ball.transform.rotation), 5f,
                "Loose rolling step should rotate visual transform");

            // Also verify SyncDribbleState rotation sync
            SoccerBall dribbleBall = CreateTestBall();
            Quaternion dribbleStartRot = dribbleBall.transform.rotation;
            dribbleBall.SyncDribbleState(new Vector3(1f, SoccerBall.BallRadius, 0f), new Vector3(5f, 0f, 0f), 0f, 0.02f);
            Assert.Greater(Quaternion.Angle(dribbleStartRot, dribbleBall.transform.rotation), 5f,
                "SyncDribbleState should rotate ball visually when moving");
            Assert.AreEqual(new Vector3(5f, 0f, 0f), dribbleBall.Rb != null ? dribbleBall.SimulatedDribbleVelocity : Vector3.zero);
        }

        [Test]
        public void StepLooseBallPhysics_GroundBounce_DecaysWithGroundRestitution()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0f, SoccerBall.BallRadius + 2.0f, 0f));
            ball.ReleaseWithMomentum(null, Vector3.zero, 0f);

            float dt = 0.005f;
            var bouncePeakHeights = new List<float>();
            float currentPeak = 0f;
            float prevVy = 0f;
            bool wasDescending = false;

            for (int i = 0; i < 600; i++) // 3.0s
            {
                ball.StepLooseBallPhysics(dt, integrateKinematics: true);
                float h = ball.HeightAboveGround;
                float vy = ball.EffectiveVelocity.y;

                if (vy > 0f && prevVy <= 0f && i > 5)
                {
                    // Just bounced off ground
                    wasDescending = false;
                    currentPeak = h;
                }
                else if (vy <= 0f && prevVy > 0f && !wasDescending)
                {
                    // Reached apex of bounce
                    wasDescending = true;
                    bouncePeakHeights.Add(h);
                }

                if (h > currentPeak) currentPeak = h;
                prevVy = vy;
            }

            Assert.GreaterOrEqual(bouncePeakHeights.Count, 2, "Ball dropped from 2m should bounce at least twice");
            float expectedFirstBounceRatio = ball.GroundRestitution * ball.GroundRestitution; // ~0.3136
            float actualRatio = bouncePeakHeights[0] / 2.0f;
            Assert.That(actualRatio, Is.InRange(expectedFirstBounceRatio * 0.75f, expectedFirstBounceRatio * 1.15f),
                $"First bounce peak ratio {actualRatio:F3} should reflect GroundRestitution^2 ({expectedFirstBounceRatio:F3})");
            Assert.Less(bouncePeakHeights[1], bouncePeakHeights[0], "Subsequent bounce peak must decay");
            Assert.GreaterOrEqual(ball.transform.position.y, SoccerBall.BallRadius - 0.0001f);
        }

        [Test]
        public void ReleaseWithMomentum_PreservesVelocityAndEnforcesPickupLockout()
        {
            SoccerBall ball = CreateTestBall();
            SoccerPlayerController owner = CreateStubPlayer("Carrier", teamSign: 1);
            SoccerPlayerController defender = CreateStubPlayer("Defender", teamSign: -1);

            ball.SetOwner(owner);
            Assert.AreSame(owner, ball.CurrentOwner);
            Assert.IsTrue(ball.Rb.isKinematic);

            Vector3 releaseVel = new Vector3(7.5f, 0f, -2.5f);
            ball.ReleaseWithMomentum(owner, releaseVel, lockoutSeconds: 0.30f);

            Assert.IsNull(ball.CurrentOwner);
            Assert.IsFalse(ball.Rb.isKinematic);
            Assert.AreEqual(releaseVel.x, ball.EffectiveVelocity.x, 0.001f);
            Assert.AreEqual(releaseVel.y, ball.EffectiveVelocity.y, 0.001f);
            Assert.AreEqual(releaseVel.z, ball.EffectiveVelocity.z, 0.001f);
            Assert.AreEqual(releaseVel, ball.Rb.linearVelocity);

            // Owner is locked out, opponent is not
            Assert.IsFalse(ball.CanBeClaimedBy(owner), "Previous owner must be locked out immediately after release");
            Assert.IsTrue(ball.CanBeClaimedBy(defender), "Other player should be able to claim loose ball");

            // Advance time past 0.30s lockout
            for (int i = 0; i < 20; i++)
                ball.StepLooseBallPhysics(0.02f, integrateKinematics: true);

            Assert.IsTrue(ball.CanBeClaimedBy(owner), "Lockout must expire after lockoutSeconds elapse");
        }

        [Test]
        public void MagnusCurveAndGroundSettlement_TrackLaunchAndLanding()
        {
            SoccerBall ball = CreateTestBall(new Vector3(0f, SoccerBall.BallRadius + 0.05f, 0f));
            SoccerPlayerController shooter = CreateStubPlayer("Shooter", teamSign: 1);

            var meta = new ShotMetadata
            {
                shooter = shooter,
                shotType = ShotType.FinesseCurve,
                initialSpeedMps = 18f,
                targetTeamGoal = 1
            };

            Vector3 launchVel = new Vector3(16f, 4.5f, 0f);
            Vector3 magnusAccel = new Vector3(0f, 0f, 9.0f);
            ball.LaunchShot(meta, launchVel, magnusAccel, curveDuration: 0.50f, spinAngularVel: new Vector3(0f, 18f, 0f));

            Assert.IsFalse(ball.HasSettledOnGroundAfterLastKick);
            Assert.AreEqual(magnusAccel, ball.ActiveCurveAcceleration);
            Assert.AreEqual(0.50f, ball.RemainingCurveTime, 0.001f);

            // Step through curve duration (0.50s)
            for (int i = 0; i < 25; i++)
                ball.StepLooseBallPhysics(0.02f, integrateKinematics: true);

            Assert.Greater(ball.transform.position.z, 0.5f, "Magnus acceleration should curve ball laterally (+Z)");
            Assert.Greater(ball.EffectiveVelocity.z, 2.5f, "Lateral velocity should accumulate during curve");
            Assert.AreEqual(0f, ball.RemainingCurveTime, 0.001f);
            Assert.AreEqual(Vector3.zero, ball.ActiveCurveAcceleration);

            // Continue stepping until ball lands and settles on ground
            for (int i = 0; i < 250; i++)
            {
                ball.StepLooseBallPhysics(0.02f, integrateKinematics: true);
                if (ball.HasSettledOnGroundAfterLastKick)
                    break;
            }

            Assert.IsTrue(ball.HasSettledOnGroundAfterLastKick,
                "Ball should mark HasSettledOnGroundAfterLastKick = true after landing and settling");
        }

        [Test]
        public void FifaLaw9_OutOfPlayLatchAndPitchBoundsClamp_WorkForTouchlineGoallineAndGoalMouth()
        {
            // 1. Touchline crossing + ad-board clamp
            SoccerBall sidelineBall = CreateTestBall(new Vector3(0f, SoccerBall.BallRadius, ShotCalculator.PitchHalfWidth - 0.10f));
            sidelineBall.ReleaseWithMomentum(null, new Vector3(0f, 0f, 15f), 0f);

            for (int i = 0; i < 20; i++)
                sidelineBall.StepLooseBallPhysics(0.02f, integrateKinematics: true);

            Assert.IsTrue(sidelineBall.HasCrossedOutOfPlayLine, "Crossing touchline should latch HasCrossedOutOfPlayLine");
            Assert.GreaterOrEqual(sidelineBall.LastOutOfPlayCrossingPos.z, ShotCalculator.PitchHalfWidth + SoccerBall.BallRadius - 0.001f);
            Assert.LessOrEqual(Mathf.Abs(sidelineBall.transform.position.z), ShotCalculator.PitchHalfWidth + 2.65f + 0.001f,
                "Ball must remain clamped inside touchline ad-boards");

            sidelineBall.ClearOutOfPlayLatch();
            Assert.IsFalse(sidelineBall.HasCrossedOutOfPlayLine);
            Assert.AreEqual(Vector3.zero, sidelineBall.LastOutOfPlayCrossingPos);

            // 2. Goalline crossing OUTSIDE goal mouth
            SoccerBall cornerBall = CreateTestBall(new Vector3(
                ShotCalculator.PitchHalfLength - 0.10f,
                SoccerBall.BallRadius,
                ShotCalculator.GoalHalfWidth + 2.5f));
            cornerBall.ReleaseWithMomentum(null, new Vector3(15f, 0f, 0f), 0f);

            for (int i = 0; i < 20; i++)
                cornerBall.StepLooseBallPhysics(0.02f, integrateKinematics: true);

            Assert.IsTrue(cornerBall.HasCrossedOutOfPlayLine, "Crossing goalline outside posts should latch out-of-play");
            Assert.GreaterOrEqual(cornerBall.LastOutOfPlayCrossingPos.x, ShotCalculator.PitchHalfLength + SoccerBall.BallRadius - 0.001f);
            Assert.LessOrEqual(Mathf.Abs(cornerBall.transform.position.x), ShotCalculator.PitchHalfLength + 3.15f + 0.001f,
                "Ball must remain clamped inside endline ad-boards");

            // 3. Goalline crossing INSIDE goal mouth should NOT latch out-of-play
            SoccerBall goalBall = CreateTestBall(new Vector3(
                ShotCalculator.PitchHalfLength - 0.10f,
                SoccerBall.BallRadius,
                0f));
            goalBall.ReleaseWithMomentum(null, new Vector3(15f, 0f, 0f), 0f);

            for (int i = 0; i < 5; i++)
                goalBall.StepLooseBallPhysics(0.02f, integrateKinematics: true);

            Assert.IsFalse(goalBall.HasCrossedOutOfPlayLine,
                "Ball entering goal mouth should NOT trigger out-of-play latch");
        }

        [Test]
        public void NaNInfinityAndNonPositiveDt_AreHandledSafelyWithoutCorruptingState()
        {
            SoccerBall ball = CreateTestBall(new Vector3(3f, SoccerBall.BallRadius, -2f));
            ball.ReleaseWithMomentum(null, new Vector3(4f, 0f, 1f), 0f);

            Vector3 posBefore = ball.transform.position;
            Vector3 velBefore = ball.EffectiveVelocity;

            ball.StepLooseBallPhysics(0f, integrateKinematics: true);
            ball.StepLooseBallPhysics(-0.05f, integrateKinematics: true);
            ball.StepLooseBallPhysics(float.NaN, integrateKinematics: true);
            ball.StepLooseBallPhysics(float.PositiveInfinity, integrateKinematics: true);

            Assert.AreEqual(posBefore, ball.transform.position);
            Assert.AreEqual(velBefore, ball.EffectiveVelocity);

            ball.SyncDribbleState(new Vector3(float.NaN, 0f, 0f), new Vector3(1f, 0f, 0f), float.NaN, -1f);
            Assert.AreEqual(posBefore, ball.transform.position);

            ball.ReleaseWithMomentum(null, new Vector3(float.PositiveInfinity, float.NaN, 0f), 0.25f);
            Assert.IsTrue(float.IsFinite(ball.EffectiveVelocity.x) && float.IsFinite(ball.EffectiveVelocity.y) && float.IsFinite(ball.EffectiveVelocity.z));
            Assert.AreEqual(Vector3.zero, ball.EffectiveVelocity);

            // Corrupt transform position and ensure StepLooseBallPhysics recovers safely
            ball.transform.position = new Vector3(float.NaN, float.PositiveInfinity, float.NegativeInfinity);
            ball.StepLooseBallPhysics(0.02f, integrateKinematics: true);
            Assert.IsTrue(float.IsFinite(ball.transform.position.x)
                       && float.IsFinite(ball.transform.position.y)
                       && float.IsFinite(ball.transform.position.z));
        }
    }
}
