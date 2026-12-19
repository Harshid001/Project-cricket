using System;
using UnityEngine;
using CricketArena.Core;

namespace CricketGame.Gameplay.Fielding
{
    /// <summary>States of the lightweight, NavMesh-free fielder state machine.</summary>
    public enum FielderState
    {
        Ready,
        WalkIn,
        Intercept,
        CatchAttempt,
        BoundarySave,
        PickupAndThrow
    }

    /// <summary>
    /// One procedural fielder. <see cref="FieldingManager"/> assigns the slot and flags
    /// responsibility; this actor only performs movement and catch/throw mechanics. It makes
    /// no cricket-rule decisions: <see cref="Caught"/>, <see cref="Drop"/>, <see cref="Threw"/>
    /// and <see cref="BoundaryCrossed"/> are translated into dismissals/runs by the match
    /// coordinator. Movement is transform based (no NavMesh, no Animator controllers); the
    /// optional <see cref="pose"/> reference only receives a 0..1 locomotion speed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FielderActor : MonoBehaviour
    {
        /// <summary>Default release speed used by <see cref="ThrowTo"/> when none is supplied.</summary>
        public const float DefaultThrowSpeed = 24f;

        /// <summary>
        /// The runner the field side is trying to throw out (set by the match coordinator).
        /// When set, <see cref="DefaultThrowTarget"/> aims at the stump end where this runner
        /// is actually standing instead of the nearer end — a throw at the wrong end can
        /// never complete a run out even if it arrives on time.
        /// </summary>
        public Transform vulnerableRunner;

        private const float WindupDuration = 0.25f;
        private const float InterceptTimeout = 5f;
        private const float CatchChaseTimeout = 4f;

        [Header("Identity")]
        public string RoleName = "Fielder";

        [Tooltip("Optional procedural pose layer. Receives SetLocomotion(0..1); may be null.")]
        public CricketProceduralPlayer pose;

        [Tooltip("Ball attachment socket. Auto-found from a descendant named 'RightHand' when left empty.")]
        public Transform RightHandSocket;

        [Header("Catching")]
        public float catchRadius = 0.9f;
        [Range(0f, 1f)] public float catchSkill = 0.85f;
        public float pickupRadius = 1f;

        [Header("Movement")]
        public float runSpeed = 7f;
        public float walkSpeed = 2.6f;
        public float interceptEngageRadius = 1.2f;

        [Header("Keeper")]
        public float keeperLateralRange = 1.5f;
        public float keeperLateralSpeed = 4.5f;

        [Header("Throwing")]
        public float throwSpeed = DefaultThrowSpeed;

        private Vector3 slotPosition;
        private Vector3 fieldCenter;
        private float groundY;
        private float stateTime;

        private Vector3 interceptPoint;
        private bool hasIntercept;
        private Vector3 boundaryPoint;
        private bool hasBoundarySave;
        private bool boundaryCrossedFired;

        private Vector3 throwTarget;
        private float activeThrowSpeed = DefaultThrowSpeed;
        private bool hasThrowTarget;
        private float windupTimer;

        private CricketBallActor heldBall;
        private bool catchRolled;

        public FielderState State { get; private set; } = FielderState.Ready;
        public bool IsKeeper { get; private set; }
        public bool HasBall => heldBall != null;
        public Vector3 SlotPosition => slotPosition;
        public Vector3 InterceptPoint => interceptPoint;

        public Vector3 LastThrowOrigin { get; private set; }
        public Vector3 LastThrowTarget { get; private set; }
        public float LastThrowSpeed { get; private set; }

        /// <summary>Ball was caught cleanly (before touching the ground since the hit).</summary>
        public event Action<FielderActor> Caught;
        /// <summary>Ball was gettable but the catch roll failed; it was deflected away.</summary>
        public event Action<FielderActor> Drop;
        /// <summary>Ball was released toward a stump end.</summary>
        public event Action<FielderActor> Threw;
        /// <summary>While chasing a boundary save, the ball crossed the boundary rope.</summary>
        public event Action<FielderActor> BoundaryCrossed;

        private void Awake()
        {
            groundY = transform.position.y;
            if (pose == null) pose = GetComponent<CricketProceduralPlayer>();
            if (RightHandSocket == null) RightHandSocket = FindRightHandSocket();
        }

        // ------------------------------------------------------------------ setup API

        /// <summary>Place the fielder at a fielding slot. Outfielders walk in; the keeper snaps.</summary>
        public void AssignSlot(Vector3 position, string roleName)
        {
            slotPosition = position;
            groundY = position.y;
            if (!string.IsNullOrEmpty(roleName)) RoleName = roleName;

            if (IsKeeper)
            {
                transform.position = new Vector3(slotPosition.x, groundY, slotPosition.z);
                Enter(FielderState.Ready);
                return;
            }

            Enter(FielderState.WalkIn);
        }

        /// <summary>Turn this actor into the wicketkeeper (keeper-specific idle tracking and collection).</summary>
        public void ConfigureAsKeeper()
        {
            IsKeeper = true;
            if (string.IsNullOrEmpty(RoleName) || RoleName == "Fielder") RoleName = "Wicketkeeper";
            transform.position = new Vector3(slotPosition.x, groundY, slotPosition.z);
            Enter(FielderState.Ready);
        }

        /// <summary>World-space centre the boundary rope is measured from (set by FieldingManager).</summary>
        public void SetFieldCenter(Vector3 center) => fieldCenter = center;

        /// <summary>Snap back to the assigned slot and go Ready (used by ResetPositions).</summary>
        public void ResetToSlot()
        {
            ClearAssignment();
            boundaryCrossedFired = false;
            catchRolled = false;
            hasThrowTarget = false;
            windupTimer = 0f;
            ReleaseBall();
            transform.position = new Vector3(slotPosition.x, groundY, slotPosition.z);
            ApplyLocomotion(0f);
            Enter(FielderState.Ready);
        }

        /// <summary>Reset for a new delivery: drop assignments, release the ball, return to slot/Ready.</summary>
        public void PrepareForDelivery()
        {
            ClearAssignment();
            boundaryCrossedFired = false;
            catchRolled = false;
            hasThrowTarget = false;
            windupTimer = 0f;
            ReleaseBall();

            if (IsKeeper || FlatDistance(transform.position, slotPosition) <= 0.2f)
            {
                transform.position = new Vector3(slotPosition.x, groundY, slotPosition.z);
                ApplyLocomotion(0f);
                Enter(FielderState.Ready);
            }
            else
            {
                Enter(FielderState.WalkIn);
            }
        }

        /// <summary>Detach any held ball without changing its physics state (the ball owner resets it).</summary>
        public void ReleaseBall()
        {
            if (heldBall == null) return;
            CricketBallActor ball = heldBall;
            heldBall = null;
            ball.transform.SetParent(null, true);
        }

        // ------------------------------------------------------------------ manager flags

        /// <summary>Flag that this fielder is responsible for the given intercept point.</summary>
        public void FlagIntercept(Vector3 point)
        {
            interceptPoint = point;
            hasIntercept = true;
        }

        /// <summary>Flag a boundary save toward the rope nearest to this fielder.</summary>
        public void FlagBoundarySave()
        {
            Vector3 fromCenter = transform.position - fieldCenter;
            fromCenter.y = 0f;
            if (fromCenter.sqrMagnitude < 0.01f) fromCenter = Vector3.forward;
            FlagBoundarySave(fieldCenter + fromCenter.normalized * CricketDimensions.BoundaryRadius);
        }

        /// <summary>Flag a boundary save toward a specific point on the rope.</summary>
        public void FlagBoundarySave(Vector3 point)
        {
            boundaryPoint = point;
            boundaryPoint.y = 0f;
            hasBoundarySave = true;
            boundaryCrossedFired = false;
        }

        /// <summary>Forget any intercept/boundary responsibility (called on a new hit or a reset).</summary>
        public void ClearAssignment()
        {
            hasIntercept = false;
            hasBoundarySave = false;
        }

        /// <summary>
        /// Set the stump end this fielder should throw at. Works whether the ball is already
        /// held (starts the 0.25 s windup) or still on the ground (goes to collect it).
        /// The default <paramref name="speed"/> matches <see cref="DefaultThrowSpeed"/>.
        /// </summary>
        public void ThrowTo(Vector3 targetPosition, float speed = DefaultThrowSpeed)
        {
            throwTarget = targetPosition;
            activeThrowSpeed = Mathf.Max(1f, speed);
            hasThrowTarget = true;
            Enter(FielderState.PickupAndThrow);
        }

        // ------------------------------------------------------------------ state machine

        /// <summary>
        /// Advance the fielder. Called once per frame by <see cref="FieldingManager.Tick"/>.
        /// <paramref name="teammates"/> is reserved for separation logic; the prototype does not
        /// need it yet and the parameter may safely be null.
        /// </summary>
        public void Tick(CricketBallActor ball, FielderActor[] teammates)
        {
            stateTime += Time.deltaTime;

            if (IsKeeper)
            {
                if (State == FielderState.PickupAndThrow)
                    TickPickupAndThrow(ball);
                else
                    TickKeeper(ball);
                return;
            }

            switch (State)
            {
                case FielderState.Ready:
                    TickReady(ball);
                    break;
                case FielderState.WalkIn:
                    TickWalkIn();
                    break;
                case FielderState.Intercept:
                    TickIntercept(ball);
                    break;
                case FielderState.CatchAttempt:
                    TickCatchAttempt(ball);
                    break;
                case FielderState.BoundarySave:
                    TickBoundarySave(ball);
                    break;
                case FielderState.PickupAndThrow:
                    TickPickupAndThrow(ball);
                    break;
            }
        }

        private void TickReady(CricketBallActor ball)
        {
            ApplyLocomotion(0f);
            if (hasBoundarySave)
            {
                Enter(FielderState.BoundarySave);
                return;
            }
            if (hasIntercept)
            {
                Enter(FielderState.Intercept);
                return;
            }
            if (ball != null) FaceTowards(ball.transform.position, 3f);
        }

        private void TickWalkIn()
        {
            float distance = FlatDistance(transform.position, slotPosition);
            if (distance <= 0.15f)
            {
                transform.position = new Vector3(slotPosition.x, groundY, slotPosition.z);
                ApplyLocomotion(0f);
                Enter(FielderState.Ready);
                return;
            }

            MoveTowards(slotPosition, walkSpeed);
            ApplyLocomotion(walkSpeed / Mathf.Max(0.01f, runSpeed));
        }

        private void TickIntercept(CricketBallActor ball)
        {
            if (ball == null)
            {
                hasIntercept = false;
                Enter(FielderState.Ready);
                return;
            }
            if (IsBallHeldByOther(ball))
            {
                hasIntercept = false;
                Enter(FielderState.Ready);
                return;
            }

            Vector3 ballPosition = ball.transform.position;
            if (HorizontalDistance(ballPosition, transform.position) <= interceptEngageRadius)
            {
                Enter(FielderState.CatchAttempt);
                return;
            }

            if (ball.HasTouchedGroundSinceHit &&
                HorizontalDistance(ballPosition, transform.position) <= 6f)
            {
                Enter(FielderState.PickupAndThrow);
                return;
            }

            MoveTowards(hasIntercept ? interceptPoint : ballPosition, runSpeed);
            ApplyLocomotion(1f);

            if (stateTime > InterceptTimeout)
            {
                hasIntercept = false;
                Enter(FielderState.Ready);
            }
        }

        private void TickCatchAttempt(CricketBallActor ball)
        {
            if (ball == null)
            {
                Enter(FielderState.Ready);
                return;
            }
            if (IsBallHeldByOther(ball))
            {
                catchRolled = false;
                Enter(FielderState.WalkIn);
                return;
            }
            if (ball.HasTouchedGroundSinceHit)
            {
                catchRolled = false;
                Enter(FielderState.PickupAndThrow);
                return;
            }

            float distance = Vector3.Distance(ball.transform.position, CatchPoint());
            if (distance > catchRadius)
            {
                MoveTowards(ball.transform.position, runSpeed);
                ApplyLocomotion(1f);
                if (distance > 8f && stateTime > 1.5f)
                {
                    catchRolled = false;
                    hasIntercept = false;
                    Enter(FielderState.WalkIn);
                }
                return;
            }

            ApplyLocomotion(0f);
            if (catchRolled) return;
            catchRolled = true;

            if (UnityEngine.Random.value <= Mathf.Clamp01(catchSkill))
                CatchBall(ball);
            else
                DropBall(ball);
        }

        private void TickBoundarySave(CricketBallActor ball)
        {
            if (ball == null)
            {
                hasBoundarySave = false;
                Enter(FielderState.WalkIn);
                return;
            }
            if (IsBallHeldByOther(ball))
            {
                hasBoundarySave = false;
                Enter(FielderState.Ready);
                return;
            }

            Vector3 ballPosition = ball.transform.position;
            if (HorizontalDistance(ballPosition, fieldCenter) >= CricketDimensions.BoundaryRadius)
            {
                if (!boundaryCrossedFired)
                {
                    boundaryCrossedFired = true;
                    hasBoundarySave = false;
                    BoundaryCrossed?.Invoke(this);
                }
                Enter(FielderState.WalkIn);
                return;
            }

            if (FlatDistance(transform.position, boundaryPoint) > 0.4f)
            {
                MoveTowards(boundaryPoint, runSpeed);
                ApplyLocomotion(1f);
            }
            else
            {
                ApplyLocomotion(0f);
            }

            if (ball.HasTouchedGroundSinceHit &&
                HorizontalDistance(ballPosition, transform.position) <= 6f)
            {
                hasBoundarySave = false;
                Enter(FielderState.PickupAndThrow);
                return;
            }

            if (!ball.HasTouchedGroundSinceHit &&
                HorizontalDistance(ballPosition, transform.position) <= catchRadius + 0.3f)
            {
                hasBoundarySave = false;
                Enter(FielderState.CatchAttempt);
            }
        }

        private void TickPickupAndThrow(CricketBallActor ball)
        {
            if (heldBall == null)
            {
                if (ball == null)
                {
                    Enter(FielderState.Ready);
                    return;
                }
                if (IsBallHeldByOther(ball))
                {
                    Enter(FielderState.WalkIn);
                    return;
                }

                Vector3 ballPosition = ball.transform.position;
                if (HorizontalDistance(ballPosition, transform.position) > pickupRadius ||
                    ballPosition.y > 3f)
                {
                    MoveTowards(ballPosition, runSpeed);
                    ApplyLocomotion(1f);
                    if (stateTime > 6f) Enter(FielderState.WalkIn);
                    return;
                }

                AttachBall(ball);
            }

            ApplyLocomotion(0f);
            windupTimer += Time.deltaTime;
            if (windupTimer < WindupDuration) return;
            ThrowHeldBall();
        }

        // ------------------------------------------------------------------ keeper

        private void TickKeeper(CricketBallActor ball)
        {
            Vector3 anchor = new Vector3(slotPosition.x, groundY, slotPosition.z);
            float desiredX = anchor.x;
            if (ball != null && (ball.IsDelivered || ball.HasBeenHit))
                desiredX = Mathf.Clamp(ball.transform.position.x,
                    anchor.x - keeperLateralRange, anchor.x + keeperLateralRange);

            Vector3 position = transform.position;
            bool moving = Mathf.Abs(position.x - desiredX) > 0.02f;
            position.x = Mathf.MoveTowards(position.x, desiredX, keeperLateralSpeed * Time.deltaTime);
            position.z = anchor.z;
            position.y = groundY;
            transform.position = position;
            ApplyLocomotion(moving ? 0.35f : 0f);

            if (ball != null) FaceTowards(ball.transform.position, 4f);

            if (heldBall != null || catchRolled || ball == null) return;
            if (!ball.IsDelivered) return;
            if (IsBallHeldByOther(ball)) return;
            if (Vector3.Distance(ball.transform.position, CatchPoint()) > catchRadius + 0.25f) return;

            catchRolled = true;
            if (UnityEngine.Random.value <= Mathf.Clamp01(catchSkill))
            {
                AttachBall(ball);
                Caught?.Invoke(this);
            }
            else
            {
                Drop?.Invoke(this);
            }
        }

        // ------------------------------------------------------------------ ball interaction

        private void CatchBall(CricketBallActor ball)
        {
            AttachBall(ball);
            catchRolled = false;
            Caught?.Invoke(this);
            BeginThrow(DefaultThrowTarget());
        }

        private void DropBall(CricketBallActor ball)
        {
            Rigidbody body = ball.GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic)
            {
                body.linearVelocity = new Vector3(
                    UnityEngine.Random.Range(-2.5f, 2.5f),
                    UnityEngine.Random.Range(1.5f, 3.5f),
                    UnityEngine.Random.Range(-2.5f, 2.5f));
                body.angularVelocity = new Vector3(
                    UnityEngine.Random.Range(-8f, 8f), 0f, UnityEngine.Random.Range(-8f, 8f));
            }

            catchRolled = false;
            Drop?.Invoke(this);
            Enter(FielderState.PickupAndThrow);
        }

        private void BeginThrow(Vector3 target)
        {
            throwTarget = target;
            activeThrowSpeed = Mathf.Max(1f, throwSpeed);
            hasThrowTarget = true;
            windupTimer = 0f;
            Enter(FielderState.PickupAndThrow);
        }

        private void AttachBall(CricketBallActor ball)
        {
            if (ball == null) return;
            if (RightHandSocket == null) RightHandSocket = FindRightHandSocket();

            heldBall = ball;
            Rigidbody body = ball.GetComponent<Rigidbody>();
            if (body != null)
            {
                // Setting velocity on a kinematic body logs a warning and is ignored,
                // so zero it while still dynamic, then switch to kinematic.
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = true;
            }

            bool hasSocket = RightHandSocket != null;
            ball.transform.SetParent(hasSocket ? RightHandSocket : transform, false);
            ball.transform.localPosition = hasSocket ? Vector3.zero : new Vector3(0f, 1.35f, 0f);
            ball.transform.localRotation = Quaternion.identity;
            windupTimer = 0f;
            catchRolled = false;
        }

        private void ThrowHeldBall()
        {
            CricketBallActor ball = heldBall;
            if (ball == null)
            {
                Enter(FielderState.WalkIn);
                return;
            }

            Vector3 origin = ball.transform.position;
            Vector3 target = hasThrowTarget ? throwTarget : DefaultThrowTarget();
            Vector3 aimPoint = target + Vector3.up * 1.5f;
            Vector3 direction = aimPoint - origin;
            if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;

            LastThrowOrigin = origin;
            LastThrowTarget = target;
            LastThrowSpeed = activeThrowSpeed;

            heldBall = null;
            Rigidbody body = ball.GetComponent<Rigidbody>();
            ball.transform.SetParent(null, true);
            if (body != null)
            {
                body.isKinematic = false;
                body.linearVelocity = direction.normalized * activeThrowSpeed;
                body.angularVelocity = new Vector3(14f, 0f, 6f);
            }

            hasThrowTarget = false;
            windupTimer = 0f;
            Threw?.Invoke(this);
            Enter(FielderState.WalkIn);
        }

        /// <summary>
        /// Throw target: the stump end where the <see cref="vulnerableRunner"/> is standing
        /// (or, without one, the nearer end measured from this fielder).
        /// </summary>
        private Vector3 DefaultThrowTarget()
        {
            if (vulnerableRunner != null)
            {
                // A throw that misses its end scores nothing; always aim at the end the
                // vulnerable runner is defending.
                float endSign = vulnerableRunner.position.z >= fieldCenter.z ? 1f : -1f;
                return new Vector3(fieldCenter.x, 0f,
                    fieldCenter.z + endSign * CricketDimensions.HalfPitchLength);
            }

            float nearerSign = transform.position.z >= fieldCenter.z ? 1f : -1f;
            return new Vector3(fieldCenter.x, 0f,
                fieldCenter.z + nearerSign * CricketDimensions.HalfPitchLength);
        }

        // ------------------------------------------------------------------ movement helpers

        private void MoveTowards(Vector3 target, float speed)
        {
            Vector3 position = transform.position;
            Vector3 flatPosition = new Vector3(position.x, groundY, position.z);
            Vector3 flatTarget = new Vector3(target.x, groundY, target.z);
            Vector3 delta = flatTarget - flatPosition;
            float distance = delta.magnitude;
            if (distance < 0.001f) return;

            Vector3 direction = delta / distance;
            position += direction * Mathf.Min(distance, speed * Time.deltaTime);
            position.y = groundY;
            transform.position = position;
            FaceTowards(flatPosition + direction, 10f);
        }

        private void FaceTowards(Vector3 point, float sharpness)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;

            Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target,
                1f - Mathf.Exp(-sharpness * Time.deltaTime));
        }

        private void ApplyLocomotion(float speed01)
        {
            if (pose != null) pose.SetLocomotion(Mathf.Clamp01(speed01));
        }

        private void Enter(FielderState next)
        {
            State = next;
            stateTime = 0f;
            if (next == FielderState.CatchAttempt) catchRolled = false;
        }

        private Vector3 CatchPoint()
        {
            if (RightHandSocket != null) return RightHandSocket.position;
            return transform.position + Vector3.up * 1.35f;
        }

        private bool IsBallHeldByOther(CricketBallActor ball)
        {
            if (ball == null) return false;
            FielderActor holder = ball.GetComponentInParent<FielderActor>();
            return holder != null && holder != this;
        }

        private Transform FindRightHandSocket()
        {
            foreach (Transform candidate in GetComponentsInChildren<Transform>(true))
            {
                if (candidate == transform) continue;
                string candidateName = candidate.name.ToLowerInvariant()
                    .Replace(" ", string.Empty).Replace("_", string.Empty);
                if (candidateName.Contains("righthand")) return candidate;
            }
            return null;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b) => FlatDistance(a, b);
    }
}
