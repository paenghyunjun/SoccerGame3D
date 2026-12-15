using System;
using NUnit.Framework;
using Soccer3D.Data;
using UnityEngine;

namespace Soccer3D.Tests.EditMode
{
    [TestFixture]
    public class PlayerProfileDribbleTests
    {
        private static void AssertProfileFiniteAndValid(PlayerProfile profile, string context)
        {
            Assert.IsNotNull(profile, $"{context}: profile should not be null");

            Assert.IsTrue(float.IsFinite(profile.HeightScale), $"{context}: HeightScale must be finite");
            Assert.IsTrue(profile.HeightScale > 0f, $"{context}: HeightScale must be > 0");

            Assert.IsTrue(float.IsFinite(profile.Bmi), $"{context}: Bmi must be finite");
            Assert.IsTrue(profile.Bmi > 0f, $"{context}: Bmi must be > 0");

            Assert.IsTrue(float.IsFinite(profile.BodyBuildScale), $"{context}: BodyBuildScale must be finite");
            Assert.IsTrue(profile.BodyBuildScale > 0f, $"{context}: BodyBuildScale must be > 0");

            Assert.IsTrue(float.IsFinite(profile.PhysicalNimbleness), $"{context}: PhysicalNimbleness must be finite");
            Assert.IsTrue(profile.PhysicalNimbleness > 0f, $"{context}: PhysicalNimbleness must be > 0");

            Assert.IsTrue(float.IsFinite(profile.EffectiveTopSpeed), $"{context}: EffectiveTopSpeed must be finite");
            Assert.That(profile.EffectiveTopSpeed, Is.InRange(6.80f, 9.60f), $"{context}: EffectiveTopSpeed out of [6.80, 9.60]");

            Assert.IsTrue(float.IsFinite(profile.EffectiveAcceleration), $"{context}: EffectiveAcceleration must be finite");
            Assert.IsTrue(profile.EffectiveAcceleration > 0f, $"{context}: EffectiveAcceleration must be > 0");

            Assert.IsTrue(float.IsFinite(profile.EffectiveTurnSpeed), $"{context}: EffectiveTurnSpeed must be finite");
            Assert.IsTrue(profile.EffectiveTurnSpeed > 0f, $"{context}: EffectiveTurnSpeed must be > 0");

            Assert.IsTrue(float.IsFinite(profile.AerialReachBonus), $"{context}: AerialReachBonus must be finite");
            Assert.IsTrue(float.IsFinite(profile.HeavyShotBonus), $"{context}: HeavyShotBonus must be finite");

            Assert.That(profile.EffectivePace, Is.InRange(30, 99), $"{context}: EffectivePace");
            Assert.That(profile.EffectiveAgility, Is.InRange(30, 99), $"{context}: EffectiveAgility");
            Assert.That(profile.EffectivePhysical, Is.InRange(30, 99), $"{context}: EffectivePhysical");
            Assert.That(profile.EffectiveDefense, Is.InRange(30, 99), $"{context}: EffectiveDefense");
            Assert.That(profile.EffectiveReactions, Is.InRange(30, 99), $"{context}: EffectiveReactions");
            Assert.That(profile.EffectiveSkillMoveStars, Is.InRange(1, 5), $"{context}: EffectiveSkillMoveStars");

            float compression = profile.ComputeDribbleTouchCompressionFactor();
            Assert.IsTrue(float.IsFinite(compression), $"{context}: TouchCompression must be finite");
            Assert.That(compression, Is.InRange(0.78f, 1.00f), $"{context}: TouchCompression out of [0.78, 1.00]");

            float retention90 = profile.ComputeTurnSpeedRetention01(90f, false, false);
            Assert.IsTrue(float.IsFinite(retention90), $"{context}: TurnSpeedRetention01 must be finite");
            Assert.That(retention90, Is.InRange(0.20f, 1.00f), $"{context}: TurnSpeedRetention01 out of [0.20, 1.00]");
        }

        [Test]
        public void ZeroInitializedProfile_HasNoNaNsAndClampsTopSpeed()
        {
            var empty = new PlayerProfile();
            AssertProfileFiniteAndValid(empty, "new PlayerProfile()");

            var negative = new PlayerProfile
            {
                heightCm = -10,
                weightKg = -20,
                pace = -5,
                agility = -1,
                dribbling = 0,
                ballControl = 0,
                balance = 0,
                physical = 0,
                defense = 0,
                reactions = -3,
                skillMoveStars = 0
            };
            AssertProfileFiniteAndValid(negative, "negative/zero fields");

            var extremeLow = new PlayerProfile { pace = 30, weightKg = 130, heightCm = 210, agility = 30, reactions = 30 };
            AssertProfileFiniteAndValid(extremeLow, "extremeLow");

            var extremeHigh = new PlayerProfile { pace = 99, weightKg = 50, heightCm = 160, agility = 99, reactions = 99 };
            AssertProfileFiniteAndValid(extremeHigh, "extremeHigh");
        }

        [Test]
        public void AcceleRateType_ExplosiveVsLengthyVsControlledCurves_MatchSpec()
        {
            var explosive = new PlayerProfile
            {
                hasAcceleRateOverride = true,
                acceleRateOverride = AcceleRateType.Explosive
            };
            var lengthy = new PlayerProfile
            {
                hasAcceleRateOverride = true,
                acceleRateOverride = AcceleRateType.Lengthy
            };
            var controlled = new PlayerProfile
            {
                hasAcceleRateOverride = true,
                acceleRateOverride = AcceleRateType.Controlled
            };

            float[] earlyTimes = { 0.0f, 0.15f, 0.35f, 0.50f };
            foreach (float t in earlyTimes)
            {
                float expMul = explosive.EvaluateAcceleRateMultiplier(t);
                float lenMul = lengthy.EvaluateAcceleRateMultiplier(t);
                float ctrlMul = controlled.EvaluateAcceleRateMultiplier(t);

                Assert.Greater(expMul, lenMul, $"Expected Explosive > Lengthy at early t={t:F2}s");
                Assert.AreEqual(1.00f, ctrlMul, 0.0001f, $"Expected Controlled == 1.0f at t={t:F2}s");
            }

            float[] lateTimes = { 0.95f, 1.05f, 1.20f, 1.35f };
            foreach (float t in lateTimes)
            {
                float expMul = explosive.EvaluateAcceleRateMultiplier(t);
                float lenMul = lengthy.EvaluateAcceleRateMultiplier(t);
                float ctrlMul = controlled.EvaluateAcceleRateMultiplier(t);

                Assert.Greater(lenMul, expMul, $"Expected Lengthy > Explosive at late t={t:F2}s");
                Assert.AreEqual(1.00f, ctrlMul, 0.0001f, $"Expected Controlled == 1.0f at t={t:F2}s");
            }

            // Safety on negative, NaN, and Infinity elapsed times
            float[] edgeTimes = { -1.0f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float t in edgeTimes)
            {
                Assert.IsTrue(float.IsFinite(explosive.EvaluateAcceleRateMultiplier(t)));
                Assert.IsTrue(float.IsFinite(lengthy.EvaluateAcceleRateMultiplier(t)));
                Assert.AreEqual(1.00f, controlled.EvaluateAcceleRateMultiplier(t), 0.0001f);
            }
        }

        [Test]
        public void SkillMoveStars_RequiredStarsCanPerformAndClamping_EnforcedAcross1To5Stars()
        {
            Assert.AreEqual(0, PlayerProfile.GetRequiredSkillStars(SkillMoveType.None));
            Assert.AreEqual(1, PlayerProfile.GetRequiredSkillStars(SkillMoveType.BallRoll));
            Assert.AreEqual(2, PlayerProfile.GetRequiredSkillStars(SkillMoveType.Stepover));
            Assert.AreEqual(2, PlayerProfile.GetRequiredSkillStars(SkillMoveType.BodyFeint));
            Assert.AreEqual(3, PlayerProfile.GetRequiredSkillStars(SkillMoveType.MarseilleRoulette));
            Assert.AreEqual(3, PlayerProfile.GetRequiredSkillStars(SkillMoveType.HeelToHeel));
            Assert.AreEqual(3, PlayerProfile.GetRequiredSkillStars(SkillMoveType.DragBack));
            Assert.AreEqual(4, PlayerProfile.GetRequiredSkillStars(SkillMoveType.LaCroqueta));
            Assert.AreEqual(4, PlayerProfile.GetRequiredSkillStars(SkillMoveType.BerbatovSpin));
            Assert.AreEqual(4, PlayerProfile.GetRequiredSkillStars(SkillMoveType.ScoopTurn));
            Assert.AreEqual(5, PlayerProfile.GetRequiredSkillStars(SkillMoveType.Elastico));

            SkillMoveType[] allMoves = (SkillMoveType[])Enum.GetValues(typeof(SkillMoveType));

            for (int stars = 1; stars <= 5; stars++)
            {
                var p = new PlayerProfile { skillMoveStars = stars };
                Assert.AreEqual(stars, p.EffectiveSkillMoveStars);

                foreach (SkillMoveType move in allMoves)
                {
                    int req = PlayerProfile.GetRequiredSkillStars(move);
                    Assert.AreEqual(stars >= req, p.CanPerformSkillMove(move),
                        $"CanPerformSkillMove mismatch for {move} at {stars} stars");

                    SkillMoveType clamped = PlayerProfile.ClampSkillMoveToStars(move, stars);
                    if (move == SkillMoveType.None)
                    {
                        Assert.AreEqual(SkillMoveType.None, clamped);
                    }
                    else
                    {
                        Assert.AreNotEqual(SkillMoveType.None, clamped,
                            $"Non-None move {move} should clamp to a valid move at {stars} stars");
                        Assert.LessOrEqual(PlayerProfile.GetRequiredSkillStars(clamped), stars,
                            $"Clamped move {clamped} exceeds {stars} stars");
                        if (req <= stars)
                            Assert.AreEqual(move, clamped, $"Eligible move {move} should not downgrade at {stars} stars");
                    }
                }
            }

            Assert.AreEqual(SkillMoveType.None, PlayerProfile.ClampSkillMoveToStars(SkillMoveType.Elastico, 0));
            Assert.AreEqual(SkillMoveType.None, PlayerProfile.ClampSkillMoveToStars(SkillMoveType.None, 5));
        }

        [Test]
        public void TurnSpeedRetentionAndTouchCompression_AreMonotonicAndOrderedByStanceAndStats()
        {
            var nimbleTech = new PlayerProfile
            {
                heightCm = 170,
                weightKg = 66,
                agility = 96,
                balance = 95,
                dribbling = 97,
                ballControl = 97,
                reactions = 95
            };

            var heavyLow = new PlayerProfile
            {
                heightCm = 196,
                weightKg = 92,
                agility = 55,
                balance = 56,
                dribbling = 54,
                ballControl = 54,
                reactions = 54
            };

            // Below 18 deg: 1.0 retention
            Assert.AreEqual(1.0f, nimbleTech.ComputeTurnSpeedRetention01(0f, false, false), 0.0001f);
            Assert.AreEqual(1.0f, nimbleTech.ComputeTurnSpeedRetention01(18f, true, false), 0.0001f);

            // Monotonic decrease as turn angle grows
            float[] angles = { 18f, 45f, 90f, 135f, 180f };
            foreach (bool sprint in new[] { false, true })
            {
                float prev = 1.01f;
                foreach (float angle in angles)
                {
                    float ret = nimbleTech.ComputeTurnSpeedRetention01(angle, sprint, false);
                    Assert.LessOrEqual(ret, prev + 0.0001f, $"Retention increased with angle at {angle} (sprint={sprint})");
                    prev = ret;
                }
            }

            // Stance ordering at 90 deg and 135 deg: Technical > Normal > Sprint
            foreach (float angle in new[] { 90f, 135f })
            {
                float techRet = nimbleTech.ComputeTurnSpeedRetention01(angle, false, true);
                float normRet = nimbleTech.ComputeTurnSpeedRetention01(angle, false, false);
                float sprintRet = nimbleTech.ComputeTurnSpeedRetention01(angle, true, false);
                Assert.Greater(techRet, normRet, $"Expected Technical > Normal at {angle} deg");
                Assert.Greater(normRet, sprintRet, $"Expected Normal > Sprint at {angle} deg");

                Assert.Greater(
                    nimbleTech.ComputeTurnSpeedRetention01(angle, false, false),
                    heavyLow.ComputeTurnSpeedRetention01(angle, false, false),
                    $"Expected nimbleTech > heavyLow turn retention at {angle} deg");
            }

            // Touch compression factor: higher stats => tighter (smaller) factor within [0.78, 1.00]
            float eliteComp = nimbleTech.ComputeDribbleTouchCompressionFactor();
            float lowComp = heavyLow.ComputeDribbleTouchCompressionFactor();
            Assert.That(eliteComp, Is.InRange(0.78f, 1.00f));
            Assert.That(lowComp, Is.InRange(0.78f, 1.00f));
            Assert.Less(eliteComp, lowComp, "Elite dribbler should have tighter touch compression factor than low-stat player");

            // NaN/Infinity angle guard
            Assert.IsTrue(float.IsFinite(nimbleTech.ComputeTurnSpeedRetention01(float.NaN, true, false)));
            Assert.IsTrue(float.IsFinite(nimbleTech.ComputeTurnSpeedRetention01(float.PositiveInfinity, false, true)));
        }

        [Test]
        public void CurrentAndLegendsBestXIOutfieldPresets_AllSatisfySpeedStarsAndNoNaNs()
        {
            PlayerProfile[] currentXI = PlayerProfileGenerator.GetCurrentBestXIOutfield();
            PlayerProfile[] legendsXI = PlayerProfileGenerator.GetLegendsBestXIOutfield();

            Assert.AreEqual(10, currentXI.Length, "Current Best XI outfield should have 10 players");
            Assert.AreEqual(10, legendsXI.Length, "Legends Best XI outfield should have 10 players");

            for (int i = 0; i < currentXI.Length; i++)
            {
                PlayerProfile p = currentXI[i];
                Assert.IsFalse(string.IsNullOrEmpty(p.playerName), $"CurrentXI[{i}] missing playerName");
                Assert.That(p.skillMoveStars, Is.InRange(1, 5), $"CurrentXI[{i}] ({p.playerName}) explicit skillMoveStars must be in [1, 5]");
                AssertProfileFiniteAndValid(p, $"CurrentXI[{i}] {p.playerName}");
            }

            for (int i = 0; i < legendsXI.Length; i++)
            {
                PlayerProfile p = legendsXI[i];
                Assert.IsFalse(string.IsNullOrEmpty(p.playerName), $"LegendsXI[{i}] missing playerName");
                Assert.That(p.skillMoveStars, Is.InRange(1, 5), $"LegendsXI[{i}] ({p.playerName}) explicit skillMoveStars must be in [1, 5]");
                AssertProfileFiniteAndValid(p, $"LegendsXI[{i}] {p.playerName}");
            }

            AssertProfileFiniteAndValid(PlayerProfileGenerator.GetCurrentBestXIGoalkeeper(), "CurrentGK");
            AssertProfileFiniteAndValid(PlayerProfileGenerator.GetLegendsBestXIGoalkeeper(), "LegendsGK");

            for (int i = 0; i < 15; i++)
            {
                AssertProfileFiniteAndValid(PlayerProfileGenerator.GenerateRandom(i % 2 == 0), $"Random[{i}]");
            }
        }
    }
}
