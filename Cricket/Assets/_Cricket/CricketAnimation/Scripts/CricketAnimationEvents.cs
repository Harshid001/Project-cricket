using System;
using CricketGame.Core;
using UnityEngine;

namespace CricketGame.Animation
{
    #region Event data

    /// <summary>Payload carried by animation synchronisation events.</summary>
    public struct AnimationEventPayload
    {
        public AnimationEventKind Kind;
        public GameObject Source;          // object that owns the animation (player / fielder / keeper)
        public Transform TargetTransform;  // e.g. ball, stumps, bat
        public Vector3 WorldPosition;      // contact / release / target position
        public Vector3 WorldVelocity;      // ball velocity at the event
        public float NormalizedTime;       // clip time in [0,1]
        public float AnimatorTime;         // absolute animation time (seconds)
        public object UserData;            // optional caller-supplied data
    }

    /// <summary>Shot-selection data passed to the batting animation controller.</summary>
    public struct ShotAnimationRequest
    {
        public BattingShotAnim Shot;
        public BattingHand Hand;
        public float AimOffsetX;          // [-1,1] + = leg side
        public ShotPowerMode PowerMode;   // from gameplay
        public Vector3 BallPosition;      // incoming ball position at trigger
        public Vector3 BallVelocity;      // incoming ball velocity
        public float TimeToContact;       // estimated seconds until contact
    }

    /// <summary>Bowling delivery request passed to the bowling animation controller.</summary>
    public struct BowlingAnimationRequest
    {
        public BowlingStyleAnim Style;
        public Vector3 RunUpStart;        // run-up mark
        public Vector3 RunUpEnd;          // delivery crease / release area
        public float Duration;            // seconds for the run-up
        public Vector3 ReleasePosition;   // target release point (overridden by animation hand)
        public float TargetStumpZ;      // striker stump position for velocity solving
    }

    /// <summary>Fielding interception request passed to the fielding controller.</summary>
    public struct FieldingAnimationRequest
    {
        public GameObject Fielder;
        public Vector3 InterceptPoint;
        public Vector3 BallPosition;
        public Vector3 BallVelocity;
        public bool IsCatch;              // true = catch attempt, false = pickup
        public bool IsDive;
    }

    #endregion

    #region Reusable event interfaces (decouple gameplay from animation)

    /// <summary>Implement to receive per-frame ball tracking updates.</summary>
    public interface IBallTrackingListener
    {
        void OnBallTracked(Vector3 position, Vector3 velocity, float predictedInterceptTime);
    }

    /// <summary>Implement to be notified when an animation reaches a synchronisation event.</summary>
    public interface IAnimationEventListener
    {
        void OnAnimationEvent(AnimationEventPayload payload);
    }

    /// <summary>Implement to supply the current batting shot request to the animation system.</summary>
    public interface IBattingAnimationSource
    {
        bool TryGetShotRequest(out ShotAnimationRequest request);
    }

    /// <summary>Implement to supply the current bowling request to the animation system.</summary>
    public interface IBowlingAnimationSource
    {
        bool TryGetBowlingRequest(out BowlingAnimationRequest request);
    }

    /// <summary>Implement to supply fielding interception requests.</summary>
    public interface IFieldingAnimationSource
    {
        bool TryGetFieldingRequest(out FieldingAnimationRequest request);
    }

    /// <summary>Generic typed event so gameplay and animation layers stay decoupled.</summary>
    public sealed class AnimationEvent<T>
    {
        public event Action<T> Handler;
        public void Invoke(T value) => Handler?.Invoke(value);
        public void Subscribe(Action<T> callback) => Handler += callback;
        public void Unsubscribe(Action<T> callback) => Handler -= callback;
    }

    /// <summary>Broadcasts animation synchronisation events to any listener.</summary>
    public static class AnimationEventBus
    {
        public static readonly AnimationEvent<AnimationEventPayload> OnAnimationEvent = new();

        public static void Fire(GameObject source, AnimationEventKind kind,
            Transform targetTransform = null, Vector3 worldPosition = default,
            Vector3 worldVelocity = default, float normalizedTime = 0f, float animatorTime = 0f,
            object userData = null)
        {
            OnAnimationEvent.Invoke(new AnimationEventPayload
            {
                Kind = kind,
                Source = source,
                TargetTransform = targetTransform,
                WorldPosition = worldPosition,
                WorldVelocity = worldVelocity,
                NormalizedTime = normalizedTime,
                AnimatorTime = animatorTime,
                UserData = userData
            });
        }
    }

    #endregion
}
