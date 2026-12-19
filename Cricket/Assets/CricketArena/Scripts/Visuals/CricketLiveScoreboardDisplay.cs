using System;
using System.Collections.Generic;
using CricketGame.Core;
using CricketGame.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace CricketArena.Visuals
{
    /// <summary>
    /// Renders genuine live match state (score, overs, run rate, target, active batters, current bowler,
    /// last 6 balls, and boundary/wicket event overlays) directly onto the stadium's jumbo LED screen mesh(es)
    /// using a cached 512x256 pixel texture (re-uploaded only when match data changes).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CricketLiveScoreboardDisplay : MonoBehaviour
    {
        private const int TexW = 512;
        private const int TexH = 256;
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int FlashWeightId = Shader.PropertyToID("_FlashWeight");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        [SerializeField] private Renderer[] screenRenderers = Array.Empty<Renderer>();
        [SerializeField] private string stadiumTitle = "MERIDIAN INTERNATIONAL STADIUM";

        private Texture2D displayTexture;
        private Color32[] pixels;
        private Material screenMat;
        private CricketStadiumMatchController matchController;
        private MatchController hookedMatch;
        private string lastSnapshotKey = string.Empty;
        private string eventHeadline = string.Empty;
        private Color eventBannerColor = new Color(0.95f, 0.72f, 0.14f);
        private float eventBannerTimer;

        private static readonly Dictionary<char, string[]> GlyphMap = BuildGlyphs();

        public void ConfigureRenderers(params Renderer[] renderers)
        {
            screenRenderers = renderers ?? Array.Empty<Renderer>();
            lastSnapshotKey = string.Empty;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += HandleBeginCamera;
            EnsureResources();
            HookMatch();
            RedrawIfNeeded(force: true);
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCamera;
            UnhookMatch();
            if (displayTexture != null)
            {
                if (Application.isPlaying) Destroy(displayTexture);
                else DestroyImmediate(displayTexture);
                displayTexture = null;
            }
            if (screenMat != null)
            {
                if (Application.isPlaying) Destroy(screenMat);
                else DestroyImmediate(screenMat);
                screenMat = null;
            }
        }

        private void HandleBeginCamera(ScriptableRenderContext _, Camera cam)
        {
            if (isActiveAndEnabled && (displayTexture == null || screenMat == null))
                RedrawIfNeeded(force: true);
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                if (hookedMatch == null) HookMatch();

                if (eventBannerTimer > 0f)
                {
                    eventBannerTimer -= Time.deltaTime;
                    if (eventBannerTimer <= 0f)
                    {
                        eventHeadline = string.Empty;
                        lastSnapshotKey = string.Empty;
                    }
                    if (screenMat != null)
                    {
                        float pulse = Mathf.Clamp01(eventBannerTimer * 0.6f) * 0.25f;
                        screenMat.SetFloat(FlashWeightId, pulse);
                        screenMat.SetColor(FlashColorId, eventBannerColor);
                    }
                }
                else if (screenMat != null)
                {
                    screenMat.SetFloat(FlashWeightId, 0f);
                }
            }

            RedrawIfNeeded(force: false);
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
                hookedMatch.PhaseChanged += HandlePhase;
            }
        }

        private void UnhookMatch()
        {
            if (hookedMatch != null)
            {
                hookedMatch.DeliveryRecorded -= HandleDelivery;
                hookedMatch.PhaseChanged -= HandlePhase;
                hookedMatch = null;
            }
        }

        private void HandleDelivery(InningsScorecard _, DeliveryOutcome outcome)
        {
            if (outcome == null) return;
            if (outcome.IsWicket)
            {
                eventHeadline = "WICKET!";
                eventBannerColor = new Color(0.95f, 0.18f, 0.16f);
                eventBannerTimer = 3.2f;
            }
            else if (outcome.BatterRuns >= 6)
            {
                eventHeadline = "MAXIMUM 6!";
                eventBannerColor = new Color(0.98f, 0.72f, 0.10f);
                eventBannerTimer = 3.0f;
            }
            else if (outcome.BatterRuns >= 4)
            {
                eventHeadline = "BOUNDARY 4!";
                eventBannerColor = new Color(0.12f, 0.78f, 0.84f);
                eventBannerTimer = 2.6f;
            }
            lastSnapshotKey = string.Empty;
        }

        private void HandlePhase(MatchPhase _) => lastSnapshotKey = string.Empty;

        private void RedrawIfNeeded(bool force)
        {
            EnsureResources();
            if (displayTexture == null || screenRenderers == null || screenRenderers.Length == 0) return;

            MatchController match = Application.isPlaying && matchController != null ? matchController.Match : null;
            string key = BuildSnapshotKey(match);
            if (!force && key == lastSnapshotKey) return;
            lastSnapshotKey = key;

            RenderScoreboardPixels(match);
            displayTexture.SetPixels32(pixels);
            displayTexture.Apply(false);

            for (int i = 0; i < screenRenderers.Length; i++)
            {
                Renderer r = screenRenderers[i];
                if (r == null) continue;
                r.sharedMaterial = screenMat;
            }
        }

        private string BuildSnapshotKey(MatchController match)
        {
            if (match == null) return "EDIT|" + eventHeadline;
            InningsScorecard inn = match.CurrentInnings;
            return $"{(int)match.Phase}|{match.IsSecondInnings}|{inn.TotalRuns}/{inn.Wickets}|{inn.LegalBalls}|{match.Players.StrikerIndex}|{match.Players.CurrentBowlerIndex}|{eventHeadline}";
        }

        private void RenderScoreboardPixels(MatchController match)
        {
            Color32 bg = new Color32(10, 17, 29, 255);
            Color32 headerBg = new Color32(12, 68, 76, 255);
            Color32 cardBg = new Color32(18, 29, 46, 255);
            Color32 gold = new Color32(236, 184, 52, 255);
            Color32 cyan = new Color32(94, 212, 224, 255);
            Color32 white = new Color32(242, 246, 252, 255);
            Color32 muted = new Color32(158, 178, 200, 255);

            FillRect(0, 0, TexW, TexH, bg);
            // Header bar (y top is TexH - 1 in Texture2D coordinates!)
            FillRect(0, TexH - 42, TexW, 42, headerBg);
            FillRect(0, TexH - 45, TexW, 3, gold);
            DrawText(16, TexH - 31, stadiumTitle, 2, gold);

            if (match == null || match.Phase == MatchPhase.Ready)
            {
                FillRect(20, 44, TexW - 40, 146, cardBg);
                DrawText(36, 148, "MATCH DAY LIVE BROADCAST", 3, white);
                DrawText(36, 112, "MERIDIAN ATHLETIC  VS  REDCLIFF COMETS", 2, cyan);
                DrawText(36, 74, "AWAITING TOSS AND FIRST BALL", 2, muted);
                return;
            }

            if (!string.IsNullOrEmpty(eventHeadline))
            {
                Color32 bannerCol = new Color32(
                    (byte)Mathf.RoundToInt(eventBannerColor.r * 210f),
                    (byte)Mathf.RoundToInt(eventBannerColor.g * 210f),
                    (byte)Mathf.RoundToInt(eventBannerColor.b * 210f), 255);
                FillRect(20, 32, TexW - 40, 162, bannerCol);
                FillRect(26, 38, TexW - 52, 150, bg);
                DrawText(64, 118, eventHeadline, 6, gold);
                InningsScorecard innEvt = match.CurrentInnings;
                DrawText(64, 62, $"{innEvt.TotalRuns}/{innEvt.Wickets}  ({innEvt.OversDisplay} OV)", 3, white);
                return;
            }

            InningsScorecard inn = match.CurrentInnings;
            PlayerMatchState players = match.Players;
            string batTeam = players.BattingPlayerIndex == 1 ? players.Player1TeamName : players.Player2TeamName;
            if (string.IsNullOrEmpty(batTeam)) batTeam = "BATTING TEAM";
            batTeam = batTeam.ToUpperInvariant();
            if (batTeam.Length > 20) batTeam = batTeam.Substring(0, 20);

            // Main score card (left)
            FillRect(14, 108, 250, 96, cardBg);
            DrawText(24, 180, batTeam, 2, cyan);
            string scoreStr = $"{inn.TotalRuns}/{inn.Wickets}";
            DrawText(24, 134, scoreStr, 5, white);
            DrawText(164, 144, $"OV {inn.OversDisplay}", 2, gold);
            DrawText(164, 118, $"CRR {inn.CurrentRunRate:F2}", 2, muted);

            // Target / Match Status card (right)
            FillRect(274, 108, 224, 96, cardBg);
            if (match.Phase == MatchPhase.Completed && !string.IsNullOrEmpty(match.Result))
            {
                DrawText(286, 174, "MATCH COMPLETE", 2, gold);
                string res = match.Result.ToUpperInvariant();
                if (res.Length > 24) res = res.Substring(0, 24);
                DrawText(286, 140, res, 2, white);
            }
            else if (match.IsSecondInnings)
            {
                int need = Mathf.Max(0, match.Target - inn.TotalRuns);
                int remBalls = Mathf.Max(0, match.BallsRemaining);
                double rrr = inn.CalculateRequiredRunRate(match.Target, match.OversPerInnings);
                DrawText(286, 180, $"TARGET {match.Target}", 2, gold);
                DrawText(286, 146, $"NEED {need} IN {remBalls}B", 2, white);
                DrawText(286, 118, $"RRR {rrr:F2}", 2, cyan);
            }
            else
            {
                DrawText(286, 180, $"1ST INNINGS ({match.OversPerInnings} OV)", 2, gold);
                DrawText(286, 146, $"EXTRAS {inn.Extras}", 2, white);
                DrawText(286, 118, $"FREE HIT {(inn.IsNextBallFreeHit ? "YES" : "NO")}", 2, cyan);
            }

            // Batter / Bowler strip (bottom)
            FillRect(14, 14, TexW - 28, 84, cardBg);
            BatterStats striker = players.Striker;
            BatterStats nonStriker = players.NonStriker;
            BowlerStats bowler = players.CurrentBowler;

            string sName = FormatShortName(striker?.Name ?? "BATTER 1");
            string nsName = FormatShortName(nonStriker?.Name ?? "BATTER 2");
            string bName = FormatShortName(bowler?.Name ?? "BOWLER");

            DrawText(24, 72, $"*{sName,-10} {striker?.Runs ?? 0}({striker?.BallsFaced ?? 0})", 2, gold);
            DrawText(24, 46, $" {nsName,-10} {nonStriker?.Runs ?? 0}({nonStriker?.BallsFaced ?? 0})", 2, white);
            DrawText(274, 72, $"BOWL {bName}", 2, cyan);
            DrawText(274, 46, $"{bowler?.Wickets ?? 0}-{bowler?.RunsConceded ?? 0} ({bowler?.OversDisplay ?? "0.0"})", 2, white);

            string[] last6 = inn.LastSixBallNotations;
            string overStr = last6 != null && last6.Length > 0 ? "THIS OVER: " + string.Join(" ", last6) : "THIS OVER: -";
            if (overStr.Length > 34) overStr = overStr.Substring(0, 34);
            DrawText(24, 20, overStr, 2, muted);
        }

        private static string FormatShortName(string full)
        {
            if (string.IsNullOrWhiteSpace(full)) return "PLAYER";
            string upper = full.Trim().ToUpperInvariant();
            int sp = upper.IndexOf(' ');
            if (sp > 0 && sp + 1 < upper.Length)
                return upper[0] + "." + upper.Substring(sp + 1);
            return upper.Length > 10 ? upper.Substring(0, 10) : upper;
        }

        private void EnsureResources()
        {
            if (displayTexture == null)
            {
                displayTexture = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false)
                {
                    name = "CricketLiveScoreboardTex",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave
                };
            }
            if (pixels == null || pixels.Length != TexW * TexH)
                pixels = new Color32[TexW * TexH];

            if (screenMat == null)
            {
                Shader ledShader = Shader.Find("Cricket/LedBoard") ?? Shader.Find("Universal Render Pipeline/Unlit");
                screenMat = new Material(ledShader)
                {
                    name = "CricketLiveScoreboardMat",
                    hideFlags = HideFlags.DontSave
                };
                screenMat.SetTexture(BaseMapId, displayTexture);
                screenMat.SetFloat("_DayEmission", 1.25f);
                screenMat.SetFloat("_NightEmission", 2.2f);
                screenMat.SetFloat("_PixelDensityU", 192f);
                screenMat.SetFloat("_PixelDensityV", 96f);
                screenMat.SetFloat("_PixelMaskStrength", 0.24f);
            }
        }

        private void FillRect(int x, int y, int w, int h, Color32 col)
        {
            int x0 = Mathf.Clamp(x, 0, TexW);
            int y0 = Mathf.Clamp(y, 0, TexH);
            int x1 = Mathf.Clamp(x + w, 0, TexW);
            int y1 = Mathf.Clamp(y + h, 0, TexH);
            for (int py = y0; py < y1; py++)
            {
                int row = py * TexW;
                for (int px = x0; px < x1; px++)
                    pixels[row + px] = col;
            }
        }

        private void DrawText(int x, int y, string text, int scale, Color32 col)
        {
            if (string.IsNullOrEmpty(text)) return;
            int cursor = x;
            string up = text.ToUpperInvariant();
            for (int i = 0; i < up.Length; i++)
            {
                char ch = up[i];
                if (GlyphMap.TryGetValue(ch, out string[] rows))
                {
                    for (int r = 0; r < 7; r++)
                    {
                        string bits = rows[6 - r];
                        for (int c = 0; c < 5; c++)
                        {
                            if (bits[c] == '1')
                                FillRect(cursor + c * scale, y + r * scale, scale, scale, col);
                        }
                    }
                }
                cursor += 6 * scale;
                if (cursor >= TexW - 8) break;
            }
        }

        private static Dictionary<char, string[]> BuildGlyphs()
        {
            return new Dictionary<char, string[]>
            {
                ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
                ['B'] = new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
                ['C'] = new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" },
                ['D'] = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
                ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
                ['F'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
                ['G'] = new[] { "01111", "10000", "10000", "10111", "10001", "10001", "01110" },
                ['H'] = new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" },
                ['I'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "11111" },
                ['J'] = new[] { "00111", "00010", "00010", "00010", "10010", "10010", "01100" },
                ['K'] = new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
                ['L'] = new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
                ['M'] = new[] { "10001", "11011", "10101", "10001", "10001", "10001", "10001" },
                ['N'] = new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
                ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
                ['P'] = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
                ['Q'] = new[] { "01110", "10001", "10001", "10001", "10101", "10010", "01101" },
                ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
                ['S'] = new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" },
                ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
                ['U'] = new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" },
                ['V'] = new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" },
                ['W'] = new[] { "10001", "10001", "10001", "10101", "10101", "11011", "10001" },
                ['X'] = new[] { "10001", "10001", "01010", "00100", "01010", "10001", "10001" },
                ['Y'] = new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" },
                ['Z'] = new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" },
                ['0'] = new[] { "01110", "10011", "10101", "10101", "11001", "10001", "01110" },
                ['1'] = new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" },
                ['2'] = new[] { "01110", "10001", "00001", "00110", "01000", "10000", "11111" },
                ['3'] = new[] { "11110", "00001", "00001", "01110", "00001", "00001", "11110" },
                ['4'] = new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" },
                ['5'] = new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" },
                ['6'] = new[] { "01110", "10000", "10000", "11110", "10001", "10001", "01110" },
                ['7'] = new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" },
                ['8'] = new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" },
                ['9'] = new[] { "01110", "10001", "10001", "01111", "00001", "00001", "01110" },
                ['.'] = new[] { "00000", "00000", "00000", "00000", "00000", "01100", "01100" },
                [','] = new[] { "00000", "00000", "00000", "00000", "00110", "00100", "01000" },
                [':'] = new[] { "00000", "01100", "01100", "00000", "01100", "01100", "00000" },
                ['/'] = new[] { "00001", "00010", "00010", "00100", "01000", "01000", "10000" },
                ['-'] = new[] { "00000", "00000", "00000", "11111", "00000", "00000", "00000" },
                ['('] = new[] { "00010", "00100", "01000", "01000", "01000", "00100", "00010" },
                [')'] = new[] { "01000", "00100", "00010", "00010", "00010", "00100", "01000" },
                ['*'] = new[] { "00000", "10101", "01110", "11111", "01110", "10101", "00000" },
                ['!'] = new[] { "00100", "00100", "00100", "00100", "00100", "00000", "00100" },
            };
        }
    }
}
