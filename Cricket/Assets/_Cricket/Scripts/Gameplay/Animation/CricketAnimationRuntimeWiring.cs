using UnityEngine;

namespace CricketGame.Gameplay.Animation
{
    /// <summary>
    /// Runtime counterpart of the editor-side CricketAnimationSetup: gives a player (typically a
    /// fielder or wicketkeeper spawned by FieldingManager, whose humanoid model only exists at
    /// runtime) an Animator bound to the retargeted controller from CricketAnimationConfig plus a
    /// CricketAnimationAdapter on the Animator's own GameObject. Edit-time scene players are wired
    /// by "Tools/Cricket Animation/Setup Player Animators in Scene"; this covers everything spawned
    /// during play.
    /// </summary>
    public static class CricketAnimationRuntimeWiring
    {
        /// <summary>
        /// Ensures <paramref name="playerRoot"/> (or its imported humanoid child) has a working
        /// Animator + adapter for <paramref name="role"/>. Returns the adapter, or null when the
        /// player has no Animator to drive (e.g. a capsule placeholder with no humanoid model).
        /// </summary>
        public static CricketAnimationAdapter ConfigurePlayerAnimation(GameObject playerRoot, PlayerRole role,
            RuntimeAnimatorController controllerOverride = null)
        {
            if (playerRoot == null) return null;

            Animator animator = playerRoot.GetComponent<Animator>();
            if (animator == null)
            {
                var child = playerRoot.GetComponentInChildren<Animator>();
                if (child != null) animator = child;
            }
            if (animator == null) return null; // no rig to drive — placeholder visuals only

            RuntimeAnimatorController controller = controllerOverride;
            if (controller == null)
            {
                var manager = CricketGame.Animation.CricketAnimationManager.Instance;
                var config = manager != null ? manager.Config : CricketGame.Animation.CricketAnimationConfig.GetActiveConfig();
                controller = ResolveController(config, role);
            }
            if (controller == null)
            {
                Debug.LogWarning($"[CricketAnimationRuntimeWiring] No controller available for role {role} on '{playerRoot.name}'.", playerRoot);
                return null;
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Imported players are driven as Generic (transform-path) rigs at runtime: the
            // converted clips animate this skeleton's bones directly, so the Humanoid avatar is
            // detached (after caching its rest skeleton for grounding). If an avatar stayed
            // attached the Humanoid Animator would ignore every transform curve and evaluate its
            // synthetic default pose instead.
            var applier = playerRoot.GetComponent<CricketPlayerAppearanceApplier>();
            if (applier == null) applier = playerRoot.GetComponentInParent<CricketPlayerAppearanceApplier>();
            if (applier == null) applier = animator.GetComponentInParent<CricketPlayerAppearanceApplier>();
            if (applier != null)
                applier.PrepareForGenericAnimation(animator);
            else if (animator.avatar != null)
                animator.avatar = null;

            // The adapter caches GetComponent<Animator>() in Awake, so it must live on the same
            // GameObject as the Animator.
            var adapter = animator.GetComponent<CricketAnimationAdapter>();
            if (adapter == null)
                adapter = animator.gameObject.AddComponent<CricketAnimationAdapter>();
            adapter.SetRole(role);

            return adapter;
        }

        private static RuntimeAnimatorController ResolveController(CricketGame.Animation.CricketAnimationConfig config, PlayerRole role)
        {
            if (config == null) return null;
            switch (role)
            {
                case PlayerRole.Batter: return config.battingController;
                case PlayerRole.Bowler: return config.bowlingController;
                case PlayerRole.Wicketkeeper: return config.wicketkeeperController;
                case PlayerRole.Umpire: return config.umpireController;
                default: return config.fieldingController;
            }
        }
    }
}
