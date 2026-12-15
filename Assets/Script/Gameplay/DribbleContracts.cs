using System;
using Soccer3D.Data;
using UnityEngine;

namespace Soccer3D.Gameplay
{
    public enum DribbleStance
    {
        None = 0,             // Off-ball / not dribbling
        Normal = 1,           // Standard directional dribble
        Sprint = 2,           // E held sprint dribble
        PrecisionFaceUp = 3,  // C held (> 2.2m from defender)
        Shielding = 4,        // C held (<= 2.2m from defender)
        Technical = 5,        // Z + direction held
        BallStopFaceGoal = 6, // Z held without direction
        BallStopInPlace = 7,  // Q held without direction
        KnockOnBurst = 8,     // E+Shift or E double-tap burst
        SkillMove = 9         // Executing SkillMoveType
    }

    public enum DribbleContestOutcome
    {
        None = 0,
        CarrierRetained = 1,
        DefenderStoleClean = 2,
        LooseBallDeflection = 3,
        CarrierBlockedWithShield = 4
    }

    [Serializable]
    public struct DribbleInputState
    {
        public Vector2 moveInput;
        public bool sprintHeld;                         // E
        public bool sprintPressedThisFrame;
        public bool sprintReleasedThisFrame;
        public bool shieldOrPrecisionHeld;              // C
        public bool shieldOrPrecisionReleasedThisFrame;
        public bool shieldOrPrecisionPressedThisFrame;
        public bool technicalOrFinesseHeld;             // Z
        public bool technicalOrFinessePressedThisFrame;
        public bool technicalOrFinesseReleasedThisFrame; // Z release (call teammate short tap)
        public bool stopOrInfiltrateHeld;               // Q
        public bool stopOrInfiltratePressedThisFrame;
        public bool stopOrInfiltrateReleasedThisFrame;  // Q release (infiltrate run tap)
        public bool skillOrKnockShiftHeld;              // Shift
        public bool skillOrKnockShiftPressedThisFrame;
        public bool directionTappedThisFrame;           // Arrow tap for skill moves
        public bool shootPressedThisFrame;              // D
        public bool shootHeld;
        public bool shootReleasedThisFrame;
        public bool passPressedThisFrame;               // S
        public bool passHeld;
        public bool passReleasedThisFrame;
        public bool throughPressedThisFrame;            // W
        public bool throughHeld;
        public bool throughReleasedThisFrame;
        public bool lobPressedThisFrame;                // A
        public bool lobHeld;
        public bool lobReleasedThisFrame;
        public bool useBroadcastRelativeInput;          // true = world XZ, false = player-local
    }

    [Serializable]
    public struct OpponentPressureSnapshot
    {
        public SoccerPlayerController nearestOpponent;
        public float nearestDistanceMeters;      // 999f if none
        public float nearestBallDistanceMeters;  // ball-to-nearest-opponent planar distance
        public float nearestApproachAngleDeg;    // 0 = dead ahead of dribble/forward dir, 180 = behind
        public float nearestLateralSign;         // +1 = opponent is to carrier's right, -1 = left
        public float nearestClosingSpeedMps;     // positive = closing in
        public int opponentsWithinPressRadius;   // <= 4.5m
        public int opponentsWithinContestRadius; // <= 2.2m
        public float pressure01;                 // 0 (open >= 5.5m) .. 1 (tight <= 1.35m)
        public bool isUnderPressure;             // pressure01 >= 0.25f
        public bool isTightContest;              // nearestDistanceMeters <= 2.2f
    }

    [Serializable]
    public struct DribbleVisualContext
    {
        public bool ownsBall;
        public Vector3 ballWorldPosition;
        public Vector3 ballPlanarVelocity;
        public float ballPlayerPlanarDistance;
        public DribbleStance stance;
        public DribbleTouchKind lastTouchKind;
        public PreferredFoot preferredFoot;
        public bool preferredRightTouchFoot;
        public float touchCycle01;               // 0 at touch, 1 before next touch
        public float pressure01;
        public Vector3 localMoveDirection;       // player-local planar movement dir
        public SkillMoveType activeSkillMove;
        public float skillMoveProgress01;
    }

    public interface IDribbleVisualReceiver
    {
        void SyncDribbleVisualContext(in DribbleVisualContext context);
    }

    public struct DribbleStepMetrics
    {
        public DribbleStance stance;
        public float playerPlanarSpeedMps;
        public float ballPlanarSpeedMps;
        public float ballPlayerDistanceMeters;
        public float targetTouchDistanceMeters;
        public float touchPeriodSeconds;
        public float pressure01;
        public bool touchTriggeredThisStep;
        public DribbleTouchKind touchKind;
        public DribbleContestOutcome contestOutcome;
    }
}
