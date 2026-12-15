using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Soccer3D.Core;
using Soccer3D.Data;
using Soccer3D.Gameplay;
using Soccer3D.UI;
using Soccer3D.Visuals;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Soccer3D.Tests.PlayMode
{
    [TestFixture]
    public class DribblePlayModeTests
    {
        private readonly HashSet<GameObject> _preExistingRoots = new HashSet<GameObject>();

        private static PlayerProfile CreateProfile(string name, int stars = 5)
        {
            var p = new PlayerProfile
            {
                playerName = name,
                positionCode = "ST",
                positionLine = PositionLine.Forward,
                jerseyNumber = 10,
                heightCm = 178,
                weightKg = 74,
                preferredFoot = PreferredFoot.Right,
                weakFootStars = 4,
                pace = 90,
                agility = 90,
                finishing = 88,
                shotPower = 86,
                longShots = 84,
                curve = 86,
                acrobatics = 85,
                passing = 86,
                defense = 68,
                physical = 80,
                reactions = 88,
                overall = 90
            };
            p.WithDribbleProfile(92, 92, 88, stars, AcceleRateType.Explosive);
            return p;
        }

        private static SoccerBall SpawnBall(Vector3 pos)
        {
            var go = new GameObject("PlayModeTestBall");
            var ball = go.AddComponent<SoccerBall>();
            ball.EnsurePhysicsComponents();
            ball.ResetAtPosition(pos);
            return ball;
        }

        private static SoccerPlayerController SpawnPlayerWithRig(
            string name,
            PlayerProfile profile,
            SoccerBall ball,
            Vector3 pos,
            int goalSign,
            bool aiControlled = false,
            int seed = 42)
        {
            var go = new GameObject(name);
            go.transform.position = pos;

            var rig = go.AddComponent<PlayerVisualRig>();
            rig.BuildFromProfile(profile, isGoalkeeper: false);

            var controller = go.AddComponent<SoccerPlayerController>();
            controller.InitializeForSimulation(profile, ball, aiControlled, goalSign);
            controller.transform.position = pos;
            controller.SetDeterministicMode(true, seed);
            controller.visualRig = rig;
            return controller;
        }

        private static void AssertAllTransformsFinite(Transform root)
        {
            Assert.IsTrue(float.IsFinite(root.position.x) && float.IsFinite(root.position.y) && float.IsFinite(root.position.z),
                $"Non-finite position on {root.name}: {root.position}");
            Assert.IsTrue(float.IsFinite(root.rotation.x) && float.IsFinite(root.rotation.y)
                          && float.IsFinite(root.rotation.z) && float.IsFinite(root.rotation.w),
                $"Non-finite rotation on {root.name}: {root.rotation}");
            for (int i = 0; i < root.childCount; i++)
                AssertAllTransformsFinite(root.GetChild(i));
        }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            _preExistingRoots.Clear();
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                foreach (GameObject root in activeScene.GetRootGameObjects())
                    _preExistingRoots.Add(root);
            }
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                foreach (GameObject root in activeScene.GetRootGameObjects())
                {
                    if (root != null && !_preExistingRoots.Contains(root))
                        Object.Destroy(root);
                }
            }
            _preExistingRoots.Clear();
        }

        [UnityTest]
        public IEnumerator VisualRigSync_SingleTickAnimationAndDribbleTouchSync_WorkAcrossMovingLowSpeedAndSkillMoves()
        {
            var camObj = new GameObject("PlayModeTestCam");
            camObj.tag = "MainCamera";
            camObj.AddComponent<Camera>();

            SoccerBall ball = SpawnBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            PlayerProfile profile = CreateProfile("RigSyncTester", stars: 5);
            SoccerPlayerController player = SpawnPlayerWithRig("BlueCarrier", profile, ball, Vector3.zero, goalSign: 1);
            PlayerVisualRig rig = player.visualRig;

            ball.SetOwner(player);
            player.SnapOwnedBallImmediate();

            int touchEvents = 0;
            player.OnDribbleTouch += (_, __, ___) => touchEvents++;

            // 1) Moving normal dribble over 30 live PlayMode frames
            player.SetExternalInput(new DribbleInputState
            {
                moveInput = Vector2.right,
                useBroadcastRelativeInput = true
            });

            float prevCycle = rig.WalkCycle;
            int advancedFrames = 0;
            for (int i = 0; i < 30; i++)
            {
                yield return null;
                Assert.IsTrue(float.IsFinite(rig.WalkCycle), "WalkCycle must stay finite");
                float delta = rig.WalkCycle - prevCycle;
                if (delta > 0.001f)
                    advancedFrames++;
                // Single-tick guard: per-frame walk cycle delta should remain bounded
                Assert.Less(Mathf.Abs(delta), 1.5f, $"Unexpected multi-tick jump in WalkCycle on frame {i}: delta={delta}");
                prevCycle = rig.WalkCycle;
                AssertAllTransformsFinite(player.transform);
            }

            Assert.GreaterOrEqual(touchEvents, 1, "Expected OnDribbleTouch during live PlayMode moving dribble");
            Assert.GreaterOrEqual(advancedFrames, 10, "WalkCycle should advance smoothly across moving frames");

            // 2) Low-speed / stationary ball stop (Z without direction)
            player.SetExternalInput(new DribbleInputState
            {
                technicalOrFinesseHeld = true,
                useBroadcastRelativeInput = true
            });
            for (int i = 0; i < 10; i++)
            {
                yield return null;
                Assert.AreEqual(DribbleStance.BallStopFaceGoal, player.ActiveDribbleStance);
                AssertAllTransformsFinite(player.transform);
            }

            // 3) Skill move execution sync (C+Z -> DragBack)
            player.SetExternalInput(new DribbleInputState
            {
                shieldOrPrecisionHeld = true,
                technicalOrFinessePressedThisFrame = true,
                technicalOrFinesseHeld = true,
                useBroadcastRelativeInput = true
            });
            yield return null;
            player.SetExternalInput(new DribbleInputState
            {
                moveInput = Vector2.right,
                useBroadcastRelativeInput = true
            });

            Assert.IsTrue(player.IsPerformingSkillMove, "Player should enter skill move state");
            Assert.IsTrue(rig.IsPerformingAction, "PlayerVisualRig should mirror active skill move action");

            for (int i = 0; i < 10; i++)
            {
                yield return null;
                AssertAllTransformsFinite(player.transform);
            }

            // 4) Direct IDribbleVisualReceiver contract edge safety
            Assert.IsTrue(rig is IDribbleVisualReceiver);
            ((IDribbleVisualReceiver)rig).SyncDribbleVisualContext(new DribbleVisualContext
            {
                ownsBall = true,
                ballWorldPosition = new Vector3(float.NaN, 0.19f, 0f),
                ballPlanarVelocity = new Vector3(float.PositiveInfinity, 0f, 0f),
                ballPlayerPlanarDistance = float.NaN,
                stance = DribbleStance.PrecisionFaceUp,
                lastTouchKind = DribbleTouchKind.SoleRoll,
                preferredFoot = PreferredFoot.Left,
                touchCycle01 = 0.85f,
                pressure01 = 0.6f,
                localMoveDirection = Vector3.forward,
                activeSkillMove = SkillMoveType.None,
                skillMoveProgress01 = 0f
            });
            rig.UpdateProceduralAnimation(Vector3.zero, false, 0.02f);
            AssertAllTransformsFinite(player.transform);

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LivePlayMode_OpponentProximityPressureAndContest_ExecuteWithoutDualOwnershipOrNaNs()
        {
            var camObj = new GameObject("PlayModeTestCam");
            camObj.tag = "MainCamera";
            camObj.AddComponent<Camera>();

            SoccerBall ball = SpawnBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));

            PlayerProfile carrierProf = CreateProfile("WeakCarrier", stars: 3);
            carrierProf.WithDribbleProfile(54, 54, 52, 3, AcceleRateType.Controlled);
            carrierProf.physical = 52;

            PlayerProfile defProf = CreateProfile("StrongDefender", stars: 2);
            defProf.defense = 96;
            defProf.physical = 94;
            defProf.reactions = 94;

            SoccerPlayerController carrier = SpawnPlayerWithRig("Carrier", carrierProf, ball, Vector3.zero, goalSign: 1, seed: 77);
            SoccerPlayerController defender = SpawnPlayerWithRig("Defender", defProf, ball, new Vector3(2.4f, 0f, 0f), goalSign: -1, aiControlled: true, seed: 77);
            carrier.opponents.Add(defender);
            carrier.opponent = defender;
            defender.opponents.Add(carrier);
            defender.opponent = carrier;
            // Keep defender stationary under external input so placement stays deterministic
            defender.isAI = false;
            defender.SetExternalInput(new DribbleInputState { useBroadcastRelativeInput = true });

            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            carrier.SetExternalInput(new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                useBroadcastRelativeInput = true
            });

            // 1) Pressure check at ~2.4m over 5 live frames
            for (int i = 0; i < 5; i++)
            {
                defender.transform.position = carrier.transform.position + new Vector3(2.35f, 0f, 0f);
                yield return null;
            }
            Assert.IsTrue(carrier.CurrentPressureSnapshot.isUnderPressure, "Carrier should detect opponent pressure at 2.35m");
            Assert.GreaterOrEqual(carrier.CurrentPressureSnapshot.pressure01, 0.50f);

            // 2) Contest/steal check when defender steps directly onto ball path
            DribbleContestOutcome resolved = DribbleContestOutcome.None;
            carrier.OnDribbleContestResolved += (outcome, _) =>
            {
                if (outcome == DribbleContestOutcome.DefenderStoleClean || outcome == DribbleContestOutcome.LooseBallDeflection)
                    resolved = outcome;
            };

            for (int i = 0; i < 45 && resolved == DribbleContestOutcome.None; i++)
            {
                defender.transform.position = carrier.DribbleBallWorldPosition + new Vector3(0.30f, -SoccerBall.BallRadius, 0f);
                yield return null;
                AssertAllTransformsFinite(carrier.transform);
                AssertAllTransformsFinite(defender.transform);
                AssertAllTransformsFinite(ball.transform);
            }

            Assert.IsTrue(
                resolved == DribbleContestOutcome.DefenderStoleClean || resolved == DribbleContestOutcome.LooseBallDeflection,
                $"Expected steal or deflection in live PlayMode contest, got {resolved}");
            Assert.AreNotSame(carrier, ball.CurrentOwner, "Carrier should lose ball ownership on steal/deflection");
            if (resolved == DribbleContestOutcome.DefenderStoleClean)
                Assert.AreSame(defender, ball.CurrentOwner);

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SoccerUIManager_FormatDribbleStatusLabelAndCursorNameplates_UpdateSymmetricallyForBothTeams()
        {
            var camObj = new GameObject("PlayModeTestCam");
            camObj.tag = "MainCamera";
            camObj.AddComponent<Camera>();

            var uiObj = new GameObject("SoccerUIManager");
            SoccerUIManager ui = uiObj.AddComponent<SoccerUIManager>();
            ui.Initialize(null, null, null);
            ui.CloseStatWindowAndStart();

            SoccerBall ball = SpawnBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            PlayerProfile blueProf = CreateProfile("BlueStar", stars: 5);
            PlayerProfile redProf = CreateProfile("RedStar", stars: 5);
            SoccerPlayerController leftPlayer = SpawnPlayerWithRig("BlueLeft", blueProf, ball, Vector3.zero, goalSign: 1);
            SoccerPlayerController rightPlayer = SpawnPlayerWithRig("RedRight", redProf, ball, new Vector3(12f, 0f, 0f), goalSign: -1);
            leftPlayer.opponents.Add(rightPlayer);
            leftPlayer.opponent = rightPlayer;
            rightPlayer.opponents.Add(leftPlayer);
            rightPlayer.opponent = leftPlayer;

            UnityEngine.UI.Text leftMeta = null;
            UnityEngine.UI.Text rightMeta = null;
            foreach (UnityEngine.UI.Text txt in ui.GetComponentsInChildren<UnityEngine.UI.Text>(includeInactive: true))
            {
                if (txt.gameObject.name == "LeftCursorMeta") leftMeta = txt;
                else if (txt.gameObject.name == "RightCursorMeta") rightMeta = txt;
            }
            Assert.IsNotNull(leftMeta, "LeftCursorMeta Text not found");
            Assert.IsNotNull(rightMeta, "RightCursorMeta Text not found");

            // Null safety check
            Assert.AreEqual("BALL", SoccerUIManager.FormatDribbleStatusLabel(null));
            ui.UpdateFifaCursorNameplates(null, null, null);

            IEnumerator VerifyStancesFor(SoccerPlayerController active, SoccerPlayerController other, UnityEngine.UI.Text activeMeta)
            {
                other.transform.position = active.transform.position + new Vector3(15f, 0f, 0f);
                ball.SetOwner(active);
                active.SnapOwnedBallImmediate();

                // Normal -> BALL
                active.StepDribbleSimulation(0.02f, new DribbleInputState { moveInput = Vector2.right, useBroadcastRelativeInput = true });
                Assert.AreEqual("BALL", SoccerUIManager.FormatDribbleStatusLabel(active));
                ui.UpdateFifaCursorNameplates(leftPlayer, rightPlayer, ball);
                Assert.AreEqual("BALL", activeMeta.text);

                // Sprint -> SPRINT
                active.StepDribbleSimulation(0.02f, new DribbleInputState { moveInput = Vector2.right, sprintHeld = true, useBroadcastRelativeInput = true });
                Assert.AreEqual("SPRINT", SoccerUIManager.FormatDribbleStatusLabel(active));
                ui.UpdateFifaCursorNameplates(leftPlayer, rightPlayer, ball);
                Assert.AreEqual("SPRINT", activeMeta.text);

                // PrecisionFaceUp -> FACE-UP
                active.StepDribbleSimulation(0.02f, new DribbleInputState { moveInput = Vector2.right, shieldOrPrecisionHeld = true, useBroadcastRelativeInput = true });
                Assert.AreEqual("FACE-UP", SoccerUIManager.FormatDribbleStatusLabel(active));
                ui.UpdateFifaCursorNameplates(leftPlayer, rightPlayer, ball);
                Assert.AreEqual("FACE-UP", activeMeta.text);

                // Shielding -> SHIELD (opponent <= 2.2m)
                other.transform.position = active.transform.position + new Vector3(1.6f, 0f, 0f);
                active.StepDribbleSimulation(0.02f, new DribbleInputState { moveInput = Vector2.right, shieldOrPrecisionHeld = true, useBroadcastRelativeInput = true });
                Assert.AreEqual("SHIELD", SoccerUIManager.FormatDribbleStatusLabel(active));
                ui.UpdateFifaCursorNameplates(leftPlayer, rightPlayer, ball);
                Assert.AreEqual("SHIELD", activeMeta.text);
                other.transform.position = active.transform.position + new Vector3(15f, 0f, 0f);

                // Technical -> TECH
                active.StepDribbleSimulation(0.02f, new DribbleInputState { moveInput = Vector2.right, technicalOrFinesseHeld = true, useBroadcastRelativeInput = true });
                Assert.AreEqual("TECH", SoccerUIManager.FormatDribbleStatusLabel(active));
                ui.UpdateFifaCursorNameplates(leftPlayer, rightPlayer, ball);
                Assert.AreEqual("TECH", activeMeta.text);

                // BallStopFaceGoal -> STOP
                active.StepDribbleSimulation(0.02f, new DribbleInputState { technicalOrFinesseHeld = true, useBroadcastRelativeInput = true });
                Assert.AreEqual("STOP", SoccerUIManager.FormatDribbleStatusLabel(active));
                ui.UpdateFifaCursorNameplates(leftPlayer, rightPlayer, ball);
                Assert.AreEqual("STOP", activeMeta.text);

                // SkillMove -> SKILL · ...
                active.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    shieldOrPrecisionHeld = true,
                    skillOrKnockShiftPressedThisFrame = true,
                    skillOrKnockShiftHeld = true,
                    useBroadcastRelativeInput = true
                });
                string skillLabel = SoccerUIManager.FormatDribbleStatusLabel(active);
                StringAssert.StartsWith("SKILL · ", skillLabel);
                ui.UpdateFifaCursorNameplates(leftPlayer, rightPlayer, ball);
                Assert.AreEqual(skillLabel, activeMeta.text);

                // KnockOnBurst -> KNOCK-ON
                active.StepDribbleSimulation(0.02f, new DribbleInputState
                {
                    moveInput = Vector2.right,
                    sprintHeld = true,
                    skillOrKnockShiftPressedThisFrame = true,
                    skillOrKnockShiftHeld = true,
                    useBroadcastRelativeInput = true
                });
                Assert.AreEqual("KNOCK-ON", SoccerUIManager.FormatDribbleStatusLabel(active));
                ui.UpdateFifaCursorNameplates(leftPlayer, rightPlayer, ball);
                string expectedKnockMeta = ball.CurrentOwner == active ? "KNOCK-ON" : $"OVR {active.Profile.overall}";
                Assert.IsTrue(activeMeta.text == "KNOCK-ON" || activeMeta.text == expectedKnockMeta,
                    $"Unexpected cursor meta during KnockOnBurst: {activeMeta.text}");

                yield return null;
            }

            yield return VerifyStancesFor(leftPlayer, rightPlayer, leftMeta);
            yield return VerifyStancesFor(rightPlayer, leftPlayer, rightMeta);

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SoccerMatchManager_RuntimeBootSmokeCheck_Initializes22PlayersAndBallWithoutErrors()
        {
            var managerObj = new GameObject("TestSoccerMatchManager");
            managerObj.AddComponent<SoccerMatchManager>();

            for (int i = 0; i < 5; i++)
                yield return null;

            SoccerBall ball = Object.FindAnyObjectByType<SoccerBall>();
            SoccerPlayerController[] outfield = Object.FindObjectsByType<SoccerPlayerController>(FindObjectsSortMode.None);
            GoalkeeperAI[] keepers = Object.FindObjectsByType<GoalkeeperAI>(FindObjectsSortMode.None);

            Assert.IsNotNull(ball, "SoccerMatchManager should spawn SoccerBall");
            Assert.AreEqual(20, outfield.Length, "SoccerMatchManager should spawn 20 outfield players");
            Assert.AreEqual(2, keepers.Length, "SoccerMatchManager should spawn 2 goalkeepers");

            AssertAllTransformsFinite(ball.transform);
            for (int i = 0; i < outfield.Length; i++)
                AssertAllTransformsFinite(outfield[i].transform);

            LogAssert.NoUnexpectedReceived();
        }
    }
}
