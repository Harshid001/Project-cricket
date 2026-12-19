#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CricketGame.Animation.Editor
{
    public static class CricketAnimationSetup
    {
        private const string CustomAnimRoot = "Assets/_Cricket/CricketAnimation";
        private const string ControllersPath = CustomAnimRoot + "/AnimationControllers";

        [MenuItem("Tools/Cricket Animation/Setup Player Animators in Scene")]
        public static void SetupPlayerAnimatorsInScene()
        {
            // Find the match controller
            var matchController = UnityEngine.Object.FindAnyObjectByType<CricketGame.Gameplay.CricketStadiumMatchController>();
            if (matchController == null)
            {
                Debug.LogError("[CricketAnimationSetup] No CricketStadiumMatchController found in scene.");
                return;
            }

            // Load retargeted controllers
            var battingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllersPath + "/Cricket_Batting_Retargeted.controller");
            var bowlingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllersPath + "/Cricket_Bowling_Retargeted.controller");
            var fieldingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllersPath + "/Cricket_Fielding_Retargeted.controller");
            var wicketkeeperController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllersPath + "/Cricket_Wicketkeeper_Retargeted.controller");
            var runningController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllersPath + "/Cricket_Running_Retargeted.controller");
            var celebrationController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllersPath + "/Cricket_Celebrations_Retargeted.controller");

            if (battingController == null || bowlingController == null || fieldingController == null)
            {
                Debug.LogError("[CricketAnimationSetup] Retargeted controllers not found. Run 'Retarget Animation Pack to Custom Models' first.");
                return;
            }

            // Setup batter
            if (matchController.batter != null)
            {
                SetupAnimator(matchController.batter, battingController, CricketGame.Gameplay.Animation.PlayerRole.Batter);
            }

            // Setup bowler
            if (matchController.bowler != null)
            {
                SetupAnimator(matchController.bowler, bowlingController, CricketGame.Gameplay.Animation.PlayerRole.Bowler);
            }

            // Setup non-striker
            if (matchController.nonStriker != null)
            {
                SetupAnimator(matchController.nonStriker, battingController, CricketGame.Gameplay.Animation.PlayerRole.Batter);
            }

            // Setup fielding manager
            var fieldingManager = UnityEngine.Object.FindAnyObjectByType<CricketGame.Gameplay.Fielding.FieldingManager>();
            if (fieldingManager != null)
            {
                var fielders = fieldingManager.Fielders;
                foreach (var fielder in fielders)
                {
                    if (fielder != null)
                    {
                        var isKeeper = fielder.name.Contains("Keeper") || fielder.name.Contains("Wicketkeeper");
                        SetupAnimator(fielder.transform, isKeeper ? wicketkeeperController : fieldingController, 
                            isKeeper ? CricketGame.Gameplay.Animation.PlayerRole.Wicketkeeper : CricketGame.Gameplay.Animation.PlayerRole.Fielder);
                    }
                }
            }

            // Add integrator to match controller
            var integrator = matchController.GetComponent<CricketGame.Gameplay.Animation.CricketAnimationIntegrator>();
            if (integrator == null)
            {
                integrator = matchController.gameObject.AddComponent<CricketGame.Gameplay.Animation.CricketAnimationIntegrator>();
            }

            // Wire up references. Adapters live on the same object as the Animator (which may be the
            // nested FBX mesh under the placeholder parent), so search children too.
            var batterAdapter = matchController.batter != null ? matchController.batter.GetComponentInChildren<CricketGame.Gameplay.Animation.CricketAnimationAdapter>(true) : null;
            var bowlerAdapter = matchController.bowler != null ? matchController.bowler.GetComponentInChildren<CricketGame.Gameplay.Animation.CricketAnimationAdapter>(true) : null;
            var nonStrikerAdapter = matchController.nonStriker != null ? matchController.nonStriker.GetComponentInChildren<CricketGame.Gameplay.Animation.CricketAnimationAdapter>(true) : null;

            // Use SerializedObject to set private fields
            var so = new SerializedObject(integrator);
            SetProperty(so, "batterAdapter", batterAdapter);
            SetProperty(so, "bowlerAdapter", bowlerAdapter);
            SetProperty(so, "nonStrikerAdapter", nonStrikerAdapter);

            // Find fielder adapters. NOTE: fielders/keeper are spawned at runtime by FieldingManager,
            // so at edit time this list is usually empty — the runtime wiring in
            // CricketPlayerAppearanceApplier covers spawned fielders instead.
            if (fieldingManager != null && fieldingManager.Fielders.Count > 0)
            {
                var fielderAdapters = fieldingManager.Fielders
                    .Where(f => f != null)
                    .Select(f => f.GetComponent<CricketGame.Gameplay.Animation.CricketAnimationAdapter>())
                    .Where(a => a != null)
                    .ToArray();

                var fielderAdaptersProp = so.FindProperty("fielderAdapters");
                if (fielderAdaptersProp != null)
                {
                    fielderAdaptersProp.arraySize = fielderAdapters.Length;
                    for (int i = 0; i < fielderAdapters.Length; i++)
                    {
                        fielderAdaptersProp.GetArrayElementAtIndex(i).objectReferenceValue = fielderAdapters[i];
                    }
                }
            }

            SetProperty(so, "battingController", matchController.GetComponent<CricketGame.Gameplay.Batting.BattingController>());
            // NOTE: CricketAnimationIntegrator has no bowlingController field (it talks to the bowler
            // adapter directly) — do not add a SerializedObject write for one.
            SetProperty(so, "fieldingManager", fieldingManager);

            so.ApplyModifiedProperties();

            EditorUtility.SetDirty(matchController);
            Debug.Log("[CricketAnimationSetup] Player animators configured in scene.");
        }

        private static void SetProperty(SerializedObject so, string name, UnityEngine.Object value)
        {
            var prop = so.FindProperty(name);
            if (prop == null)
            {
                Debug.LogWarning($"[CricketAnimationSetup] Integrator has no field '{name}' — skipped.");
                return;
            }
            prop.objectReferenceValue = value;
        }

        private static void SetupAnimator(Transform playerTransform, RuntimeAnimatorController controller, CricketGame.Gameplay.Animation.PlayerRole role)
        {
            // The player transforms in the scene are placeholder parents; the FBX mesh with the real
            // Animator + humanoid avatar lives underneath (e.g. "Character Mesh").
            var animator = playerTransform.GetComponent<Animator>();
            var avatar = animator != null ? animator.avatar : null;

            if (animator == null)
            {
                var childAnimator = playerTransform.GetComponentInChildren<Animator>();
                if (childAnimator != null)
                {
                    animator = childAnimator;
                    avatar = childAnimator.avatar;
                }
            }

            if (animator == null)
                animator = playerTransform.gameObject.AddComponent<Animator>();

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Ensure a valid humanoid avatar is assigned
            if (animator.avatar == null || !animator.avatar.isValid)
            {
                if (avatar != null && avatar.isValid)
                    animator.avatar = avatar;
                else
                {
                    var fbxBoneAnimator = playerTransform.GetComponentInChildren<Animator>();
                    if (fbxBoneAnimator != null && fbxBoneAnimator.avatar != null && fbxBoneAnimator.avatar.isValid)
                        animator.avatar = fbxBoneAnimator.avatar;
                }
            }

            if (animator.avatar == null || !animator.avatar.isValid)
            {
                Debug.LogWarning($"[CricketAnimationSetup] {playerTransform.name}: no valid humanoid avatar found — clips with generic paths will still play, but verify the rig.");
            }

            // Add adapter to the SAME object as the Animator so RequireComponent/GetComponent resolve.
            var adapterHolder = animator.transform;
            var adapter = adapterHolder.GetComponent<CricketGame.Gameplay.Animation.CricketAnimationAdapter>();
            if (adapter == null)
                adapter = adapterHolder.gameObject.AddComponent<CricketGame.Gameplay.Animation.CricketAnimationAdapter>();

            adapter.SetRole(role);

            // Try to find procedural player for zero-lag swing
            var procedural = adapterHolder.GetComponent<global::CricketProceduralPlayer>();
            if (procedural == null)
                procedural = playerTransform.GetComponent<global::CricketProceduralPlayer>();
            if (procedural != null)
            {
                var so = new SerializedObject(adapter);
                so.FindProperty("proceduralPlayer").objectReferenceValue = procedural;
                so.ApplyModifiedProperties();
            }

            EditorUtility.SetDirty(playerTransform.gameObject);
            Debug.Log($"[CricketAnimationSetup] Configured {playerTransform.name} as {role} with {controller.name} (Animator on '{animator.transform.name}')");
        }

        [MenuItem("Tools/Cricket Animation/Clear Player Animators in Scene")]
        public static void ClearPlayerAnimatorsInScene()
        {
            var matchController = UnityEngine.Object.FindAnyObjectByType<CricketGame.Gameplay.CricketStadiumMatchController>();
            if (matchController == null) return;

            // Remove integrator
            var integrator = matchController.GetComponent<CricketGame.Gameplay.Animation.CricketAnimationIntegrator>();
            if (integrator != null)
                UnityEngine.Object.DestroyImmediate(integrator);

            // Clear animators and adapters from players
            ClearPlayer(matchController.batter);
            ClearPlayer(matchController.bowler);
            ClearPlayer(matchController.nonStriker);

            var fieldingManager = UnityEngine.Object.FindAnyObjectByType<CricketGame.Gameplay.Fielding.FieldingManager>();
            if (fieldingManager != null)
            {
                foreach (var fielder in fieldingManager.Fielders)
                {
                    ClearPlayer(fielder?.transform);
                }
            }

            Debug.Log("[CricketAnimationSetup] Cleared player animators from scene.");
        }

        private static void ClearPlayer(Transform playerTransform)
        {
            if (playerTransform == null) return;

            foreach (var animator in playerTransform.GetComponentsInChildren<Animator>(true))
                UnityEngine.Object.DestroyImmediate(animator);

            foreach (var adapter in playerTransform.GetComponentsInChildren<CricketGame.Gameplay.Animation.CricketAnimationAdapter>(true))
                UnityEngine.Object.DestroyImmediate(adapter);
        }

        [MenuItem("Tools/Cricket Animation/Validate Retargeted Controllers")]
        public static void ValidateRetargetedControllers()
        {
            var controllers = new[]
            {
                "Cricket_Batting_Retargeted.controller",
                "Cricket_Bowling_Retargeted.controller",
                "Cricket_Fielding_Retargeted.controller",
                "Cricket_Wicketkeeper_Retargeted.controller",
                "Cricket_Running_Retargeted.controller",
                "Cricket_Celebrations_Retargeted.controller",
                "Cricket_Umpire_Retargeted.controller"
            };

            bool allValid = true;
            foreach (var name in controllers)
            {
                var path = ControllersPath + "/" + name;
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (controller == null)
                {
                    Debug.LogError($"[Validation] Missing: {name}");
                    allValid = false;
                }
                else
                {
                    bool valid = controller.layers[0].stateMachine.states.Length > 0;
                    Debug.Log($"[Validation] {name}: {(valid ? "OK" : "EMPTY")} - {controller.layers[0].stateMachine.states.Length} states, {controller.parameters.Length} params");
                    if (!valid) allValid = false;
                }
            }

            // Check config
            var config = AssetDatabase.LoadAssetAtPath<CricketGame.Animation.CricketAnimationConfig>(CustomAnimRoot + "/ScriptableObjects/CricketAnimationConfig.asset");
            if (config != null)
            {
                Debug.Log($"[Validation] Config battingController: {(config.battingController != null ? "SET" : "NULL")}");
                Debug.Log($"[Validation] Config bowlingController: {(config.bowlingController != null ? "SET" : "NULL")}");
                Debug.Log($"[Validation] Config fieldingController: {(config.fieldingController != null ? "SET" : "NULL")}");
                Debug.Log($"[Validation] Config wicketkeeperController: {(config.wicketkeeperController != null ? "SET" : "NULL")}");
                Debug.Log($"[Validation] Config runningController: {(config.runningController != null ? "SET" : "NULL")}");
                Debug.Log($"[Validation] Config celebrationController: {(config.celebrationController != null ? "SET" : "NULL")}");
                Debug.Log($"[Validation] Config umpireController: {(config.umpireController != null ? "SET" : "NULL")}");
            }
            else
            {
                Debug.LogError("[Validation] CricketAnimationConfig not found!");
                allValid = false;
            }

            if (allValid)
                Debug.Log("[Validation] All controllers valid!");
            else
                Debug.LogError("[Validation] Some controllers have issues!");
        }
    }
}
#endif