using System.Collections.Generic;
using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// On-screen debug overlay for the animation system: current state per player,
    /// ball position / velocity, selected fielder, last animation event and IK target
    /// positions. Displays in the Game view via GUILayout (editor & development builds).
    /// </summary>
    [AddComponentMenu("Cricket/Animation Debugger")]
    public sealed class CricketAnimationDebugger : MonoBehaviour
    {
        [Header("Display")]
        [SerializeField] private bool enabledByDefault = true;
        [SerializeField] private bool showInBuilds = false;

        [Header("Tracked targets")]
        [SerializeField] private CricketBallActor trackedBall;
        [SerializeField] private List<CricketPlayerAnimationController> players;
        [SerializeField] private CricketFieldingAnimationController selectedFielder;

        private bool show;
        private AnimationEventPayload lastEvent;

        private void Awake()
        {
            if (trackedBall == null)
                trackedBall = FindObjectOfType<CricketBallActor>();
            players = players ?? new List<CricketPlayerAnimationController>();
            show = enabledByDefault;

            if (CricketAnimationManager.Instance != null)
                CricketAnimationManager.Instance.OnControllerRegistered += c =>
                {
                    if (!players.Contains(c)) players.Add(c);
                };
        }

        private void OnEnable()
        {
            AnimationEventBus.OnAnimationEvent.Subscribe(payload => lastEvent = payload);
        }

        private void OnDisable()
        {
            AnimationEventBus.OnAnimationEvent.Unsubscribe(payload => lastEvent = payload);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) show = !show;
        }

        private void OnGUI()
        {
            if (!show) return;
            if (!Application.isEditor && !showInBuilds) return;

            GUI.skin.box.fontSize = 14;
            GUILayout.BeginArea(new Rect(10f, 10f, 420f, 700f));
            GUILayout.Box("Cricket Animation System — Debug (F1 to toggle)");

            GUILayout.Space(6f);
            GUILayout.Label($"Manager: {(CricketAnimationManager.Instance != null ? "active" : "missing")}");
            var config = CricketAnimationManager.Instance != null
                ? CricketAnimationManager.Instance.Config
                : CricketAnimationConfig.GetActiveConfig();
            GUILayout.Label($"Config: {(config != null ? config.name : "none")}");

            GUILayout.Space(6f);
            GUILayout.Label($"Players registered: {CricketAnimationManager.Instance?.Controllers.Count ?? 0}");
            foreach (var p in players)
            {
                if (p == null) continue;
                GUILayout.Label($"  • {p.gameObject.name}: {p.CurrentStateName ?? "(none)"} " +
                                $"(time {p.GetNormalizedTime():F2})");
            }

            GUILayout.Space(6f);
            if (trackedBall != null)
            {
                var body = trackedBall.GetComponent<Rigidbody>();
                GUILayout.Label($"Ball pos: {trackedBall.transform.position:F2}");
                GUILayout.Label($"Ball vel: {(body != null ? body.linearVelocity : Vector3.zero):F2}");
            }

            GUILayout.Space(6f);
            GUILayout.Label($"Last event: {lastEvent.Kind}");
            if (lastEvent.Source != null)
                GUILayout.Label($"  Source: {lastEvent.Source.name}");
            GUILayout.Label($"  Pos: {lastEvent.WorldPosition:F2}  Vel: {lastEvent.WorldVelocity:F2}");
            GUILayout.Label($"  NormTime: {lastEvent.NormalizedTime:F2}  AnimTime: {lastEvent.AnimatorTime:F2}");

            GUILayout.Space(6f);
            GUILayout.Label($"Selected fielder: {(selectedFielder != null ? selectedFielder.gameObject.name : "none")}");
            GUILayout.Label($"  Is fielding: {selectedFielder != null && selectedFielder.IsFielding}");

            GUILayout.EndArea();
        }
    }
}
