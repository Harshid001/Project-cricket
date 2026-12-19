using System;
using System.Collections.Generic;
using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Master coordinator for the cricket animation system. Holds the active
    /// configuration, tracks all registered players/controllers, and exposes the
    /// ball-tracking broadcast so gameplay (batting, bowling, fielding) can drive
    /// animations in real time without being coupled to the animation layer.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class CricketAnimationManager : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] public CricketAnimationConfig config;

        [Header("Runtime")]
        [Tooltip("Auto-register every CricketPlayerAnimationController in the scene.")]
        public bool autoRegister = true;

        private static CricketAnimationManager instance;
        private readonly List<CricketPlayerAnimationController> controllers = new();
        private readonly List<IBallTrackingListener> ballListeners = new();
        private CricketBallTracking ballTracking;

        public static CricketAnimationManager Instance => instance;
        public CricketAnimationConfig Config => config;
        public IReadOnlyList<CricketPlayerAnimationController> Controllers => controllers;
        public CricketBallTracking BallTracking => ballTracking;

        public event Action<CricketPlayerAnimationController> OnControllerRegistered;
        public event Action<CricketPlayerAnimationController> OnControllerUnregistered;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            // Do not destroy across scene loads so the animation system persists.
            DontDestroyOnLoad(gameObject);

            if (config == null)
                config = CricketAnimationConfig.GetActiveConfig();

            if (autoRegister)
                RegisterExistingControllers();

            EnsureBallTracking();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void EnsureBallTracking()
        {
            ballTracking = FindObjectOfType<CricketBallTracking>();
            if (ballTracking == null)
            {
                var go = new GameObject("CricketBallTracking");
                ballTracking = go.AddComponent<CricketBallTracking>();
                DontDestroyOnLoad(go);
            }
            ballTracking.OnTracked += OnBallTracked;
        }

        private void RegisterExistingControllers()
        {
            foreach (var c in FindObjectsOfType<CricketPlayerAnimationController>())
                RegisterController(c);
        }

        /// <summary>Register a controller (called automatically by derived controllers).</summary>
        public void RegisterController(CricketPlayerAnimationController controller)
        {
            if (controller == null || controllers.Contains(controller)) return;
            controllers.Add(controller);
            OnControllerRegistered?.Invoke(controller);
        }

        /// <summary>Unregister a controller.</summary>
        public void UnregisterController(CricketPlayerAnimationController controller)
        {
            if (controller == null) return;
            controllers.Remove(controller);
            OnControllerUnregistered?.Invoke(controller);
        }

        /// <summary>Register a ball-tracking listener (e.g. a batting controller).</summary>
        public void RegisterBallListener(IBallTrackingListener listener)
        {
            if (listener == null || ballListeners.Contains(listener)) return;
            ballListeners.Add(listener);
        }

        /// <summary>Unregister a ball-tracking listener.</summary>
        public void UnregisterBallListener(IBallTrackingListener listener)
        {
            if (listener == null) ballListeners.Remove(listener);
        }

        private void OnBallTracked(Vector3 position, Vector3 velocity, float predictedInterceptTime)
        {
            // Broadcast to all registered listeners (batting shot selection, fielding interception).
            for (int i = ballListeners.Count - 1; i >= 0; i--)
            {
                try { ballListeners[i].OnBallTracked(position, velocity, predictedInterceptTime); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
        }

        /// <summary>Convenience: fire a global animation event (synchronisation point).</summary>
        public static void FireEvent(GameObject source, AnimationEventKind kind,
            Transform targetTransform = null, Vector3 worldPosition = default,
            Vector3 worldVelocity = default, float normalizedTime = 0f, float animatorTime = 0f,
            object userData = null)
        {
            AnimationEventBus.Fire(source, kind, targetTransform, worldPosition, worldVelocity,
                normalizedTime, animatorTime, userData);
        }
    }
}
