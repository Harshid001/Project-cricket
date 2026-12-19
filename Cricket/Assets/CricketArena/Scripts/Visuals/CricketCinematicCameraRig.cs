using CricketGame.Core;
using CricketGame.Gameplay;
using CricketGame.Presentation;
using UnityEngine;

namespace CricketArena.Visuals
{
    /// <summary>
    /// Broadcast &amp; cinematic celebration helper coordinated cleanly with <see cref="CricketCameraDirector"/>:
    /// - Triggers non-intrusive celebratory crane sweeps on boundaries, sixes, and wickets
    ///   strictly during outcome evaluation/celebration in AI matches (never interrupting
    ///   active batting, bowling, manual camera presets, or two-player hotseat turns).
    /// - Feeds desired celebration poses into <see cref="CricketCameraDirector.SetCinematicOverride"/>
    ///   so all transitions remain smoothly interpolated and spatially clamped.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(150)]
    public sealed class CricketCinematicCameraRig : MonoBehaviour
    {
        [SerializeField] private CricketCameraDirector cameraDirector;
        [SerializeField] private CricketStadiumMatchController matchController;

        private MatchController hookedMatch;
        private DeliveryPhase currentDeliveryPhase;
        private float cinematicTimer;
        private float cinematicDuration;
        private int cinematicMode; // 0=BoundarySweep, 1=SixArc, 2=WicketOrbit
        private bool overrideApplied;

        private void OnEnable()
        {
            ResolveRefs();
            HookMatch();
        }

        private void OnDisable()
        {
            ClearOverrideIfHeld();
            UnhookMatch();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (cameraDirector == null || matchController == null) ResolveRefs();
            if (hookedMatch == null && matchController != null && matchController.Match != null) HookMatch();
            if (cameraDirector == null) return;

            if (cinematicTimer > 0f && IsSafeCinematicWindow() && !cameraDirector.ManualOverrideActive)
            {
                cinematicTimer -= Time.unscaledDeltaTime;
                float u = 1f - Mathf.Clamp01(cinematicTimer / Mathf.Max(0.01f, cinematicDuration));
                float smooth = Mathf.SmoothStep(0f, 1f, u);
                ApplyCelebrationOrbit(smooth);
            }
            else
            {
                cinematicTimer = 0f;
                ClearOverrideIfHeld();
            }
        }

        private void ApplyCelebrationOrbit(float t)
        {
            Vector3 pivot;
            Vector3 startPos;
            Vector3 endPos;
            float fov;

            switch (cinematicMode)
            {
                case 2: // Wicket close-up orbit around striker stumps
                    pivot = new Vector3(0f, 0.85f, 10.06f);
                    startPos = new Vector3(-3.2f, 1.75f, 13.8f);
                    endPos = new Vector3(3.4f, 1.55f, 13.2f);
                    fov = 38f;
                    break;
                case 1: // Six high crane sweep looking back down the ground
                    pivot = new Vector3(0f, 1.6f, 6.0f);
                    startPos = new Vector3(-9.5f, 4.2f, 16.5f);
                    endPos = new Vector3(-4.0f, 9.5f, 22.0f);
                    fov = 44f;
                    break;
                default: // Crisp four-run celebration crane near batsman
                    pivot = new Vector3(0.25f, 1.0f, 8.2f);
                    startPos = new Vector3(4.5f, 1.95f, 12.6f);
                    endPos = new Vector3(1.8f, 2.35f, 13.4f);
                    fov = 40f;
                    break;
            }

            Vector3 targetPos = Vector3.Lerp(startPos, endPos, t);
            cameraDirector.SetCinematicOverride(targetPos, pivot, fov);
            overrideApplied = true;
        }

        private void ClearOverrideIfHeld()
        {
            if (!overrideApplied) return;
            overrideApplied = false;
            if (cameraDirector != null)
                cameraDirector.ClearCinematicOverride();
        }

        private bool IsSafeCinematicWindow()
        {
            if (matchController == null) return false;
            if (matchController.opponentMode == MatchOpponentMode.LocalHotseat)
                return false;
            return currentDeliveryPhase == DeliveryPhase.DeliveryOutcomeEvaluated ||
                   currentDeliveryPhase == DeliveryPhase.ReplayOrCelebration;
        }

        private void HandlePhaseChanged(DeliveryPhase phase)
        {
            currentDeliveryPhase = phase;
            if (phase != DeliveryPhase.DeliveryOutcomeEvaluated &&
                phase != DeliveryPhase.ReplayOrCelebration)
            {
                cinematicTimer = 0f;
                ClearOverrideIfHeld();
            }
        }

        private void HandleDeliveryRecorded(InningsScorecard _, DeliveryOutcome outcome)
        {
            if (outcome == null) return;
            if (matchController != null && matchController.opponentMode == MatchOpponentMode.LocalHotseat)
                return;

            if (outcome.IsWicket)
            {
                cinematicMode = 2;
                cinematicDuration = 1.65f;
                cinematicTimer = cinematicDuration;
            }
            else if (outcome.BatterRuns >= 6)
            {
                cinematicMode = 1;
                cinematicDuration = 1.65f;
                cinematicTimer = cinematicDuration;
            }
            else if (outcome.BatterRuns >= 4)
            {
                cinematicMode = 0;
                cinematicDuration = 1.45f;
                cinematicTimer = cinematicDuration;
            }
        }

        private void ResolveRefs()
        {
            if (cameraDirector == null) cameraDirector = FindAnyObjectByType<CricketCameraDirector>();
            if (matchController == null) matchController = FindAnyObjectByType<CricketStadiumMatchController>();
        }

        private void HookMatch()
        {
            UnhookMatch();
            if (matchController == null) return;
            matchController.DeliveryPhaseChanged += HandlePhaseChanged;
            if (matchController.Match != null)
            {
                hookedMatch = matchController.Match;
                hookedMatch.DeliveryRecorded += HandleDeliveryRecorded;
            }
        }

        private void UnhookMatch()
        {
            if (matchController != null)
                matchController.DeliveryPhaseChanged -= HandlePhaseChanged;
            if (hookedMatch != null)
            {
                hookedMatch.DeliveryRecorded -= HandleDeliveryRecorded;
                hookedMatch = null;
            }
        }
    }
}
