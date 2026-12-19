#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CricketGame.Animation.Editor
{
    /// <summary>
    /// Editor test panel for the cricket animation system. Provides one-click buttons to
    /// trigger every major animation domain, switch player roles, and inspect live animation
    /// / IK / ball state in the Game view.
    ///
    /// Open via Window > Cricket Animation > Test Panel.
    /// </summary>
    public sealed class CricketAnimationTestPanel : EditorWindow
    {
        private CricketPlayerAnimationController selectedController;
        private CricketBattingAnimationController batting;
        private CricketBowlingAnimationController bowling;
        private CricketFieldingAnimationController fielding;
        private CricketWicketkeeperController wicketkeeper;
        private CricketRunningController running;
        private CricketCelebrationController celebration;
        private CricketUmpireController umpire;
        private CricketAnimationDebugger debugger;

        private Vector2 scroll;
        private string status = "Select a player in the scene to test animations.";
        private bool showDebug = true;

        [MenuItem("Window/Cricket Animation/Test Panel")]
        private static void ShowWindow() => GetWindow<CricketAnimationTestPanel>("Cricket Anim Test");

        private void OnSelectionChange()
        {
            RefreshControllers();
            Repaint();
        }

        private void RefreshControllers()
        {
            batting = null;
            bowling = null;
            fielding = null;
            wicketkeeper = null;
            running = null;
            celebration = null;
            umpire = null;
            selectedController = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<CricketPlayerAnimationController>()
                : null;
            if (selectedController == null)
            {
                status = "Select a player GameObject in the scene.";
                return;
            }

            batting = selectedController.GetComponent<CricketBattingAnimationController>();
            bowling = selectedController.GetComponent<CricketBowlingAnimationController>();
            fielding = selectedController.GetComponent<CricketFieldingAnimationController>();
            wicketkeeper = selectedController.GetComponent<CricketWicketkeeperController>();
            running = selectedController.GetComponent<CricketRunningController>();
            celebration = selectedController.GetComponent<CricketCelebrationController>();
            umpire = selectedController.GetComponent<CricketUmpireController>();
            debugger = FindObjectOfType<CricketAnimationDebugger>();
            status = $"Selected: {selectedController.gameObject.name} ({selectedController.GetType().Name})";
        }

        private void OnGUI()
        {
            GUILayout.Label("Cricket Animation — Test Panel", EditorStyles.boldLabel);
            GUILayout.Space(4f);
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.TextField(status);
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Refresh / Re-select"))
                RefreshControllers();

            GUILayout.Space(6f);
            showDebug = GUILayout.Toggle(showDebug, "Show debug overlay (F1 in play mode)");
            if (showDebug && debugger != null)
            {
                var so = new SerializedObject(debugger);
                so.Update();
                so.FindProperty("enabledByDefault").boolValue = showDebug;
                so.ApplyModifiedProperties();
            }

            if (selectedController == null)
            {
                GUILayout.Space(10f);
                GUILayout.Label("Select a batsman, bowler, fielder, wicketkeeper or umpire in the scene.");
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawDomain("Batting", DrawBatting);
            DrawDomain("Bowling", DrawBowling);
            DrawDomain("Running", DrawRunning);
            DrawDomain("Fielding / Catching / Throwing", DrawFielding);
            DrawDomain("Wicketkeeping", DrawWicketkeeping);
            DrawDomain("Umpire", DrawUmpire);
            DrawDomain("Celebrations", DrawCelebrations);
            DrawDomain("Gestures", DrawGestures);
            DrawDomain("Role / Debug", DrawRoleAndDebug);
            EditorGUILayout.EndScrollView();

            if (GUI.changed) EditorUtility.SetDirty(selectedController);
        }

        private void DrawDomain(string title, Action draw)
        {
            GUILayout.BeginVertical();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            draw();
            EditorGUI.indentLevel--;
            GUILayout.EndVertical();
            GUILayout.Space(6f);
        }

        // ------------------------------------------------------------------ batting

        private void DrawBatting()
        {
            EditorGUI.BeginDisabledGroup(batting == null);
            GUILayout.Label("Stances", EditorStyles.miniBoldLabel);
            if (Button("Normal Stance")) batting?.PlayStance(BattingStanceAnim.Normal);
            if (Button("Aggressive Stance")) batting?.PlayStance(BattingStanceAnim.Aggressive);
            if (Button("Defensive Stance")) batting?.PlayStance(BattingStanceAnim.Defensive);
            if (Button("Open Stance")) batting?.PlayStance(BattingStanceAnim.Open);
            if (Button("Closed Stance")) batting?.PlayStance(BattingStanceAnim.Closed);
            if (Button("High Backlift")) batting?.PlayStance(BattingStanceAnim.HighBacklift);
            if (Button("Low Backlift")) batting?.PlayStance(BattingStanceAnim.LowBacklift);
            if (Button("Ready")) batting?.PlayStance(BattingStanceAnim.Ready);
            if (Button("Idle")) batting?.PlayStance(BattingStanceAnim.Idle);

            GUILayout.Space(4f);
            GUILayout.Label("Shots (Right / Left handed)", EditorStyles.miniBoldLabel);
            var shots = new (string label, BattingShotAnim shot)[]
            {
                ("Straight Drive (F)", BattingShotAnim.StraightDriveFront),
                ("Straight Drive (B)", BattingShotAnim.StraightDriveBack),
                ("Cover Drive", BattingShotAnim.CoverDrive),
                ("Extra Cover Drive", BattingShotAnim.ExtraCoverDrive),
                ("Off Drive", BattingShotAnim.OffDrive),
                ("On Drive", BattingShotAnim.OnDrive),
                ("Flick", BattingShotAnim.Flick),
                ("Leg Glance", BattingShotAnim.LegGlance),
                ("Square Cut", BattingShotAnim.SquareCut),
                ("Late Cut", BattingShotAnim.LateCut),
                ("Uppercut", BattingShotAnim.Uppercut),
                ("Pull", BattingShotAnim.Pull),
                ("Hook", BattingShotAnim.Hook),
                ("Sweep", BattingShotAnim.Sweep),
                ("Reverse Sweep", BattingShotAnim.ReverseSweep),
                ("Paddle Sweep", BattingShotAnim.PaddleSweep),
                ("Switch Hit", BattingShotAnim.SwitchHit),
                ("Scoop", BattingShotAnim.Scoop),
                ("Ramp", BattingShotAnim.Ramp),
                ("Defensive Forward", BattingShotAnim.DefensiveForward),
                ("Defensive Back Foot", BattingShotAnim.DefensiveBackFoot),
                ("Leave Ball", BattingShotAnim.LeaveBall),
                ("Beaten", BattingShotAnim.Beaten),
                ("Edged", BattingShotAnim.Edged),
                ("Mistimed", BattingShotAnim.Mistimed),
                ("Big Six", BattingShotAnim.BigSix),
                ("Running Push", BattingShotAnim.RunningPush),
                ("Bat Tap", BattingShotAnim.BatTap),
                ("Guard", BattingShotAnim.Guard),
            };
            foreach (var s in shots)
            {
                EditorGUILayout.BeginHorizontal();
                if (Button(s.label + " (R)")) batting?.PlayShot(s.shot, BattingHand.Right);
                if (Button(s.label + " (L)")) batting?.PlayShot(s.shot, BattingHand.Left);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUI.EndDisabledGroup();
        }

        // ------------------------------------------------------------------ bowling

        private void DrawBowling()
        {
            EditorGUI.BeginDisabledGroup(bowling == null);
            GUILayout.Label("Run-up & delivery", EditorStyles.miniBoldLabel);
            if (Button("Pace Run-up (R-arm)")) Bowl(BowlingStyleAnim.RightArmFast);
            if (Button("Pace Run-up (L-arm)")) Bowl(BowlingStyleAnim.LeftArmFast);
            if (Button("Spin Off")) Bowl(BowlingStyleAnim.OffSpin);
            if (Button("Spin Leg")) Bowl(BowlingStyleAnim.LegSpin);
            if (Button("Yorker")) Bowl(BowlingStyleAnim.Yorker);
            if (Button("Bouncer")) Bowl(BowlingStyleAnim.Bouncer);
            if (Button("Slower Ball")) Bowl(BowlingStyleAnim.SlowerBall);
            if (Button("Cancel Delivery")) bowling?.CancelDelivery();
            if (Button("Return to Idle")) bowling?.ReturnToIdle();
            EditorGUI.EndDisabledGroup();
        }

        private void Bowl(BowlingStyleAnim style)
        {
            if (bowling == null) return;
            var start = bowling.transform.position + new Vector3(0, 0, -8f);
            var end = bowling.transform.position + new Vector3(0, 0, 0);
            bowling.Bowl(style, start, end, duration: 1.4f);
        }

        // ------------------------------------------------------------------ running

        private void DrawRunning()
        {
            EditorGUI.BeginDisabledGroup(running == null);
            GUILayout.Label("Running between wickets", EditorStyles.miniBoldLabel);
            if (Button("Jog")) RunTo(0.35f);
            if (Button("Run")) RunTo(0.6f);
            if (Button("Sprint")) RunTo(1f);
            if (Button("Turn Left")) running?.Turn(true);
            if (Button("Turn Right")) running?.Turn(false);
            if (Button("Reach Crease (ground bat)")) running?.ReachCrease();
            if (Button("Dive")) running?.Dive(Vector3.forward);
            if (Button("Recover")) running?.Recover();
            if (Button("Return to Idle")) running?.ReturnToIdle();
            EditorGUI.EndDisabledGroup();
        }

        private void RunTo(float intensity)
        {
            if (running == null) return;
            var target = running.transform.position + running.transform.forward * 20f;
            running.RunTo(target, intensity, carryingBat: true);
        }

        // ------------------------------------------------------------------ fielding

        private void DrawFielding()
        {
            EditorGUI.BeginDisabledGroup(fielding == null);
            GUILayout.Label("Fielding", EditorStyles.miniBoldLabel);
            if (Button("Idle")) fielding?.ReturnToIdle();
            if (Button("Alert")) { fielding?.SetBool("RunSpeed", true); } // placeholder
            if (Button("Sprint to ball")) { /* intercept driven by FieldingManager */ }

            GUILayout.Space(4f);
            GUILayout.Label("Catching", EditorStyles.miniBoldLabel);
            if (Button("Straight Catch")) FieldAnim(CatchingAnim.Straight);
            if (Button("High Catch")) FieldAnim(CatchingAnim.High);
            if (Button("Low Catch")) FieldAnim(CatchingAnim.Low);
            if (Button("Dive Forward Catch")) FieldAnim(CatchingAnim.DivingForward);
            if (Button("Dive Backward Catch")) FieldAnim(CatchingAnim.DivingBackward);
            if (Button("One-Handed Catch")) FieldAnim(CatchingAnim.OneHanded);
            if (Button("Two-Handed Catch")) FieldAnim(CatchingAnim.TwoHanded);
            if (Button("Overhead Catch")) FieldAnim(CatchingAnim.Overhead);
            if (Button("Reflex Catch")) FieldAnim(CatchingAnim.Reflex);

            GUILayout.Space(4f);
            GUILayout.Label("Throwing", EditorStyles.miniBoldLabel);
            if (Button("Underarm Throw")) ThrowAnim(ThrowingAnim.Underarm);
            if (Button("Overarm Throw")) ThrowAnim(ThrowingAnim.Overarm);
            if (Button("Sidearm Throw")) ThrowAnim(ThrowingAnim.Sidearm);
            if (Button("Quick Release")) ThrowAnim(ThrowingAnim.QuickRelease);
            if (Button("Long Distance")) ThrowAnim(ThrowingAnim.LongDistance);
            if (Button("Running Throw")) ThrowAnim(ThrowingAnim.Running);
            EditorGUI.EndDisabledGroup();
        }

        private void FieldAnim(CatchingAnim anim)
        {
            // Trigger a catch on the fielding controller if an animator parameter exists.
            if (fielding == null) return;
            fielding.SetTrigger("Catch");
        }

        private void ThrowAnim(ThrowingAnim anim)
        {
            if (fielding == null) return;
            var target = fielding.transform.position + fielding.transform.forward * 20f;
            fielding.RequestThrow(target, 24f);
        }

        // ------------------------------------------------------------------ wicketkeeping

        private void DrawWicketkeeping()
        {
            EditorGUI.BeginDisabledGroup(wicketkeeper == null);
            GUILayout.Label("Wicketkeeping", EditorStyles.miniBoldLabel);
            if (Button("Crouch")) wicketkeeper?.SetCrouch(false);
            if (Button("Deep Crouch")) wicketkeeper?.SetCrouch(true);
            if (Button("Ready")) wicketkeeper?.SetReady();
            if (Button("Move Left")) wicketkeeper?.MoveLateral(-1f);
            if (Button("Move Right")) wicketkeeper?.MoveLateral(1f);
            if (Button("Stop Moving")) wicketkeeper?.StopMoving();
            if (Button("Dive Left")) wicketkeeper?.Dive(true);
            if (Button("Dive Right")) wicketkeeper?.Dive(false);
            if (Button("Dive Forward")) wicketkeeper?.DiveForward();
            if (Button("Catch Behind")) wicketkeeper?.CatchBehind();
            if (Button("Stump")) wicketkeeper?.Stump(Vector3.zero);
            if (Button("Stand Up")) wicketkeeper?.StandUp();
            if (Button("Appeal")) wicketkeeper?.Appeal();
            if (Button("Celebrate Dismissal")) wicketkeeper?.CelebrateDismissal();
            EditorGUI.EndDisabledGroup();
        }

        // ------------------------------------------------------------------ umpire

        private void DrawUmpire()
        {
            EditorGUI.BeginDisabledGroup(umpire == null);
            GUILayout.Label("Umpire signals", EditorStyles.miniBoldLabel);
            if (Button("Out")) umpire?.Out();
            if (Button("Not Out")) umpire?.NotOut();
            if (Button("Four")) umpire?.Four();
            if (Button("Six")) umpire?.Six();
            if (Button("Wide")) umpire?.Wide();
            if (Button("No Ball")) umpire?.NoBall();
            if (Button("Dead Ball")) umpire?.DeadBall();
            if (Button("End of Over")) umpire?.EndOfOver();
            if (Button("Return to Idle")) umpire?.ReturnToIdle();
            EditorGUI.EndDisabledGroup();
        }

        // ------------------------------------------------------------------ celebrations

        private void DrawCelebrations()
        {
            EditorGUI.BeginDisabledGroup(celebration == null);
            GUILayout.Label("Celebrations", EditorStyles.miniBoldLabel);
            var celebs = new[] { CelebrationAnim.Normal, CelebrationAnim.Jumping, CelebrationAnim.FistPump, CelebrationAnim.ArmsRaised, CelebrationAnim.PointSky, CelebrationAnim.GroupCelebration, CelebrationAnim.TeamHug, CelebrationAnim.HighFive, CelebrationAnim.Wicket, CelebrationAnim.Catch, CelebrationAnim.Boundary, CelebrationAnim.Six, CelebrationAnim.Winning, CelebrationAnim.FinalOver };
            foreach (var c in celebs)
                if (Button(c.ToString())) celebration?.Celebrate(c);
            if (Button("Stop Celebrating")) celebration?.StopCelebrating();
            EditorGUI.EndDisabledGroup();
        }

        // ------------------------------------------------------------------ gestures

        private void DrawGestures()
        {
            EditorGUI.BeginDisabledGroup(batting == null && fielding == null);
            GUILayout.Label("Gestures", EditorStyles.miniBoldLabel);
            var gestures = new[] { GestureAnim.AdjustGloves, GestureAnim.TapBat, GestureAnim.LookToBowler, GestureAnim.CallRun, GestureAnim.Applaud, GestureAnim.Frustration, GestureAnim.Disappointment, GestureAnim.RaiseBat, GestureAnim.WalkBack, GestureAnim.InspectBall };
            foreach (var g in gestures)
                if (Button(g.ToString())) PlayGesture(g);
            EditorGUI.EndDisabledGroup();
        }

        private void PlayGesture(GestureAnim g)
        {
            // Gestures are played via the batting controller overlay where applicable.
            if (batting != null)
            {
                // Map common gestures to existing triggers where available.
                if (g == GestureAnim.TapBat) batting.GetType().GetMethod("PlayShot")?.Invoke(batting, new object[] { BattingShotAnim.BatTap, BattingHand.Right });
            }
        }

        // ------------------------------------------------------------------ role / debug

        private void DrawRoleAndDebug()
        {
            EditorGUI.BeginDisabledGroup(selectedController == null);
            GUILayout.Label("Role switching & debug", EditorStyles.miniBoldLabel);
            if (Button("Add Batting Controller")) selectedController.gameObject.AddComponent<CricketBattingAnimationController>();
            if (Button("Add Bowling Controller")) selectedController.gameObject.AddComponent<CricketBowlingAnimationController>();
            if (Button("Add Fielding Controller")) selectedController.gameObject.AddComponent<CricketFieldingAnimationController>();
            if (Button("Add Wicketkeeper Controller")) selectedController.gameObject.AddComponent<CricketWicketkeeperController>();
            if (Button("Add Running Controller")) selectedController.gameObject.AddComponent<CricketRunningController>();
            if (Button("Add Celebration Controller")) selectedController.gameObject.AddComponent<CricketCelebrationController>();
            if (Button("Add Umpire Controller")) selectedController.gameObject.AddComponent<CricketUmpireController>();
            if (Button("Add IK Controller")) selectedController.gameObject.AddComponent<CricketIKController>();
            if (Button("Add Bat IK")) selectedController.gameObject.AddComponent<CricketBatIK>();
            if (Button("Add Ball Interaction")) selectedController.gameObject.AddComponent<CricketBallInteraction>();

            GUILayout.Space(4f);
            if (Button("Add Debugger to Scene"))
            {
                if (FindObjectOfType<CricketAnimationDebugger>() == null)
                    new GameObject("CricketAnimationDebugger").AddComponent<CricketAnimationDebugger>();
            }
            EditorGUI.EndDisabledGroup();
        }

        private bool Button(string label)
        {
            return GUILayout.Button(label, GUILayout.Height(22f));
        }
    }
}

#endif
