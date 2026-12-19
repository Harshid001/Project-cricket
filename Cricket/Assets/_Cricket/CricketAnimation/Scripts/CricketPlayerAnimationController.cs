using System;
using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Base controller that owns a player's Animator, layers, avatar masks and
    /// cross-fading. Derived controllers (batting, bowling, fielding, keeper, ...)
    /// register the animation states they drive so the base can blend between
    /// domains without sudden cuts or foot sliding.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public abstract class CricketPlayerAnimationController : MonoBehaviour, IAnimationEventListener
    {
        [Header("Controller")]
        [Tooltip("Optional runtime override. If null the Animator's own controller is used.")]
        public RuntimeAnimatorController animatorControllerOverride;

        [Header("Layers")]
        [Tooltip("Base layer index (usually 0).")]
        public int baseLayer = 0;
        [Tooltip("Overlay layer used for shots / gestures on top of locomotion.")]
        public int overlayLayer = 1;

        [Header("Cross-fade")]
        [Tooltip("Default cross-fade duration (seconds). Overridden by CricketAnimationConfig.")]
        public float defaultCrossFade = 0.15f;

        [Header("Debug")]
        public bool showStateDebug;

        protected Animator animator;
        protected CricketAnimationConfig config;
        protected string currentStateName;
        protected float currentStateTime;
        protected bool isTransitioning;

        public Animator Animator => animator;
        public string CurrentStateName => currentStateName;
        public bool IsTransitioning => isTransitioning;

        public event Action<string> OnStateEntered;
        public event Action<string> OnStateExited;
        public event Action<AnimationEventPayload> OnAnimationEvent;

        protected virtual void Awake()
        {
            animator = GetComponent<Animator>();
            if (animatorControllerOverride != null)
                animator.runtimeAnimatorController = animatorControllerOverride;
            config = CricketAnimationConfig.GetActiveConfig();
            if (config != null) defaultCrossFade = config.defaultCrossFade;

            // Hook animation events raised by Animation Events clips on this object.
            var receiver = GetComponent<CricketAnimationEventReceiver>();
            if (receiver == null)
                receiver = gameObject.AddComponent<CricketAnimationEventReceiver>();
            receiver.OnEvent += payload => OnAnimationEvent?.Invoke(payload);
        }

        protected virtual void OnEnable()
        {
            AnimationEventBus.OnAnimationEvent.Subscribe(HandleGlobalEvent);
        }

        protected virtual void OnDisable()
        {
            AnimationEventBus.OnAnimationEvent.Unsubscribe(HandleGlobalEvent);
        }

        protected virtual void Update()
        {
            if (animator != null)
                currentStateTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        }

        /// <summary>Cross-fade into a state by name with a normalized time offset.</summary>
        protected void CrossFade(string stateName, float normalizedTimeOffset = 0f, float fade = -1f,
            int layer = -1)
        {
            if (animator == null) return;
            int targetLayer = layer < 0 ? baseLayer : layer;
            float fadeDuration = fade < 0f ? defaultCrossFade : fade;
            animator.CrossFade(stateName, fadeDuration, targetLayer, normalizedTimeOffset);
            currentStateName = stateName;
            isTransitioning = true;
            OnStateEntered?.Invoke(stateName);
        }

        /// <summary>Play a state immediately (no fade).</summary>
        protected void Play(string stateName, float normalizedTime = 0f, int layer = -1)
        {
            if (animator == null) return;
            int targetLayer = layer < 0 ? baseLayer : layer;
            animator.Play(stateName, targetLayer, normalizedTime);
            currentStateName = stateName;
            isTransitioning = false;
            OnStateEntered?.Invoke(stateName);
        }

        /// <summary>Set a float parameter safely.</summary>
        public void SetFloat(string name, float value)
        {
            if (animator == null) return;
            if (AnimatorHasParameter(animator, name, AnimatorControllerParameterType.Float))
                animator.SetFloat(name, value);
        }

        /// <summary>Set a bool parameter safely.</summary>
        public void SetBool(string name, bool value)
        {
            if (animator == null) return;
            if (AnimatorHasParameter(animator, name, AnimatorControllerParameterType.Bool))
                animator.SetBool(name, value);
        }

        /// <summary>Set a trigger parameter safely.</summary>
        public void SetTrigger(string name)
        {
            if (animator == null) return;
            if (AnimatorHasParameter(animator, name, AnimatorControllerParameterType.Trigger))
                animator.SetTrigger(name);
        }

        /// <summary>Set an integer parameter safely.</summary>
        public void SetInteger(string name, int value)
        {
            if (animator == null) return;
            if (AnimatorHasParameter(animator, name, AnimatorControllerParameterType.Int))
                animator.SetInteger(name, value);
        }

        /// <summary>Return true when the named state plays on the given layer.</summary>
        public bool IsInState(string stateName, int layer = -1)
        {
            if (animator == null) return false;
            int targetLayer = layer < 0 ? baseLayer : layer;
            return animator.GetCurrentAnimatorStateInfo(targetLayer).IsName(stateName);
        }

        /// <summary>Return true when a transition is in progress.</summary>
        public bool IsInTransition(int layer = -1)
        {
            if (animator == null) return false;
            int targetLayer = layer < 0 ? baseLayer : layer;
            return animator.IsInTransition(targetLayer);
        }

        /// <summary>Return the normalised time [0,1] of the current state.</summary>
        public float GetNormalizedTime(int layer = -1)
        {
            if (animator == null) return 0f;
            int targetLayer = layer < 0 ? baseLayer : layer;
            return animator.GetCurrentAnimatorStateInfo(targetLayer).normalizedTime;
        }

        private static bool AnimatorHasParameter(Animator animator, string name, AnimatorControllerParameterType type)
        {
            if (animator == null) return false;
            foreach (var p in animator.parameters)
                if (p.name == name && p.type == type) return true;
            return false;
        }

        private void HandleGlobalEvent(AnimationEventPayload payload)
        {
            // Route global animation events to derived classes that care about them.
            if (payload.Source == gameObject || payload.Source.transform.IsChildOf(transform))
                OnAnimationEvent?.Invoke(payload);
        }

        void IAnimationEventListener.OnAnimationEvent(AnimationEventPayload payload) { }
    }

    /// <summary>Lightweight receiver for Animation Events broadcast by clip events.</summary>
    [AddComponentMenu("")]
    public sealed class CricketAnimationEventReceiver : MonoBehaviour, IAnimationEventListener
    {
        public event Action<AnimationEventPayload> OnEvent;

        public void OnAnimationEvent(AnimationEventPayload payload)
        {
            OnEvent?.Invoke(payload);
            // Re-broadcast on the bus so the master manager and other players can react.
            AnimationEventBus.Fire(payload.Source ?? gameObject, payload.Kind,
                payload.TargetTransform, payload.WorldPosition, payload.WorldVelocity,
                payload.NormalizedTime, payload.AnimatorTime, payload.UserData);
        }
    }
}
