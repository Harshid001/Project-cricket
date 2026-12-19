using System;
using System.Collections.Generic;
using UnityEngine;

namespace CricketGame.Gameplay.Fielding
{
    /// <summary>
    /// Spawns and directs the nine fielders plus the wicketkeeper for one fielding side.
    /// The manager owns placement (<see cref="FieldPlacements"/>), kit application and event
    /// aggregation; it makes no cricket-rule decisions. The match coordinator translates
    /// <see cref="CatchCompleted"/> into <c>DismissalType.Caught</c> and uses
    /// <see cref="LastThrower"/>/<see cref="LastThrowTarget"/> to evaluate run outs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FieldingManager : MonoBehaviour
    {
        // Boundary-save radius mirrors CricketDimensions.BoundaryRadius (68m) — saves are
        // attempted up to the rope, matching the boundary-crossing test.
        private static readonly float BoundarySaveRadius = CricketArena.Core.CricketDimensions.BoundaryRadius;
        private const float KeeperDepth = 12.2f;
        private const int RequiredFielderCount = 9;

        [Header("Spawning")]
        [Tooltip("Optional fielder prefab. When null, placeholder capsules are created.")]
        public FielderActor fielderPrefab;
        public Color fielderTint = new Color(0.85f, 0.35f, 0.2f, 1f);

        [Header("Field")]
        public FieldPreset preset = FieldPreset.Balanced;
        public Vector3 pitchCenter = Vector3.zero;

        [Tooltip("Optional keeper anchor. Defaults to pitchCenter + (0, 0, 12.2).")]
        public Transform keeperAnchor;

        [Header("Keeper identity")]
        [Tooltip("Optional wicketkeeper appearance (e.g. Elias_Okoro, role Wicketkeeper). The shared " +
            "asset is never mutated: the fielding team's kit is layered on as a read-only override.")]
        public CricketPlayerAppearance keeperAppearance;

        [Header("Humanoid outfielders")]
        [Tooltip("Optional appearances for the nine outfielders, cycled in slot order. Each is built as a " +
            "full humanoid rig with the fielding team's kit layered on as a read-only override. " +
            "When empty, placeholder capsules are spawned instead.")]
        public CricketPlayerAppearance[] fielderAppearances;

        [Header("Run-out targeting")]
        [Tooltip("The runner the fielders throw at when chasing run outs. Without a reference the actor falls back to the nearer stump end.")]
        public Transform vulnerableRunner;

        [Tooltip("The other runner's reference position (used to prefer the end where the vulnerable runner actually is).")]
        public Transform otherRunner;

        private readonly List<FielderActor> fielders = new List<FielderActor>();
        private readonly List<FielderActor> spawnedActors = new List<FielderActor>();
        private readonly List<GameObject> spawnedObjects = new List<GameObject>();

        private FielderActor keeper;
        private Material placeholderMaterial;
        private CricketBallActor trackedBall;
        private bool setupComplete;
        private FielderActor[] roster = Array.Empty<FielderActor>();

        public IReadOnlyList<FielderActor> Fielders => fielders;
        public FielderActor Keeper => keeper;
        public bool IsSetup => setupComplete;

        public FielderActor LastThrower { get; private set; }
        public FielderActor LastCatcher { get; private set; }
        public Vector3 LastThrowOrigin { get; private set; }
        public Vector3 LastThrowTarget { get; private set; }
        public Vector3 LastCatchPosition { get; private set; }

        /// <summary>A fielder completed a clean catch of a ball that had not bounced.</summary>
        public event Action<FielderActor> CatchCompleted;
        /// <summary>A fielder fumbled a gettable catch; the ball was deflected into play.</summary>
        public event Action<FielderActor> CatchDropped;
        /// <summary>A fielder released a throw toward a stump end (run-out evaluation inputs on LastThrower/LastThrowTarget).</summary>
        public event Action<FielderActor> ThrowCompleted;
        /// <summary>The ball crossed the boundary rope despite a fielder's save attempt.</summary>
        public event Action<FielderActor> BoundaryCrossed;
        /// <summary>The keeper collected a ball that was not a clean catch (dead ball / stumping decision for the coordinator).</summary>
        public event Action KeeperCollected;

        private void OnDestroy() => Teardown();

        // ------------------------------------------------------------------ setup

        /// <summary>(Re)spawn the fielding side for the given preset and kit.</summary>
        public void Setup(FieldPreset newPreset, CricketTeamUniform fieldingTeamKit)
        {
            preset = newPreset;
            Teardown();

            placeholderMaterial = CreatePlaceholderMaterial();

            List<FielderSlot> slots = FieldPlacements.Get(preset, pitchCenter);
            if (slots == null || slots.Count < RequiredFielderCount)
                slots = BuildFallbackSlots();

            for (int i = 0; i < RequiredFielderCount && i < slots.Count; i++)
            {
                FielderSlot slot = slots[i];
                CricketPlayerAppearance appearance = GetFielderAppearance(i);
                FielderActor fielder = SpawnFielder($"Fielder_{slot.RoleName}", appearance);
                Vector3 slotPosition = RaiseToRigHeight(slot.Position, appearance);
                // Spawn directly at the slot so the walk-in completes immediately instead of
                // marching across the pitch from the spawn origin.
                fielder.transform.position = slotPosition;
                Vector3 toPitch = new Vector3(pitchCenter.x - slotPosition.x, 0f, pitchCenter.z - slotPosition.z);
                if (toPitch.sqrMagnitude > 0.001f)
                    fielder.transform.rotation = Quaternion.LookRotation(toPitch.normalized, Vector3.up);
                fielder.SetFieldCenter(pitchCenter);
                fielder.AssignSlot(slotPosition, slot.RoleName);
                fielder.vulnerableRunner = vulnerableRunner;
                ApplyKit(fielder, fieldingTeamKit);
                fielders.Add(fielder);
            }

            keeper = SpawnFielder("Wicketkeeper", keeperAppearance);
            Vector3 keeperPos = RaiseToRigHeight(ResolveKeeperPosition(), keeperAppearance);
            keeper.transform.position = keeperPos;
            keeper.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            keeper.SetFieldCenter(pitchCenter);
            keeper.AssignSlot(keeperPos, "Wicketkeeper");
            keeper.ConfigureAsKeeper();
            keeper.vulnerableRunner = vulnerableRunner;
            ApplyKeeperAppearance(keeperAppearance, fieldingTeamKit);
            ApplyKit(keeper, fieldingTeamKit);

            HookEvents();
            setupComplete = true;
        }

        /// <summary>Destroy spawned actors and release any ball they were holding.</summary>
        public void Teardown()
        {
            UnhookEvents();

            foreach (FielderActor fielder in spawnedActors)
            {
                if (fielder == null) continue;
                fielder.ReleaseBall();
                if (spawnedObjects.Contains(fielder.gameObject))
                    Destroy(fielder.gameObject);
            }

            fielders.Clear();
            spawnedActors.Clear();
            spawnedObjects.Clear();
            keeper = null;
            LastThrower = null;
            LastCatcher = null;
            setupComplete = false;
        }

        private FielderActor SpawnFielder(string name)
        {
            GameObject instance;
            FielderActor fielder;

            if (fielderPrefab != null)
            {
                instance = Instantiate(fielderPrefab.gameObject, transform);
                fielder = instance.GetComponent<FielderActor>();
                if (fielder == null) fielder = instance.AddComponent<FielderActor>();
                spawnedObjects.Add(instance);
            }
            else
            {
                instance = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                instance.name = name;
                instance.transform.SetParent(transform, false);
                Collider collider = instance.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                instance.transform.localScale = new Vector3(0.55f, 1.15f, 0.55f);
                Renderer renderer = instance.GetComponent<Renderer>();
                if (renderer != null && placeholderMaterial != null) renderer.sharedMaterial = placeholderMaterial;
                fielder = instance.AddComponent<FielderActor>();
                spawnedObjects.Add(instance);
            }

            instance.name = name;
            spawnedActors.Add(fielder);
            return fielder;
        }

        /// <summary>Cycles the serialized humanoid appearance list for slot index <paramref name="index"/>.</summary>
        private CricketPlayerAppearance GetFielderAppearance(int index)
        {
            if (fielderAppearances == null || fielderAppearances.Length == 0) return null;
            return fielderAppearances[index % fielderAppearances.Length];
        }

        /// <summary>
        /// Slot positions are ground plane (y = 0); humanoid rigs stand on the ground when their
        /// root sits at -appearance.ModelWorldOffsetMeters.y (the applier counter-translates the
        /// model by that offset). Capsule placeholders stay on the ground plane.
        /// </summary>
        private static Vector3 RaiseToRigHeight(Vector3 slotPosition, CricketPlayerAppearance appearance)
        {
            if (appearance == null || appearance.HumanoidModelPrefab == null) return slotPosition;
            return new Vector3(slotPosition.x, -appearance.ModelWorldOffsetMeters.y, slotPosition.z);
        }

        private FielderActor SpawnFielder(string name, CricketPlayerAppearance appearance)
        {
            FielderActor fielder = SpawnFielder(name);
            if (appearance == null || appearance.HumanoidModelPrefab == null) return fielder;

            GameObject instance = fielder.gameObject;

            // Hide the capsule shell and restore unit scale so the humanoid rig builds clean
            // (the applier counter-scales its model against the parent's scale).
            foreach (Renderer placeholderRenderer in instance.GetComponentsInChildren<Renderer>())
                placeholderRenderer.enabled = false;
            instance.transform.localScale = Vector3.one;

            CricketPlayerAppearanceApplier applier = instance.AddComponent<CricketPlayerAppearanceApplier>();
            applier.ApplyAppearance(appearance);

            CricketProceduralPlayer procedural = instance.AddComponent<CricketProceduralPlayer>();
            procedural.Configure(false);

            // Bind the retargeted animator controller + CricketAnimationAdapter so the spawned
            // player is animated by the animation system (keeper gets the wicketkeeper controller).
            CricketGame.Gameplay.Animation.CricketAnimationRuntimeWiring.ConfigurePlayerAnimation(
                instance,
                name == "Wicketkeeper"
                    ? CricketGame.Gameplay.Animation.PlayerRole.Wicketkeeper
                    : CricketGame.Gameplay.Animation.PlayerRole.Fielder);

            // FielderActor.Awake cached its pose/socket before the model existed — refresh now.
            fielder.pose = procedural;
            fielder.RightHandSocket = fielder.transform.Find("Imported Humanoid Model") != null
                ? FindRightHandSocketIn(instance.transform)
                : null;
            return fielder;
        }

        private static Transform FindRightHandSocketIn(Transform root)
        {
            foreach (Transform child in root)
            {
                if (child.name.ToLowerInvariant().Contains("righthand")) return child;
                Transform nested = FindRightHandSocketIn(child);
                if (nested != null) return nested;
            }
            return null;
        }

        private Vector3 ResolveKeeperPosition()
        {
            if (keeperAnchor != null) return keeperAnchor.position;
            return new Vector3(pitchCenter.x, 0f, pitchCenter.z + KeeperDepth);
        }

        /// <summary>
        /// Gives the spawned keeper the named appearance (identity, keeper gloves/pads, body shape)
        /// with the fielding team's kit layered on as a read-only override. The appearance asset
        /// itself is never written to.
        /// </summary>
        private void ApplyKeeperAppearance(CricketPlayerAppearance appearance, CricketTeamUniform kit)
        {
            if (keeper == null || appearance == null) return;

            CricketPlayerAppearanceApplier applier = keeper.GetComponent<CricketPlayerAppearanceApplier>();
            if (applier == null) applier = keeper.gameObject.AddComponent<CricketPlayerAppearanceApplier>();
            applier.ApplyAppearance(appearance);
            if (kit != null) applier.ApplyTeamOverride(kit);
        }

        private void ApplyKit(FielderActor fielder, CricketTeamUniform kit)
        {
            if (fielder == null) return;

            CricketPlayerAppearanceApplier applier = fielder.GetComponent<CricketPlayerAppearanceApplier>();
            if (applier != null)
            {
                if (kit != null) applier.ApplyTeamOverride(kit);
                else applier.ClearTeamOverride();
                return;
            }

            Renderer renderer = fielder.GetComponentInChildren<Renderer>();
            if (renderer == null || fielderTint == Color.clear) return;

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            if (renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_BaseColor"))
                block.SetColor(Shader.PropertyToID("_BaseColor"), fielderTint);
            else
                block.SetColor(Shader.PropertyToID("_Color"), fielderTint);
            renderer.SetPropertyBlock(block);
        }

        private static Material CreatePlaceholderMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return shader != null ? new Material(shader) : null;
        }

        private List<FielderSlot> BuildFallbackSlots()
        {
            var slots = new List<FielderSlot>();
            for (int i = 0; i < RequiredFielderCount; i++)
            {
                float angle = (360f / RequiredFielderCount) * i * Mathf.Deg2Rad;
                float radius = 25f;
                slots.Add(new FielderSlot
                {
                    RoleName = $"Fielder{i + 1}",
                    Position = new Vector3(
                        pitchCenter.x + Mathf.Sin(angle) * radius,
                        0f,
                        pitchCenter.z + Mathf.Cos(angle) * radius)
                });
            }
            return slots;
        }

        // ------------------------------------------------------------------ match flow

        /// <summary>Call when the bowler starts the run-up: fielders reset flags and return toward their slots.</summary>
        public void NotifyDeliveryStarted(Vector3 ballStartPosition)
        {
            trackedBall = null;
            if (keeper != null) keeper.PrepareForDelivery();
            foreach (FielderActor fielder in fielders)
            {
                if (fielder == null) continue;
                fielder.PrepareForDelivery();
            }
        }

        /// <summary>
        /// Call the instant the bat contacts the ball. The ball's flat trajectory is linearly
        /// extrapolated: the fielder closest to that path is flagged to intercept; if the path
        /// exits the boundary-save radius instead, the fielder closest to the crossing point is
        /// flagged for a boundary save.
        /// </summary>
        public void NotifyBallHit(Vector3 exitVelocity)
        {
            if (trackedBall == null) return;
            NotifyBallHit(trackedBall, exitVelocity);
        }

        /// <summary>Explicit-ball overload of <see cref="NotifyBallHit(Vector3)"/>.</summary>
        public void NotifyBallHit(CricketBallActor ball, Vector3 exitVelocity)
        {
            if (ball == null) return;
            trackedBall = ball;

            Vector3 origin = ball.transform.position;
            Vector3 velocity = new Vector3(exitVelocity.x, 0f, exitVelocity.z);
            if (velocity.sqrMagnitude < 0.01f) return;
            Vector3 direction = velocity.normalized;

            // Boundary crossing: solve |origin + t*direction - center| = BoundarySaveRadius.
            Vector3 toOrigin = origin - pitchCenter;
            float b = Vector3.Dot(toOrigin, direction);
            float c = toOrigin.sqrMagnitude - BoundarySaveRadius * BoundarySaveRadius;
            float discriminant = b * b - c;
            bool crossesBoundary = discriminant >= 0f && (-b + Mathf.Sqrt(discriminant)) > 0f;

            if (crossesBoundary)
            {
                float t = -b + Mathf.Sqrt(discriminant);
                Vector3 crossingPoint = origin + direction * t;
                FielderActor saver = FindNearestFielder(crossingPoint, excludeKeeper: true);
                if (saver != null) saver.FlagBoundarySave(crossingPoint);
                return;
            }

            // Closest approach of the ray to each fielder decides who intercepts.
            FielderActor best = null;
            float bestDistance = float.MaxValue;
            Vector3 bestPoint = origin;

            foreach (FielderActor fielder in fielders)
            {
                if (fielder == null) continue;
                Vector3 fielderPosition = fielder.transform.position;
                Vector3 toFielder = fielderPosition - origin;
                float along = Vector3.Dot(toFielder, direction);
                if (along < 0f) along = 0f;
                Vector3 closest = origin + direction * along;
                float distance = Vector3.Distance(
                    new Vector3(closest.x, 0f, closest.z),
                    new Vector3(fielderPosition.x, 0f, fielderPosition.z));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = fielder;
                    bestPoint = closest;
                }
            }

            if (best != null) best.FlagIntercept(bestPoint);
        }

        /// <summary>Advance every fielder. Call once per frame while the ball is live.</summary>
        public void Tick(CricketBallActor ball)
        {
            if (!setupComplete) return;
            if (ball != null) trackedBall = ball;

            if (roster.Length != fielders.Count) roster = new FielderActor[fielders.Count];
            for (int i = 0; i < fielders.Count; i++) roster[i] = fielders[i];

            if (keeper != null)
            {
                keeper.vulnerableRunner = vulnerableRunner;
                keeper.Tick(ball, roster);
            }
            for (int i = 0; i < fielders.Count; i++)
            {
                if (fielders[i] != null)
                {
                    fielders[i].vulnerableRunner = vulnerableRunner;
                    fielders[i].Tick(ball, roster);
                }
            }
        }

        /// <summary>Snap every fielder (and the keeper) back to their assigned slots.</summary>
        public void ResetPositions()
        {
            if (keeper != null) keeper.ResetToSlot();
            foreach (FielderActor fielder in fielders)
            {
                if (fielder != null) fielder.ResetToSlot();
            }
        }

        private FielderActor FindNearestFielder(Vector3 point, bool excludeKeeper)
        {
            FielderActor best = null;
            float bestDistance = float.MaxValue;
            foreach (FielderActor fielder in fielders)
            {
                if (fielder == null) continue;
                if (excludeKeeper && ReferenceEquals(fielder, keeper)) continue;
                float distance = Vector3.Distance(fielder.transform.position, point);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = fielder;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ fielder event plumbing

        private void HookEvents()
        {
            if (keeper != null) HookActor(keeper);
            foreach (FielderActor fielder in fielders)
            {
                if (fielder != null) HookActor(fielder);
            }
        }

        private void UnhookEvents()
        {
            if (keeper != null) UnhookActor(keeper);
            foreach (FielderActor fielder in fielders)
            {
                if (fielder != null) UnhookActor(fielder);
            }
        }

        private void HookActor(FielderActor fielder)
        {
            fielder.Caught += HandleCaught;
            fielder.Drop += HandleDrop;
            fielder.Threw += HandleThrew;
            fielder.BoundaryCrossed += HandleBoundaryCrossed;
        }

        private void UnhookActor(FielderActor fielder)
        {
            fielder.Caught -= HandleCaught;
            fielder.Drop -= HandleDrop;
            fielder.Threw -= HandleThrew;
            fielder.BoundaryCrossed -= HandleBoundaryCrossed;
        }

        private void HandleCaught(FielderActor fielder)
        {
            LastCatcher = fielder;
            LastCatchPosition = fielder != null ? fielder.transform.position : Vector3.zero;

            if (ReferenceEquals(fielder, keeper))
            {
                // Clean catch behind the stumps (edged, not bounced) is a genuine catch;
                // otherwise the keeper simply collected the delivery.
                if (trackedBall != null && trackedBall.HasBeenHit && !trackedBall.HasTouchedGroundSinceHit)
                    CatchCompleted?.Invoke(fielder);
                else
                    KeeperCollected?.Invoke();
                return;
            }

            CatchCompleted?.Invoke(fielder);
        }

        private void HandleDrop(FielderActor fielder) => CatchDropped?.Invoke(fielder);

        private void HandleThrew(FielderActor fielder)
        {
            if (fielder == null) return;
            LastThrower = fielder;
            LastThrowOrigin = fielder.LastThrowOrigin;
            LastThrowTarget = fielder.LastThrowTarget;
            ThrowCompleted?.Invoke(fielder);
        }

        private void HandleBoundaryCrossed(FielderActor fielder) => BoundaryCrossed?.Invoke(fielder);
    }
}
