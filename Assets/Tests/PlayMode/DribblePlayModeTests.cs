using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Soccer3D.Core;
using Soccer3D.Data;
using Soccer3D.Effects;
using Soccer3D.Gameplay;
using Soccer3D.UI;
using Soccer3D.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Soccer3D.Tests.PlayMode
{
    [TestFixture]
    public class DribblePlayModeTests
    {
        private readonly List<GameObject> _disabledExternalRoots = new List<GameObject>();
        private Scene _originalScene;
        private Scene _testScene;
        private int _sceneCounter;

        private static bool ShouldPreserveExternalRoot(GameObject root)
        {
            if (root == null) return true;
            string name = root.name;
            return name.IndexOf("tests runner", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("TestRunner", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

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

        [UnitySetUp]
        public IEnumerator UnitySetUp()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            _disabledExternalRoots.Clear();

            _originalScene = SceneManager.GetActiveScene();
            int sceneCount = SceneManager.sceneCount;
            for (int s = 0; s < sceneCount; s++)
            {
                Scene loaded = SceneManager.GetSceneAt(s);
                if (!loaded.IsValid() || !loaded.isLoaded) continue;
                foreach (GameObject root in loaded.GetRootGameObjects())
                {
                    if (root != null && root.activeSelf && !ShouldPreserveExternalRoot(root))
                    {
                        root.SetActive(false);
                        _disabledExternalRoots.Add(root);
                    }
                }
            }

            _testScene = SceneManager.CreateScene($"DribblePlayModeIso_{++_sceneCounter}");
            SceneManager.SetActiveScene(_testScene);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            if (_testScene.IsValid() && _testScene.isLoaded)
            {
                foreach (GameObject root in _testScene.GetRootGameObjects())
                {
                    if (root != null)
                        Object.Destroy(root);
                }
                yield return null;

                if (_originalScene.IsValid() && _originalScene.isLoaded)
                    SceneManager.SetActiveScene(_originalScene);

                AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(_testScene);
                if (unloadOp != null)
                {
                    while (!unloadOp.isDone)
                        yield return null;
                }
            }

            for (int i = 0; i < _disabledExternalRoots.Count; i++)
            {
                if (_disabledExternalRoots[i] != null)
                    _disabledExternalRoots[i].SetActive(true);
            }
            _disabledExternalRoots.Clear();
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
                if (txt.gameObject.name == "LeftCursorMeta" || txt.gameObject.name == "LeftCursorMeta_HD") leftMeta = txt;
                else if (txt.gameObject.name == "RightCursorMeta" || txt.gameObject.name == "RightCursorMeta_HD") rightMeta = txt;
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
                Assert.AreEqual("KNOCK-ON", activeMeta.text);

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

            for (int i = 0; i < 6; i++)
                yield return null;

            SoccerBall[] balls = System.Array.FindAll(
                Object.FindObjectsByType<SoccerBall>(),
                b => b.gameObject.scene == _testScene);
            SoccerPlayerController[] outfield = System.Array.FindAll(
                Object.FindObjectsByType<SoccerPlayerController>(),
                p => p.gameObject.scene == _testScene);
            GoalkeeperAI[] keepers = System.Array.FindAll(
                Object.FindObjectsByType<GoalkeeperAI>(),
                k => k.gameObject.scene == _testScene);

            Assert.AreEqual(1, balls.Length, "SoccerMatchManager should spawn 1 SoccerBall");
            Assert.AreEqual(20, outfield.Length, "SoccerMatchManager should spawn 20 outfield players");
            Assert.AreEqual(2, keepers.Length, "SoccerMatchManager should spawn 2 goalkeepers");

            AssertAllTransformsFinite(balls[0].transform);
            for (int i = 0; i < outfield.Length; i++)
                AssertAllTransformsFinite(outfield[i].transform);
            for (int i = 0; i < keepers.Length; i++)
                AssertAllTransformsFinite(keepers[i].transform);

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ComboInputs_CloneShotDownDownDD_AndFireTornadoZDTimesTwo_StillTrigger()
        {
            var camObj = new GameObject("ComboTestCam");
            camObj.tag = "MainCamera";
            camObj.AddComponent<Camera>();

            SoccerBall ball = SpawnBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            PlayerProfile profile = CreateProfile("ComboTester", stars: 5);
            SoccerPlayerController player = SpawnPlayerWithRig("ComboCarrier", profile, ball, Vector3.zero, goalSign: 1);

            ball.SetOwner(player);
            player.SnapOwnedBallImmediate();
            player.SetExternalInput(null); // Live keyboard polling path

            var prevBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            var prevEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            ImpactVfxManager externalVfx = ImpactVfxManager.Instance;
            bool reactivatedExternalVfx = externalVfx != null && !externalVfx.gameObject.activeSelf;
            if (reactivatedExternalVfx)
                externalVfx.gameObject.SetActive(true);

            Keyboard virtualKb = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(virtualKb);
            virtualKb.MakeCurrent();
            yield return null;

            void QueueKeys(params Key[] keys)
            {
                var state = new KeyboardState(keys);
                InputSystem.QueueStateEvent(virtualKb, state);
            }

            try
            {
                // 1) Clone Shot combo: ↓ -> ↓ -> D -> D
                QueueKeys(Key.DownArrow);
                yield return null;
                QueueKeys();
                yield return null;
                QueueKeys(Key.DownArrow);
                yield return null;
                QueueKeys();
                yield return null;
                QueueKeys(Key.D);
                yield return null;
                QueueKeys();
                yield return null;
                QueueKeys(Key.D);
                yield return null;
                QueueKeys();
                yield return null;

                Assert.IsTrue(player.IsPerformingCloneShot,
                    "Clone Shot combo (Down, Down, D, D) should trigger IsPerformingCloneShot");

                // Reset cleanly before Fire Tornado check
                player.ResetStateForKickoff();
                ball.ResetAtPosition(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
                ball.SetOwner(player);
                player.SnapOwnedBallImmediate();
                yield return null;

                // 2) Fire Tornado combo: (Z+D) x 2
                QueueKeys(Key.Z, Key.D);
                yield return null;
                QueueKeys(Key.Z);
                yield return null;
                QueueKeys(Key.Z, Key.D);
                yield return null;
                QueueKeys();
                yield return null;

                Assert.IsTrue(player.IsPerformingFireTornado,
                    "Fire Tornado combo (Z+D x 2) should trigger IsPerformingFireTornado");

                player.ResetStateForKickoff();
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (player != null)
                    player.ResetStateForKickoff();
                if (reactivatedExternalVfx && externalVfx != null)
                {
                    externalVfx.StopAllCoroutines();
                    externalVfx.gameObject.SetActive(false);
                }
                if (virtualKb != null && virtualKb.added)
                    InputSystem.RemoveDevice(virtualKb);
                InputSystem.settings.backgroundBehavior = prevBackgroundBehavior;
                InputSystem.settings.editorInputBehaviorInPlayMode = prevEditorInputBehavior;
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
            }
        }

        [UnityTest]
        public IEnumerator VisualRig_StationarySettledBall_DoesNotHoldPermanentPreTouchWindup()
        {
            PlayerProfile profile = CreateProfile("StationaryRigTester", stars: 5);

            var idleGo = new GameObject("IdleReferenceRig");
            idleGo.transform.position = Vector3.zero;
            PlayerVisualRig idleRig = idleGo.AddComponent<PlayerVisualRig>();
            idleRig.BuildFromProfile(profile, isGoalkeeper: false);

            var settledGo = new GameObject("SettledBallRig");
            settledGo.transform.position = Vector3.zero;
            PlayerVisualRig settledRig = settledGo.AddComponent<PlayerVisualRig>();
            settledRig.BuildFromProfile(profile, isGoalkeeper: false);

            yield return null;

            // Both stationary with settled ball (ballPlanarVelocity = 0), but settledRig has high touchCycle01 = 0.98
            var zeroCycleCtx = new DribbleVisualContext
            {
                ownsBall = true,
                ballWorldPosition = new Vector3(0f, SoccerBall.BallRadius, 0.55f),
                ballPlanarVelocity = Vector3.zero,
                ballPlayerPlanarDistance = 0.55f,
                stance = DribbleStance.Normal,
                lastTouchKind = DribbleTouchKind.OutsidePush,
                preferredFoot = PreferredFoot.Right,
                preferredRightTouchFoot = true,
                touchCycle01 = 0f,
                pressure01 = 0f,
                localMoveDirection = Vector3.zero,
                activeSkillMove = SkillMoveType.None,
                skillMoveProgress01 = 0f
            };
            var settledHighCycleCtx = zeroCycleCtx;
            settledHighCycleCtx.touchCycle01 = 0.98f;

            for (int i = 0; i < 20; i++)
            {
                ((IDribbleVisualReceiver)idleRig).SyncDribbleVisualContext(in zeroCycleCtx);
                ((IDribbleVisualReceiver)settledRig).SyncDribbleVisualContext(in settledHighCycleCtx);
                idleRig.UpdateProceduralAnimation(Vector3.zero, false, 0.02f);
                settledRig.UpdateProceduralAnimation(Vector3.zero, false, 0.02f);
            }

            float settledFootDiff = Vector3.Distance(
                idleRig.GetFootWorldPosition(PreferredFoot.Right),
                settledRig.GetFootWorldPosition(PreferredFoot.Right));
            Assert.Less(settledFootDiff, 0.01f,
                $"Stationary rig with settled ball must not hold pre-touch leg windup (diff={settledFootDiff:F4}m)");

            // Contrast: when ball IS rolling (ballPlanarVelocity = 3 m/s), touchCycle01 = 0.98 produces visible windup
            var rollingHighCycleCtx = settledHighCycleCtx;
            rollingHighCycleCtx.ballPlanarVelocity = new Vector3(0f, 0f, 3.0f);
            for (int i = 0; i < 10; i++)
            {
                ((IDribbleVisualReceiver)idleRig).SyncDribbleVisualContext(in zeroCycleCtx);
                ((IDribbleVisualReceiver)settledRig).SyncDribbleVisualContext(in rollingHighCycleCtx);
                idleRig.UpdateProceduralAnimation(Vector3.zero, false, 0.02f);
                settledRig.UpdateProceduralAnimation(Vector3.zero, false, 0.02f);
            }

            float rollingFootDiff = Vector3.Distance(
                idleRig.GetFootWorldPosition(PreferredFoot.Right),
                settledRig.GetFootWorldPosition(PreferredFoot.Right));
            Assert.Greater(rollingFootDiff, 0.015f,
                $"Rolling ball at touchCycle01=0.98 should bias pre-contact windup (diff={rollingFootDiff:F4}m)");

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator VisualRig_SprintWalkCycleContinuity_DtSpikeSafety_AndBallStopPreferredFootDifferentiation()
        {
            var camObj = new GameObject("SprintRigTestCam");
            camObj.tag = "MainCamera";
            camObj.AddComponent<Camera>();

            // 1) WalkCycle continuity under Sprint (E) dribble touches
            SoccerBall ball = SpawnBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            PlayerProfile sprintProf = CreateProfile("SprintRigTester", stars: 5);
            SoccerPlayerController player = SpawnPlayerWithRig("SprintCarrier", sprintProf, ball, Vector3.zero, goalSign: 1);
            PlayerVisualRig rig = player.visualRig;

            ball.SetOwner(player);
            player.SnapOwnedBallImmediate();

            int sprintTouches = 0;
            player.OnDribbleTouch += (_, __, ___) => sprintTouches++;

            player.SetExternalInput(new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                useBroadcastRelativeInput = true
            });

            float prevCycle = rig.WalkCycle;
            int advancedFrames = 0;
            for (int i = 0; i < 35; i++)
            {
                yield return null;
                Assert.IsTrue(float.IsFinite(rig.WalkCycle), "Sprint WalkCycle must stay finite");
                float delta = rig.WalkCycle - prevCycle;
                if (delta > 0.001f)
                    advancedFrames++;
                Assert.Less(Mathf.Abs(delta), 1.5f,
                    $"Unexpected WalkCycle jump during sprint touch on frame {i}: delta={delta}");
                prevCycle = rig.WalkCycle;
                AssertAllTransformsFinite(player.transform);
            }

            Assert.GreaterOrEqual(sprintTouches, 1, "Expected >= 1 dribble touch during PlayMode sprint dribble");
            Assert.GreaterOrEqual(advancedFrames, 12, "WalkCycle should advance smoothly during sprint");

            // 2) dt spike / non-positive dt / NaN safety on PlayerVisualRig.UpdateProceduralAnimation
            rig.UpdateProceduralAnimation(new Vector3(7.5f, 0f, 0f), true, 0.25f);
            rig.UpdateProceduralAnimation(new Vector3(3.0f, 0f, 0f), false, 0f);
            rig.UpdateProceduralAnimation(new Vector3(3.0f, 0f, 0f), false, -0.01f);
            rig.UpdateProceduralAnimation(new Vector3(3.0f, 0f, 0f), false, float.NaN);
            rig.UpdateProceduralAnimation(new Vector3(float.NaN, 0f, 0f), false, 0.02f);
            Assert.IsTrue(float.IsFinite(rig.WalkCycle), "WalkCycle must remain finite after dt edge cases");
            AssertAllTransformsFinite(rig.transform);

            // 3) SetBallStopPose preferred foot (Left vs Right) differentiation
            PlayerProfile rightPrefProf = CreateProfile("RightFootStop", stars: 4);
            rightPrefProf.preferredFoot = PreferredFoot.Right;
            var rightStopGo = new GameObject("RightStopRig");
            rightStopGo.transform.position = Vector3.zero;
            PlayerVisualRig rightStopRig = rightStopGo.AddComponent<PlayerVisualRig>();
            rightStopRig.BuildFromProfile(rightPrefProf, isGoalkeeper: false);

            PlayerProfile leftPrefProf = CreateProfile("LeftFootStop", stars: 4);
            leftPrefProf.preferredFoot = PreferredFoot.Left;
            var leftStopGo = new GameObject("LeftStopRig");
            leftStopGo.transform.position = Vector3.zero;
            PlayerVisualRig leftStopRig = leftStopGo.AddComponent<PlayerVisualRig>();
            leftStopRig.BuildFromProfile(leftPrefProf, isGoalkeeper: false);

            yield return null;

            var rightCtx = new DribbleVisualContext
            {
                ownsBall = true,
                ballWorldPosition = new Vector3(0f, SoccerBall.BallRadius, 0.45f),
                ballPlanarVelocity = Vector3.zero,
                ballPlayerPlanarDistance = 0.45f,
                stance = DribbleStance.BallStopInPlace,
                lastTouchKind = DribbleTouchKind.SoleRoll,
                preferredFoot = PreferredFoot.Right,
                preferredRightTouchFoot = true,
                touchCycle01 = 0f,
                pressure01 = 0f,
                localMoveDirection = Vector3.zero,
                activeSkillMove = SkillMoveType.None,
                skillMoveProgress01 = 0f
            };
            var leftCtx = rightCtx;
            leftCtx.preferredFoot = PreferredFoot.Left;
            leftCtx.preferredRightTouchFoot = false;

            rightStopRig.SetBallStopPose(true);
            leftStopRig.SetBallStopPose(true);
            for (int i = 0; i < 15; i++)
            {
                ((IDribbleVisualReceiver)rightStopRig).SyncDribbleVisualContext(in rightCtx);
                ((IDribbleVisualReceiver)leftStopRig).SyncDribbleVisualContext(in leftCtx);
                rightStopRig.UpdateProceduralAnimation(Vector3.zero, false, 0.02f);
                leftStopRig.UpdateProceduralAnimation(Vector3.zero, false, 0.02f);
            }

            float rightFootDiff = Vector3.Distance(
                rightStopRig.GetFootWorldPosition(PreferredFoot.Right),
                leftStopRig.GetFootWorldPosition(PreferredFoot.Right));
            float leftFootDiff = Vector3.Distance(
                rightStopRig.GetFootWorldPosition(PreferredFoot.Left),
                leftStopRig.GetFootWorldPosition(PreferredFoot.Left));

            Assert.Greater(rightFootDiff, 0.04f,
                $"Right-footed vs Left-footed SetBallStopPose should differentiate right foot pose (diff={rightFootDiff:F4}m)");
            Assert.Greater(leftFootDiff, 0.04f,
                $"Right-footed vs Left-footed SetBallStopPose should differentiate left foot pose (diff={leftFootDiff:F4}m)");

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator FootContactPhysics_LiveVisualRigFootTipTouchesBallWithinContactRadius()
        {
            var camObj = new GameObject("PlayModeFootContactCam");
            camObj.tag = "MainCamera";
            camObj.AddComponent<Camera>();

            SoccerBall ball = SpawnBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            PlayerProfile profile = CreateProfile("FootContactTester", stars: 4);
            SoccerPlayerController player = SpawnPlayerWithRig("BlueFootTester", profile, ball, Vector3.zero, goalSign: 1);

            ball.SetOwner(player);
            player.SnapOwnedBallImmediate();

            int touchEvents = 0;
            float maxContactDist = 0f;
            player.OnDribbleTouch += (_, __, ___) =>
            {
                touchEvents++;
                maxContactDist = Mathf.Max(maxContactDist, player.LastFootContactDistance);
            };

            // Run normal dribble then sprint dribble in live Play Mode
            player.SetExternalInput(new DribbleInputState
            {
                moveInput = Vector2.right,
                useBroadcastRelativeInput = true
            });
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                AssertAllTransformsFinite(player.transform);
            }

            player.SetExternalInput(new DribbleInputState
            {
                moveInput = Vector2.right,
                sprintHeld = true,
                useBroadcastRelativeInput = true
            });
            for (int i = 0; i < 45; i++)
            {
                yield return null;
                AssertAllTransformsFinite(player.transform);
            }

            Assert.GreaterOrEqual(touchEvents, 2, "Expected >= 2 real 3D foot-ball contact touches in Play Mode");
            Assert.GreaterOrEqual(player.TotalFootContactTouches, 2, "TotalFootContactTouches should increment per physical contact");
            Assert.LessOrEqual(maxContactDist, 0.42f, $"3D foot tip must physically reach within contact radius of ball (max={maxContactDist:F3}m)");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LiveVisualRig_ArrowKeyZigzagCuts_NeverStallOrLeaveBallDeadBehind()
        {
            var camObj = new GameObject("PlayModeZigzagCam");
            camObj.tag = "MainCamera";
            camObj.AddComponent<Camera>();

            SoccerBall ball = SpawnBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            PlayerProfile profile = CreateProfile("ZigzagTester", stars: 4);
            profile.WithDribbleProfile(90, 90, 86, 4, AcceleRateType.Explosive);
            SoccerPlayerController player = SpawnPlayerWithRig("BlueZigzagTester", profile, ball, Vector3.zero, goalSign: 1);

            yield return null;

            ball.SetOwner(player);
            player.SnapOwnedBallImmediate();

            Vector2[] dirs =
            {
                new Vector2(1f, 0f),
                new Vector2(0.7f, -0.7f).normalized,
                new Vector2(-0.7f, 0.7f).normalized,
                new Vector2(0.7f, 0.7f).normalized
            };
            int[] counts = { 20, 18, 22, 20 };

            const float dt = 1f / 60f;
            float maxDistDuringCuts = 0f;
            float distSum = 0f;
            int totalSteps = 0;
            Vector3 prevBall = player.DribbleBallWorldPosition;

            for (int seg = 0; seg < dirs.Length; seg++)
            {
                var input = new DribbleInputState
                {
                    moveInput = dirs[seg],
                    useBroadcastRelativeInput = true
                };
                for (int i = 0; i < counts[seg]; i++)
                {
                    DribbleStepMetrics m = player.StepDribbleSimulation(dt, input);
                    Assert.AreSame(player, ball.CurrentOwner, $"Lost ownership at seg={seg}, step={i}");
                    AssertAllTransformsFinite(player.transform);
                    AssertAllTransformsFinite(ball.transform);

                    Vector3 curBall = player.DribbleBallWorldPosition;
                    float stepMove = Vector3.Distance(prevBall, curBall);
                    float maxAllowed = Mathf.Max(m.ballPlanarSpeedMps, m.playerPlanarSpeedMps) * dt + 0.15f;
                    Assert.LessOrEqual(stepMove, maxAllowed, $"Teleport spike at seg={seg}, step={i}: {stepMove:F3}m > {maxAllowed:F3}m");
                    prevBall = curBall;

                    maxDistDuringCuts = Mathf.Max(maxDistDuringCuts, m.ballPlayerDistanceMeters);
                    distSum += m.ballPlayerDistanceMeters;
                    totalSteps++;
                }
            }

            float avgDist = distSum / Mathf.Max(1, totalSteps);
            Vector3 expectedFinalDir = new Vector3(dirs[3].x, 0f, dirs[3].y).normalized;
            float finalSpeed = player.PlanarVelocity.magnitude;
            float align = finalSpeed > 0.01f ? Vector3.Dot(player.PlanarVelocity / finalSpeed, expectedFinalDir) : 0f;

            Assert.LessOrEqual(maxDistDuringCuts, 0.90f, $"Ball drifted too far during arrow-key zigzag cuts (max={maxDistDuringCuts:F3}m)");
            Assert.LessOrEqual(avgDist, 0.58f, $"Average ball-player separation exceeded FC Online inner ring (avg={avgDist:F3}m)");
            Assert.GreaterOrEqual(player.TotalFootContactTouches, 4, $"Expected >= 4 physical foot contacts across zigzag cuts, got {player.TotalFootContactTouches}");
            Assert.LessOrEqual(player.LastFootContactDistance, 0.40f, $"Foot contact radius exceeded 0.40m (dist={player.LastFootContactDistance:F3}m)");
            Assert.Greater(align, 0.80f, $"Player should align with final cut direction without stalling, dot={align:F2}");
            Assert.GreaterOrEqual(finalSpeed, 3.5f, $"Player stalled during cuts (finalSpeed={finalSpeed:F2} m/s)");

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LivePlayMode_LooseShotAndDribbledBall_CollideWithPlayerBodyWithoutTunneling()
        {
            var camObj = new GameObject("PlayModeCollisionCam");
            camObj.tag = "MainCamera";
            camObj.AddComponent<Camera>();

            SoccerBall ball = SpawnBall(new Vector3(0.46f, SoccerBall.BallRadius, 0f));
            PlayerProfile atkProf = CreateProfile("ColAttacker", stars: 4);
            PlayerProfile defProf = CreateProfile("ColDefender", stars: 3);
            SoccerPlayerController carrier = SpawnPlayerWithRig("BlueColAttacker", atkProf, ball, Vector3.zero, goalSign: 1);
            SoccerPlayerController defender = SpawnPlayerWithRig("RedColDefender", defProf, ball, new Vector3(15f, 0f, 0f), goalSign: -1);

            yield return null;

            // (1) Dribble straight with live VisualRig: verify ball stays ahead at matched speed and >= 0.30m clear of carrier body
            ball.SetOwner(carrier);
            carrier.SnapOwnedBallImmediate();

            float playerSpdSum = 0f;
            float ballSpdSum = 0f;
            int steadyFrames = 0;
            var fwdInput = new DribbleInputState { moveInput = Vector2.right, useBroadcastRelativeInput = true };

            for (int i = 0; i < 45; i++)
            {
                DribbleStepMetrics m = carrier.StepDribbleSimulation(1f / 60f, fwdInput);
                if (i >= 6)
                {
                    Vector3 rel = carrier.DribbleBallWorldPosition - carrier.transform.position;
                    float fwdDot = Vector3.Dot(new Vector3(rel.x, 0f, rel.z), Vector3.right);
                    Assert.Greater(fwdDot, 0.10f, $"Live dribble ball fell behind carrier at step {i} (fwdDot={fwdDot:F3}m)");
                    Assert.GreaterOrEqual(m.ballPlayerDistanceMeters, 0.30f, $"Live dribble ball clipped inside carrier at step {i} (dist={m.ballPlayerDistanceMeters:F3}m)");
                }
                if (i >= 20)
                {
                    playerSpdSum += m.playerPlanarSpeedMps;
                    ballSpdSum += m.ballPlanarSpeedMps;
                    steadyFrames++;
                }
            }
            Assert.GreaterOrEqual(ballSpdSum / steadyFrames, (playerSpdSum / steadyFrames) * 0.90f,
                "Live normal dribble ball speed must stay matched with player speed");

            // (2) Fire a 28 m/s loose shot directly through the defender — swept capsule collision must stop tunneling and rebound it
            defender.transform.position = new Vector3(6.0f, 0f, 0f);
            ball.ResetAtPosition(new Vector3(3.5f, SoccerBall.BallRadius + 0.30f, 0f));
            var meta = new ShotMetadata
            {
                shooter = carrier,
                shotType = ShotType.Normal,
                initialSpeedMps = 28f,
                targetTeamGoal = 1
            };
            ball.LaunchShot(meta, new Vector3(28f, 1.4f, 0f), Vector3.zero, 0f, Vector3.zero);

            float maxShotX = float.MinValue;
            for (int i = 0; i < 20; i++)
            {
                ball.StepLooseBallPhysics(0.02f, integrateKinematics: true);
                maxShotX = Mathf.Max(maxShotX, ball.transform.position.x);
                AssertAllTransformsFinite(ball.transform);
            }

            Assert.GreaterOrEqual(ball.TotalPlayerBodyCollisions, 1, "28 m/s shot must collide with live defender body");
            Assert.LessOrEqual(maxShotX, 6.0f, $"Fast shot tunneled behind live defender (maxShotX={maxShotX:F3}m)");
            Assert.Less(ball.EffectiveVelocity.x, 0f, $"Shot should rebound (-X) off defender, got vx={ball.EffectiveVelocity.x:F2}");

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
