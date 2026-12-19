#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CricketGame.Animation.Editor
{
    /// <summary>
    /// Builds the seven retargeted animator controllers consumed by CricketAnimationAdapter.
    /// Clips come from ClipConverter output (ConvertedClips, Mixamo-path generic clips for the
    /// custom FBX rigs), falling back to the original pack clips if conversion has not run yet.
    /// Parameter names/types mirror CricketAnimationAdapter's hashes exactly, and every controller
    /// gets a real transition graph (idle loop, trigger-driven actions, exit-time returns) so the
    /// runtime API in the adapter and CricketAnimationIntegrator works end-to-end.
    /// </summary>
    public static class CricketAnimationRetargeter
    {
        private const string AnimationPackRoot = "Assets/CricketAnimation";
        private const string CustomAnimRoot = "Assets/_Cricket/CricketAnimation";
        private const string ConvertedClipsRoot = CustomAnimRoot + "/ConvertedClips";
        private const string SourceModels = "Assets/_Cricket/Art/Characters/Players";
        private const string OutputControllers = CustomAnimRoot + "/AnimationControllers";
        private const string OutputAvatars = CustomAnimRoot + "/Rigs";

        [MenuItem("Tools/Cricket Animation/Retarget Animation Pack to Custom Models")]
        public static void RetargetAll()
        {
            EnsureFolders();

            var avatars = GetCustomPlayerAvatars();
            if (avatars.Count == 0)
            {
                Debug.LogError("[CricketAnimationRetargeter] No custom player avatars found. Run 'Build Humanoid Models & Avatars' first.");
                return;
            }

            Debug.Log($"[CricketAnimationRetargeter] Found {avatars.Count} custom player avatars.");

            var referenceAvatar = avatars.Values.First();
            if (referenceAvatar == null || !referenceAvatar.isValid)
            {
                Debug.LogError("[CricketAnimationRetargeter] Reference avatar is invalid.");
                return;
            }

            BuildRetargetedBattingController(referenceAvatar, avatars);
            BuildRetargetedBowlingController(referenceAvatar, avatars);
            BuildRetargetedFieldingController(referenceAvatar, avatars);
            BuildRetargetedWicketkeeperController(referenceAvatar, avatars);
            BuildRetargetedRunningController(referenceAvatar, avatars);
            BuildRetargetedCelebrationController(referenceAvatar, avatars);
            BuildRetargetedUmpireController(referenceAvatar, avatars);

            UpdateAnimationConfig();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CricketAnimationRetargeter] Retargeting complete!");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(OutputControllers))
                CreateFolderPath(OutputControllers);
            if (!AssetDatabase.IsValidFolder(OutputAvatars))
                CreateFolderPath(OutputAvatars);
        }

        private static void CreateFolderPath(string path)
        {
            var parts = path.Split('/');
            var current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static Dictionary<string, Avatar> GetCustomPlayerAvatars()
        {
            var avatars = new Dictionary<string, Avatar>();
            var fbxFiles = new[] { "Ayaan_Roy.fbx", "Kofi_Mensah.fbx", "Elias_Okoro.fbx" };

            foreach (var fbx in fbxFiles)
            {
                string fbxPath = SourceModels + "/" + fbx;
                var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null) continue;

                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                {
                    if (sub is Avatar avatar && avatar.isValid)
                    {
                        avatars[fbx.Replace(".fbx", "")] = avatar;
                        break;
                    }
                }
            }

            return avatars;
        }

        // ---------------------------------------------------------------------------------------------
        // Clip loading — prefers the converted (Mixamo-path) clips produced by ClipConverter,
        // falls back to the original pack clips with a warning.
        // ---------------------------------------------------------------------------------------------
        private static AnimationClip GetClip(string category, string clipName)
        {
            string convertedPath = $"{ConvertedClipsRoot}/{category}/{clipName}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(convertedPath);
            if (clip != null) return clip;

            string packPath = $"{AnimationPackRoot}/Animations/{category}/{clipName}.anim";
            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(packPath);
            if (clip != null)
                Debug.LogWarning($"[CricketAnimationRetargeter] Using un-converted pack clip for '{clipName}'. Run 'Tools/Cricket Animation/Convert Animation Clips to Custom Rigs' for correct rig paths.");
            return clip;
        }

        private static AnimationClip FindClip(string category, string nameContains)
        {
            string convertedPath = $"{ConvertedClipsRoot}/{category}";
            if (AssetDatabase.IsValidFolder(convertedPath))
            {
                var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { convertedPath });
                foreach (var guid in guids)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid));
                    if (clip != null && clip.name.Contains(nameContains)) return clip;
                }
            }

            string packPath = $"{AnimationPackRoot}/Animations/{category}";
            if (!AssetDatabase.IsValidFolder(packPath)) return null;
            var packGuids = AssetDatabase.FindAssets("t:AnimationClip", new[] { packPath });
            foreach (var guid in packGuids)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (clip != null && clip.name.Contains(nameContains)) return clip;
            }
            return null;
        }

        // ---------------------------------------------------------------------------------------------
        // Batting
        // ---------------------------------------------------------------------------------------------
        // BattingStance enum value -> stance clip (right-handed variants).
        private static readonly string[] StanceClipByIndex =
        {
            "Bat_Stance_Normal_RH",       // Normal = 0
            "Bat_Stance_Aggressive_RH",   // Aggressive = 1
            "Bat_Stance_Defensive_RH",    // Defensive = 2
            "Bat_Stance_Open_RH",         // Open = 3
            "Bat_Stance_Closed_RH",       // Closed = 4
            "Bat_Stance_HighBacklift_RH", // HighBacklift = 5
            "Bat_Stance_LowBacklift_RH",  // LowBacklift = 6
            "Bat_Stance_ReadyPos_RH",     // ReadyPos = 7
            "Bat_Stance_NervousIdle_RH",  // NervousIdle = 8
        };

        // ShotType (via adapter StyleIndexFor) -> shot clip. Explicit mapping — never cast,
        // gameplay ShotType has a different enum order.
        private static readonly string[] ShotClipByStyleIndex =
        {
            "Bat_Shot_Defensive_ForwardBlock_RH", // 0 Defence
            "Bat_Shot_FrontFoot_StraightDrive_RH",// 1 StraightDrive
            "Bat_Shot_CoverDrive_RH",             // 2 CoverDrive
            "Bat_Shot_PullShot_RH",               // 3 Pull
            "Bat_Shot_HookShot_RH",               // 4 Hook
            "Bat_Shot_SquareCut_RH",              // 5 Cut
            "Bat_Shot_BigSixHit_RH",              // 6 LoftedDrive
            "Bat_Shot_SweepShot_RH",              // 7 Sweep
            "Bat_Shot_Defensive_BackFootBlock_RH",// 8 LateDefence
        };

        private static void BuildRetargetedBattingController(Avatar referenceAvatar, Dictionary<string, Avatar> allAvatars)
        {
            string controllerPath = OutputControllers + "/Cricket_Batting_Retargeted.controller";
            var controller = CreateOrLoadController(controllerPath, "Cricket_Batting_Retargeted");

            AddParam(controller, "Speed", AnimatorControllerParameterType.Float);
            AddParam(controller, "Handedness", AnimatorControllerParameterType.Float);
            AddParam(controller, "StanceIndex", AnimatorControllerParameterType.Int);
            AddParam(controller, "IsReady", AnimatorControllerParameterType.Bool);
            AddParam(controller, "ShotTrigger", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "ShotStyle", AnimatorControllerParameterType.Int);
            AddParam(controller, "ShotAim", AnimatorControllerParameterType.Float);
            AddParam(controller, "ShotPower", AnimatorControllerParameterType.Float);
            AddParam(controller, "EnterStance", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "PlayShot", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "ReturnToStance", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "BatTap", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "Guard", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            // Idle loops Bat_Stance_Normal until the batter readies into a selected stance.
            var idleClip = GetClip("Batting", "Bat_Stance_Normal_RH");
            var idleState = AddState(rootStateMachine, "Idle", idleClip, new Vector3(0, 0, 0));
            if (idleState != null) idleState.writeDefaultValues = true;

            var stanceStates = new List<AnimatorState>();
            for (int i = 0; i < StanceClipByIndex.Length; i++)
            {
                var clip = GetClip("Batting", StanceClipByIndex[i]);
                if (clip == null) continue;
                var state = AddState(rootStateMachine, "Stance_" + StanceClipByIndex[i].Replace("Bat_Stance_", "").Replace("_RH", ""), clip,
                    new Vector3(200 + stanceStates.Count * 200, 0, 0));
                if (state == null) continue;
                stanceStates.Add(state);

                // Idle -> stance when ready + matching StanceIndex.
                var toStance = idleState.AddTransition(state);
                toStance.hasExitTime = false;
                toStance.duration = 0.15f;
                toStance.AddCondition(AnimatorConditionMode.If, 0f, "IsReady");
                toStance.AddCondition(AnimatorConditionMode.Equals, i, "StanceIndex");

                // Stance -> idle when no longer ready.
                var toIdle = state.AddTransition(idleState);
                toIdle.hasExitTime = false;
                toIdle.duration = 0.15f;
                toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsReady");
            }

            // Shots: PlayShot trigger + ShotStyle index, reachable from idle AND every stance
            // (the adapter can fire PlayShot in either phase). Tag "Shot" so IsPlayingShot works.
            var shotStates = new List<AnimatorState>();
            for (int i = 0; i < ShotClipByStyleIndex.Length; i++)
            {
                var clip = GetClip("Batting", ShotClipByStyleIndex[i]);
                if (clip == null) continue;
                var state = AddState(rootStateMachine, "Shot_" + ShotClipByStyleIndex[i].Replace("Bat_Shot_", "").Replace("_RH", ""), clip,
                    new Vector3(200 + shotStates.Count * 200, 250, 0));
                if (state == null) continue;
                state.tag = "Shot";
                shotStates.Add(state);

                var sources = new List<AnimatorState> { idleState };
                sources.AddRange(stanceStates);
                foreach (var src in sources)
                {
                    if (src == null) continue;
                    var trans = src.AddTransition(state);
                    trans.hasExitTime = false;
                    trans.duration = 0.08f;
                    trans.AddCondition(AnimatorConditionMode.If, 0f, "PlayShot");
                    trans.AddCondition(AnimatorConditionMode.Equals, i, "ShotStyle");
                }

                // Shot -> idle at clip end.
                var back = state.AddTransition(idleState);
                back.hasExitTime = true;
                back.exitTime = 0.95f;
                back.duration = 0.1f;
            }

            if (idleState != null)
                rootStateMachine.defaultState = idleState; // was null before — entry had no valid state

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CricketAnimationRetargeter] Built retargeted batting controller: {controllerPath} ({stanceStates.Count} stances, {shotStates.Count} shots)");
        }

        // ---------------------------------------------------------------------------------------------
        // Bowling
        // ---------------------------------------------------------------------------------------------
        private static void BuildRetargetedBowlingController(Avatar referenceAvatar, Dictionary<string, Avatar> allAvatars)
        {
            string controllerPath = OutputControllers + "/Cricket_Bowling_Retargeted.controller";
            var controller = CreateOrLoadController(controllerPath, "Cricket_Bowling_Retargeted");

            AddParam(controller, "Speed", AnimatorControllerParameterType.Float);
            AddParam(controller, "MoveX", AnimatorControllerParameterType.Float);
            AddParam(controller, "MoveZ", AnimatorControllerParameterType.Float);
            AddParam(controller, "IsSprinting", AnimatorControllerParameterType.Bool);
            AddParam(controller, "DeliveryType", AnimatorControllerParameterType.Int);
            AddParam(controller, "BowlTrigger", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "BowlingStyle", AnimatorControllerParameterType.Int);
            AddParam(controller, "RunUpDuration", AnimatorControllerParameterType.Float);
            AddParam(controller, "StartRunUp", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "ReturnToMark", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            // Idle at the mark (fast-bowler idle loop).
            var idleState = AddState(rootStateMachine, "BowlerIdle", GetClip("Bowling", "Bowl_Fast_Idle"), new Vector3(0, 0, 0));

            // Run-up: StartRunUp trigger -> run-up cycle, tagged "RunUp" so IsInRunUp works.
            var runUpState = AddState(rootStateMachine, "RunUp", GetClip("Bowling", "Bowl_Fast_MediumRunup"), new Vector3(250, 0, 0));
            if (runUpState != null)
            {
                runUpState.tag = "RunUp";
                if (idleState != null)
                {
                    var t = idleState.AddTransition(runUpState);
                    t.hasExitTime = false;
                    t.duration = 0.1f;
                    t.AddCondition(AnimatorConditionMode.If, 0f, "StartRunUp");
                }

                // Delivery stride at the end of the run-up; style 1 = spin delivery.
                var deliveryState = AddState(rootStateMachine, "Delivery_Fast", GetClip("Bowling", "Bowl_Fast_BallRelease"), new Vector3(500, 0, 0));
                if (deliveryState != null)
                {
                    var t = runUpState.AddTransition(deliveryState);
                    t.hasExitTime = true;
                    t.exitTime = 1.0f;
                    t.duration = 0.05f;
                    t.AddCondition(AnimatorConditionMode.Equals, 0, "BowlingStyle");

                    var followThrough = AddState(rootStateMachine, "FollowThrough", GetClip("Bowling", "Bowl_Fast_FollowThrough"), new Vector3(750, 0, 0));
                    if (followThrough != null)
                    {
                        var ft = deliveryState.AddTransition(followThrough);
                        ft.hasExitTime = true;
                        ft.exitTime = 0.95f;
                        ft.duration = 0.1f;
                        AddReturnToIdle(followThrough, idleState, 0.95f);
                    }
                    AddReturnToIdle(deliveryState, idleState, 0.95f); // fallback if follow-through clip missing
                }

                var spinDelivery = AddState(rootStateMachine, "Delivery_Spin", GetClip("Bowling", "Bowl_Spin_FingerSpin"), new Vector3(500, 200, 0));
                if (spinDelivery != null)
                {
                    var t = runUpState.AddTransition(spinDelivery);
                    t.hasExitTime = true;
                    t.exitTime = 1.0f;
                    t.duration = 0.05f;
                    t.AddCondition(AnimatorConditionMode.Equals, 1, "BowlingStyle");
                    AddReturnToIdle(spinDelivery, idleState, 0.95f);
                }
            }

            // Return to mark / idle triggers.
            var returnState = AddState(rootStateMachine, "ReturnToMark", GetClip("Bowling", "Bowl_Fast_ReturnToMark"), new Vector3(250, 250, 0));
            if (returnState != null && idleState != null)
            {
                var t = idleState.AddTransition(returnState);
                t.hasExitTime = false;
                t.duration = 0.1f;
                t.AddCondition(AnimatorConditionMode.If, 0f, "ReturnToMark");
                AddReturnToIdle(returnState, idleState, 0.95f);
            }
            if (idleState != null)
            {
                // Safety: any-time reset.
                AddReturnToIdleTransition(rootStateMachine, idleState);
            }

            if (idleState != null)
                rootStateMachine.defaultState = idleState;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CricketAnimationRetargeter] Built retargeted bowling controller: {controllerPath}");
        }

        // ---------------------------------------------------------------------------------------------
        // Fielding
        // ---------------------------------------------------------------------------------------------
        private static void BuildRetargetedFieldingController(Avatar referenceAvatar, Dictionary<string, Avatar> allAvatars)
        {
            string controllerPath = OutputControllers + "/Cricket_Fielding_Retargeted.controller";
            var controller = CreateOrLoadController(controllerPath, "Cricket_Fielding_Retargeted");

            AddParam(controller, "RunSpeed", AnimatorControllerParameterType.Float);
            AddParam(controller, "ThrowSpeed", AnimatorControllerParameterType.Float);
            AddParam(controller, "Throw", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "Catch", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "Dive", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            var idleState = AddState(rootStateMachine, "Idle", GetClip("Fielding", "Field_IdleStance"), new Vector3(0, 0, 0));
            var runState = AddState(rootStateMachine, "Run", GetClip("Running", "Run_Normal"), new Vector3(250, 0, 0));
            var sprintState = AddState(rootStateMachine, "Sprint", GetClip("Running", "Run_FastSprint"), new Vector3(500, 0, 0));

            if (idleState != null && runState != null)
            {
                var go = idleState.AddTransition(runState);
                go.hasExitTime = false;
                go.duration = 0.15f;
                go.AddCondition(AnimatorConditionMode.Greater, 0.1f, "RunSpeed");

                var back = runState.AddTransition(idleState);
                back.hasExitTime = false;
                back.duration = 0.15f;
                back.AddCondition(AnimatorConditionMode.Less, 0.1f, "RunSpeed");
            }
            if (runState != null && sprintState != null)
            {
                var up = runState.AddTransition(sprintState);
                up.hasExitTime = false;
                up.duration = 0.15f;
                up.AddCondition(AnimatorConditionMode.Greater, 4.5f, "RunSpeed");

                var down = sprintState.AddTransition(runState);
                down.hasExitTime = false;
                down.duration = 0.15f;
                down.AddCondition(AnimatorConditionMode.Less, 4.5f, "RunSpeed");
            }

            // Triggered actions, each returning to idle at clip end.
            var catchState = AddState(rootStateMachine, "Catch", GetClip("Catching", "Catch_Straightforward"), new Vector3(0, 250, 0));
            AddTriggerAction(idleState, catchState, "Catch");
            AddTriggerAction(runState, catchState, "Catch");
            AddReturnToIdle(catchState, idleState, 0.95f);

            var throwState = AddState(rootStateMachine, "Throw", GetClip("Throwing", "Throw_Overarm"), new Vector3(250, 250, 0));
            AddTriggerAction(idleState, throwState, "Throw");
            AddTriggerAction(runState, throwState, "Throw");
            AddTriggerAction(sprintState, throwState, "Throw");
            AddReturnToIdle(throwState, idleState, 0.95f);

            var diveState = AddState(rootStateMachine, "Dive", GetClip("Catching", "Catch_DivingForward"), new Vector3(500, 250, 0));
            AddTriggerAction(idleState, diveState, "Dive");
            AddTriggerAction(runState, diveState, "Dive");
            AddTriggerAction(sprintState, diveState, "Dive");
            AddReturnToIdle(diveState, idleState, 0.95f);

            if (idleState != null)
            {
                AddReturnToIdleTransition(rootStateMachine, idleState);
                rootStateMachine.defaultState = idleState;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CricketAnimationRetargeter] Built retargeted fielding controller: {controllerPath}");
        }

        // ---------------------------------------------------------------------------------------------
        // Wicketkeeper
        // ---------------------------------------------------------------------------------------------
        private static void BuildRetargetedWicketkeeperController(Avatar referenceAvatar, Dictionary<string, Avatar> allAvatars)
        {
            string controllerPath = OutputControllers + "/Cricket_Wicketkeeper_Retargeted.controller";
            var controller = CreateOrLoadController(controllerPath, "Cricket_Wicketkeeper_Retargeted");

            AddParam(controller, "DeepCrouch", AnimatorControllerParameterType.Bool);
            AddParam(controller, "Stumping", AnimatorControllerParameterType.Bool);
            AddParam(controller, "KeeperDirection", AnimatorControllerParameterType.Float);
            AddParam(controller, "Dive", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "Catch", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "Stump", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "StandUp", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            var crouchState = AddState(rootStateMachine, "Crouch", GetClip("Wicketkeeping", "WK_NormalCrouch"), new Vector3(0, 0, 0));
            var deepCrouchState = AddState(rootStateMachine, "DeepCrouch", GetClip("Wicketkeeping", "WK_DeepCrouch"), new Vector3(250, 0, 0));
            var readyState = AddState(rootStateMachine, "Ready", GetClip("Wicketkeeping", "WK_ReadyStance"), new Vector3(500, 0, 0));

            if (crouchState != null && deepCrouchState != null)
            {
                var down = crouchState.AddTransition(deepCrouchState);
                down.hasExitTime = false;
                down.duration = 0.15f;
                down.AddCondition(AnimatorConditionMode.If, 0f, "DeepCrouch");

                var up = deepCrouchState.AddTransition(crouchState);
                up.hasExitTime = false;
                up.duration = 0.15f;
                up.AddCondition(AnimatorConditionMode.IfNot, 0f, "DeepCrouch");
            }

            // Triggered keeper actions return to crouch at clip end.
            var catchState = AddState(rootStateMachine, "CatchBehind", GetClip("Wicketkeeping", "WK_CatchBehindStumps"), new Vector3(0, 250, 0));
            AddTriggerAction(crouchState, catchState, "Catch");
            AddTriggerAction(deepCrouchState, catchState, "Catch");
            AddReturnToIdle(catchState, crouchState, 0.95f);

            // KeeperDirection: -1 left, 0 forward, 1 right.
            var diveLeft = AddState(rootStateMachine, "DiveLeft", GetClip("Wicketkeeping", "WK_DiveLeft"), new Vector3(0, 500, 0));
            var diveForward = AddState(rootStateMachine, "DiveForward", GetClip("Wicketkeeping", "WK_DiveForward"), new Vector3(250, 500, 0));
            var diveRight = AddState(rootStateMachine, "DiveRight", GetClip("Wicketkeeping", "WK_DiveRight"), new Vector3(500, 500, 0));
            // KeeperDirection is a float in the adapter; floats only support Greater/Less conditions,
            // so pick the dive with range checks: < -0.5 left, -0.5..0.5 forward, > 0.5 right.
            var diveTargets = new[] { (diveLeft, -1f), (diveForward, 0f), (diveRight, 1f) };
            foreach (var pair in diveTargets)
            {
                var state = pair.Item1;
                if (state == null) continue;
                foreach (var src in new[] { crouchState, deepCrouchState })
                {
                    if (src == null) continue;
                    var t = src.AddTransition(state);
                    t.hasExitTime = false;
                    t.duration = 0.08f;
                    t.AddCondition(AnimatorConditionMode.If, 0f, "Dive");
                    if (pair.Item2 < 0f)
                        t.AddCondition(AnimatorConditionMode.Less, -0.5f, "KeeperDirection");
                    else if (pair.Item2 > 0f)
                        t.AddCondition(AnimatorConditionMode.Greater, 0.5f, "KeeperDirection");
                    else
                    {
                        t.AddCondition(AnimatorConditionMode.Greater, -0.5f, "KeeperDirection");
                        t.AddCondition(AnimatorConditionMode.Less, 0.5f, "KeeperDirection");
                    }
                }
                AddReturnToIdle(state, crouchState, 0.95f);
            }

            var stumpState = AddState(rootStateMachine, "StumpingAction", GetClip("Wicketkeeping", "WK_StumpingAction"), new Vector3(0, 750, 0));
            AddTriggerAction(crouchState, stumpState, "Stump");
            AddTriggerAction(deepCrouchState, stumpState, "Stump");
            AddReturnToIdle(stumpState, crouchState, 0.95f);

            var standUpState = AddState(rootStateMachine, "StandingUp", GetClip("Wicketkeeping", "WK_StandingUp"), new Vector3(250, 750, 0));
            AddTriggerAction(crouchState, standUpState, "StandUp");
            AddReturnToIdle(standUpState, crouchState, 0.95f);

            // Ready stance: crouched by default, stands into Ready when not deep-crouched and not
            // stumping, returns to crouch when Stumping engages.
            if (readyState != null && crouchState != null)
            {
                var toReady = crouchState.AddTransition(readyState);
                toReady.hasExitTime = false;
                toReady.duration = 0.15f;
                toReady.AddCondition(AnimatorConditionMode.IfNot, 0f, "DeepCrouch");
                toReady.AddCondition(AnimatorConditionMode.If, 0f, "Stumping");

                var toCrouch = readyState.AddTransition(crouchState);
                toCrouch.hasExitTime = false;
                toCrouch.duration = 0.15f;
                toCrouch.AddCondition(AnimatorConditionMode.IfNot, 0f, "Stumping");
            }

            if (crouchState != null)
                rootStateMachine.defaultState = crouchState;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CricketAnimationRetargeter] Built retargeted wicketkeeper controller: {controllerPath}");
        }

        // ---------------------------------------------------------------------------------------------
        // Running (between-wickets / non-striker)
        // ---------------------------------------------------------------------------------------------
        private static void BuildRetargetedRunningController(Avatar referenceAvatar, Dictionary<string, Avatar> allAvatars)
        {
            string controllerPath = OutputControllers + "/Cricket_Running_Retargeted.controller";
            var controller = CreateOrLoadController(controllerPath, "Cricket_Running_Retargeted");

            AddParam(controller, "RunSpeed", AnimatorControllerParameterType.Float);
            AddParam(controller, "CarryingBat", AnimatorControllerParameterType.Bool);
            AddParam(controller, "TurnLeft", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "TurnRight", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "GroundBat", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "Dive", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "Recover", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            var idleState = AddState(rootStateMachine, "Idle", GetClip("Idle", "Idle_Standing"), new Vector3(0, 0, 0));
            var runState = AddState(rootStateMachine, "Run", GetClip("Running", "Run_Normal"), new Vector3(250, 0, 0));
            var sprintState = AddState(rootStateMachine, "Sprint", GetClip("Running", "Run_FastSprint"), new Vector3(500, 0, 0));
            var withBatState = AddState(rootStateMachine, "RunWithBat", GetClip("Running", "Run_CarryingBat"), new Vector3(250, 250, 0));

            if (idleState != null && runState != null)
            {
                var go = idleState.AddTransition(runState);
                go.hasExitTime = false;
                go.duration = 0.15f;
                go.AddCondition(AnimatorConditionMode.Greater, 0.1f, "RunSpeed");

                var back = runState.AddTransition(idleState);
                back.hasExitTime = false;
                back.duration = 0.15f;
                back.AddCondition(AnimatorConditionMode.Less, 0.1f, "RunSpeed");
            }
            if (runState != null && sprintState != null)
            {
                var up = runState.AddTransition(sprintState);
                up.hasExitTime = false;
                up.duration = 0.15f;
                up.AddCondition(AnimatorConditionMode.Greater, 4.5f, "RunSpeed");

                var down = sprintState.AddTransition(runState);
                down.hasExitTime = false;
                down.duration = 0.15f;
                down.AddCondition(AnimatorConditionMode.Less, 4.5f, "RunSpeed");
            }
            if (runState != null && withBatState != null)
            {
                var on = runState.AddTransition(withBatState);
                on.hasExitTime = false;
                on.duration = 0.15f;
                on.AddCondition(AnimatorConditionMode.If, 0f, "CarryingBat");

                var off = withBatState.AddTransition(runState);
                off.hasExitTime = false;
                off.duration = 0.15f;
                off.AddCondition(AnimatorConditionMode.IfNot, 0f, "CarryingBat");
            }

            var diveState = AddState(rootStateMachine, "Dive", GetClip("Running", "Run_DiveToCrease"), new Vector3(0, 500, 0));
            AddTriggerAction(runState, diveState, "Dive");
            AddTriggerAction(sprintState, diveState, "Dive");
            var recoverState = AddState(rootStateMachine, "Recover", GetClip("Running", "Run_RecoverFromGround"), new Vector3(250, 500, 0));
            if (diveState != null && recoverState != null)
            {
                var rec = diveState.AddTransition(recoverState);
                rec.hasExitTime = true;
                rec.exitTime = 0.95f;
                rec.duration = 0.1f;
                rec.AddCondition(AnimatorConditionMode.If, 0f, "Recover");
            }
            AddReturnToIdle(diveState, idleState, 0.95f);
            AddReturnToIdle(recoverState, idleState, 0.95f);

            var turnLeft = AddState(rootStateMachine, "TurnLeft", GetClip("Running", "Run_TurnLeft"), new Vector3(500, 500, 0));
            var turnRight = AddState(rootStateMachine, "TurnRight", GetClip("Running", "Run_TurnRight"), new Vector3(750, 500, 0));
            AddTriggerAction(runState, turnLeft, "TurnLeft");
            AddTriggerAction(runState, turnRight, "TurnRight");
            AddReturnToIdle(turnLeft, runState, 0.95f);
            AddReturnToIdle(turnRight, runState, 0.95f);

            var groundBat = AddState(rootStateMachine, "GroundBat", GetClip("Running", "Run_GroundBat"), new Vector3(1000, 500, 0));
            AddTriggerAction(runState, groundBat, "GroundBat");
            AddReturnToIdle(groundBat, runState, 0.95f);

            if (idleState != null)
            {
                AddReturnToIdleTransition(rootStateMachine, idleState);
                rootStateMachine.defaultState = idleState;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CricketAnimationRetargeter] Built retargeted running controller: {controllerPath}");
        }

        // ---------------------------------------------------------------------------------------------
        // Celebrations
        // ---------------------------------------------------------------------------------------------
        // CelebrationType int -> clip.
        private static readonly string[] CelebrationClipByType =
        {
            "Celebrate_Normal",    // 0
            "Celebrate_Six",       // 1
            "Celebrate_Wicket",    // 2
            "Celebrate_Catch",     // 3
            "Celebrate_Boundary",  // 4
            "Celebrate_HighFive",  // 5
            "Celebrate_FistPump",  // 6
            "Celebrate_ArmsRaised",// 7
            "Celebrate_Jumping",   // 8
        };

        private static void BuildRetargetedCelebrationController(Avatar referenceAvatar, Dictionary<string, Avatar> allAvatars)
        {
            string controllerPath = OutputControllers + "/Cricket_Celebrations_Retargeted.controller";
            var controller = CreateOrLoadController(controllerPath, "Cricket_Celebrations_Retargeted");

            AddParam(controller, "CelebrationType", AnimatorControllerParameterType.Int);
            AddParam(controller, "GroupIndex", AnimatorControllerParameterType.Int);
            AddParam(controller, "Celebrate", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            var idleState = AddState(rootStateMachine, "Idle", GetClip("Idle", "Idle_Standing"), new Vector3(0, 0, 0));

            for (int i = 0; i < CelebrationClipByType.Length; i++)
            {
                var clip = GetClip("Celebrations", CelebrationClipByType[i]);
                if (clip == null) continue;
                var state = AddState(rootStateMachine, CelebrationClipByType[i], clip, new Vector3(250 + i * 200, 250, 0));
                if (state == null) continue;
                AddTriggerAction(idleState, state, "Celebrate", ("CelebrationType", i));
                AddReturnToIdle(state, idleState, 0.95f);
            }

            if (idleState != null)
            {
                AddReturnToIdleTransition(rootStateMachine, idleState);
                rootStateMachine.defaultState = idleState;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CricketAnimationRetargeter] Built retargeted celebration controller: {controllerPath}");
        }

        // ---------------------------------------------------------------------------------------------
        // Umpire
        // ---------------------------------------------------------------------------------------------
        // SignalType int -> clip.
        private static readonly string[] UmpireSignalClipByType =
        {
            "Umpire_Signal_Out",       // 0
            "Umpire_Signal_NotOut",    // 1
            "Umpire_Signal_WideBall",  // 2
            "Umpire_Signal_NoBall",    // 3
            "Umpire_Signal_FourRuns",  // 4
            "Umpire_Signal_SixRuns",   // 5
            "Umpire_Signal_OneRun",    // 6
            "Umpire_Signal_LegBye",    // 7
            "Umpire_Signal_Bye",       // 8
            "Umpire_Signal_DeadBall",  // 9
            "Umpire_Signal_ShortRun",  // 10
            "Umpire_Signal_NewBall",   // 11
            "Umpire_Signal_EndOfOver", // 12
            "Umpire_Signal_DrinkBreak",// 13
        };

        private static void BuildRetargetedUmpireController(Avatar referenceAvatar, Dictionary<string, Avatar> allAvatars)
        {
            string controllerPath = OutputControllers + "/Cricket_Umpire_Retargeted.controller";
            var controller = CreateOrLoadController(controllerPath, "Cricket_Umpire_Retargeted");

            AddParam(controller, "SignalType", AnimatorControllerParameterType.Int);
            AddParam(controller, "Signal", AnimatorControllerParameterType.Trigger);
            AddParam(controller, "ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            var idleState = AddState(rootStateMachine, "Idle", GetClip("Idle", "Idle_Standing"), new Vector3(0, 0, 0));

            for (int i = 0; i < UmpireSignalClipByType.Length; i++)
            {
                var clip = GetClip("Gestures", UmpireSignalClipByType[i]);
                if (clip == null) continue;
                var state = AddState(rootStateMachine, UmpireSignalClipByType[i], clip, new Vector3(250 + i * 200, 250, 0));
                if (state == null) continue;
                AddTriggerAction(idleState, state, "Signal", ("SignalType", i));
                AddReturnToIdle(state, idleState, 0.95f);
            }

            if (idleState != null)
            {
                AddReturnToIdleTransition(rootStateMachine, idleState);
                rootStateMachine.defaultState = idleState;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CricketAnimationRetargeter] Built retargeted umpire controller: {controllerPath}");
        }

        // ---------------------------------------------------------------------------------------------
        // Controller helpers
        // ---------------------------------------------------------------------------------------------
        private static AnimatorController CreateOrLoadController(string path, string name)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing != null)
            {
                ClearController(existing);
                return existing;
            }
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        private static void ClearController(AnimatorController controller)
        {
            controller.parameters = new AnimatorControllerParameter[0];
            controller.layers[0].stateMachine.states = new ChildAnimatorState[0];
            controller.layers[0].stateMachine.anyStateTransitions = new AnimatorStateTransition[0];
            controller.layers[0].stateMachine.entryTransitions = new AnimatorTransition[0];
        }

        private static void AddParam(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            if (controller.parameters.Any(p => p.name == name)) return;
            controller.AddParameter(name, type);
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 position)
        {
            if (clip == null)
            {
                Debug.LogWarning($"[CricketAnimationRetargeter] Missing clip for state '{name}' — state skipped.");
                return null;
            }

            var state = sm.AddState(name, position);
            state.motion = clip;
            state.writeDefaultValues = true;
            state.iKOnFeet = true;
            return state;
        }

        // Trigger-driven one-shot: from -> to on a trigger (optionally gated by an int Equals condition).
        private static void AddTriggerAction(AnimatorState from, AnimatorState to, string trigger, (string name, int value)? intCondition = null)
        {
            if (from == null || to == null) return;
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0.08f;
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            if (intCondition.HasValue)
                t.AddCondition(AnimatorConditionMode.Equals, intCondition.Value.value, intCondition.Value.name);
        }

        // Exit-time return transition: to -> idle.
        private static void AddReturnToIdle(AnimatorState from, AnimatorState idle, float exitTime)
        {
            if (from == null || idle == null) return;
            var t = from.AddTransition(idle);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = 0.1f;
        }

        // Any-state safety net: ReturnToIdle trigger sends the machine home from anywhere.
        private static void AddReturnToIdleTransition(AnimatorStateMachine sm, AnimatorState idle)
        {
            if (sm == null || idle == null) return;
            var t = sm.AddAnyStateTransition(idle);
            t.hasExitTime = false;
            t.duration = 0.1f;
            t.AddCondition(AnimatorConditionMode.If, 0f, "ReturnToIdle");
        }

        private static void UpdateAnimationConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<CricketAnimationConfig>(CustomAnimRoot + "/ScriptableObjects/CricketAnimationConfig.asset");
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<CricketAnimationConfig>();
                string configPath = CustomAnimRoot + "/ScriptableObjects/CricketAnimationConfig.asset";
                if (!AssetDatabase.IsValidFolder(CustomAnimRoot + "/ScriptableObjects"))
                    CreateFolderPath(CustomAnimRoot + "/ScriptableObjects");
                AssetDatabase.CreateAsset(config, configPath);
            }

            config.battingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OutputControllers + "/Cricket_Batting_Retargeted.controller");
            config.bowlingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OutputControllers + "/Cricket_Bowling_Retargeted.controller");
            config.fieldingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OutputControllers + "/Cricket_Fielding_Retargeted.controller");
            config.wicketkeeperController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OutputControllers + "/Cricket_Wicketkeeper_Retargeted.controller");
            config.runningController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OutputControllers + "/Cricket_Running_Retargeted.controller");
            config.celebrationController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OutputControllers + "/Cricket_Celebrations_Retargeted.controller");
            config.umpireController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OutputControllers + "/Cricket_Umpire_Retargeted.controller");

            EditorUtility.SetDirty(config);
            Debug.Log("[CricketAnimationRetargeter] Updated CricketAnimationConfig with retargeted controllers.");
        }
    }
}
#endif
