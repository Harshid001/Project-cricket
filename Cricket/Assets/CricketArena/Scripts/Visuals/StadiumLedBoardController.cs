using System;
using CricketGame.Core;
using CricketGame.Gameplay;
using UnityEngine;

namespace CricketArena.Visuals
{
    /// <summary>
    /// Animates perimeter boundary LED boards and upper-bowl ribbon boards during gameplay,
    /// triggering synchronized boundary/six/wicket celebration flashes via MaterialPropertyBlock.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class StadiumLedBoardController : MonoBehaviour
    {
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FlashWeightId = Shader.PropertyToID("_FlashWeight");

        [SerializeField] private Renderer[] ledBoards = Array.Empty<Renderer>();

        private MaterialPropertyBlock mpb;
        private CricketStadiumMatchController matchController;
        private MatchController hookedMatch;
        private Color flashColor = new Color(1f, 0.78f, 0.14f);
        private float flashTimer;
        private float flashWeight;

        public void ConfigureBoards(params Renderer[] renderers)
        {
            ledBoards = renderers ?? Array.Empty<Renderer>();
        }

        private void OnEnable()
        {
            mpb ??= new MaterialPropertyBlock();
            HookMatch();
        }

        private void OnDisable()
        {
            UnhookMatch();
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                if (hookedMatch == null) HookMatch();

                if (flashTimer > 0f)
                {
                    flashTimer -= Time.deltaTime;
                    flashWeight = Mathf.Clamp01(flashTimer * 0.65f);
                }
                else
                {
                    flashWeight = Mathf.MoveTowards(flashWeight, 0f, Time.deltaTime * 2.5f);
                }
            }
            else
            {
                flashWeight = 0f;
            }

            if (ledBoards == null || ledBoards.Length == 0) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.SetColor(FlashColorId, flashColor);
            mpb.SetFloat(FlashWeightId, flashWeight);

            for (int i = 0; i < ledBoards.Length; i++)
            {
                if (ledBoards[i] != null)
                    ledBoards[i].SetPropertyBlock(mpb);
            }
        }

        private void HookMatch()
        {
            UnhookMatch();
            if (!Application.isPlaying) return;
            matchController = FindAnyObjectByType<CricketStadiumMatchController>();
            if (matchController != null && matchController.Match != null)
            {
                hookedMatch = matchController.Match;
                hookedMatch.DeliveryRecorded += HandleDelivery;
            }
        }

        private void UnhookMatch()
        {
            if (hookedMatch != null)
            {
                hookedMatch.DeliveryRecorded -= HandleDelivery;
                hookedMatch = null;
            }
        }

        private void HandleDelivery(InningsScorecard _, DeliveryOutcome outcome)
        {
            if (outcome == null) return;
            if (outcome.IsWicket)
            {
                flashColor = new Color(0.98f, 0.16f, 0.14f);
                flashTimer = 3.0f;
            }
            else if (outcome.BatterRuns >= 6)
            {
                flashColor = new Color(1.0f, 0.78f, 0.10f);
                flashTimer = 3.0f;
            }
            else if (outcome.BatterRuns >= 4)
            {
                flashColor = new Color(0.10f, 0.85f, 0.90f);
                flashTimer = 2.4f;
            }
        }
    }
}
