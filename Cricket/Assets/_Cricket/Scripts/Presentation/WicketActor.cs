using System;
using System.Collections.Generic;
using CricketGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CricketGame.Presentation
{
    /// <summary>
    /// Runtime behaviour for one set of stadium stumps (the striker or bowler wicket).
    /// The generated stadium builds the wickets as plain, static geometry with no Rigidbodies,
    /// so this actor discovers the stump and bail children, gives them physically plausible
    /// colliders and kinematic bodies, and can switch them to dynamic bodies on a dismissal so
    /// the stumps scatter, then put everything back for the next delivery.
    /// </summary>
    /// <remarks>
    /// The pitch runs along Z: the bowler end is -Z and the striker end is +Z. A wicket created
    /// by <c>StadiumBuilder</c> is a <c>Wicket_Striker</c> or <c>Wicket_Bowler</c> GameObject with
    /// three children named <c>Stump</c> and two children named <c>Bail</c>. Stumps keep the
    /// capsule collider of the cylinder primitive; bail colliders are stripped by the builder and
    /// are recreated here as small box colliders.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class WicketActor : MonoBehaviour
    {
        /// <summary>Name of the striker-end wicket GameObject in the generated stadium.</summary>
        public const string StrikerObjectName = "Wicket_Striker";

        /// <summary>Name of the bowler-end wicket GameObject in the generated stadium.</summary>
        public const string BowlerObjectName = "Wicket_Bowler";

        // Physical properties. Stumps are heavy and settle quickly; bails are light and fly.
        private const float StumpMass = 1.5f;
        private const float BailMass = 0.1f;
        private const float StumpLinearDamping = 2f;
        private const float StumpAngularDamping = 1f;
        private const float BailLinearDamping = 1.2f;
        private const float BailAngularDamping = 0.8f;

        // Impulse magnitudes (N·s) used by the DismissalType convenience overloads.
        private const float DefaultBreakForce = 6f;
        private const float BowledBreakForce = 7f;
        private const float RunOutBreakForce = 5f;
        private const float StumpedBreakForce = 3f;
        private const float HitWicketBreakForce = 3.5f;

        // A bail is roughly an eighth of a stump's mass, so it needs a much smaller impulse
        // to reach a similar (actually higher) speed.
        private const float BailImpulseScale = 0.18f;

        // Height of the stump cluster's centre above the wicket root, used only as a fallback
        // when no stump children have been discovered yet.
        private const float FallbackStumpCenterHeight = 0.3555f;

        private readonly List<WicketPart> parts = new List<WicketPart>();
        private bool initialized;
        private bool isBroken;
        private float endSign = 1f;

        /// <summary>Raised when the wicket transitions from standing to broken.</summary>
        public event Action Broken;

        /// <summary>Raised when the wicket is reassembled after having been broken.</summary>
        public event Action Reassembled;

        /// <summary>True while the stumps and bails are free rigid bodies.</summary>
        public bool IsBroken => isBroken;

        /// <summary>
        /// World-space centre of the stump cluster. Other systems can use this for bowled
        /// detection instead of hard-coding the crease position. While the wicket is broken the
        /// pre-break centre is reported so detection stays stable as the stumps scatter.
        /// </summary>
        public Vector3 StumpCenter
        {
            get
            {
                EnsureInitialized();

                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int i = 0; i < parts.Count; i++)
                {
                    WicketPart part = parts[i];
                    if (part.IsBail || part.Transform == null) continue;
                    sum += isBroken ? part.OriginalWorldPosition : part.Transform.position;
                    count++;
                }

                return count > 0
                    ? sum / count
                    : transform.position + Vector3.up * FallbackStumpCenterHeight;
            }
        }

        private void Awake() => EnsureInitialized();

        /// <summary>
        /// Discovers the stump and bail children and makes sure each one has a collider and a
        /// kinematic Rigidbody. Safe to call at any time and from any script; repeated calls are
        /// cheap once the wicket has been initialized.
        /// </summary>
        public void EnsureInitialized()
        {
            if (initialized && parts.Count > 0) return;

            // Drop parts that were destroyed since the last scan.
            for (int i = parts.Count - 1; i >= 0; i--)
                if (parts[i].Transform == null) parts.RemoveAt(i);

            Transform[] descendants = GetComponentsInChildren<Transform>(true);
            foreach (Transform child in descendants)
            {
                if (child == null || child == transform) continue;

                bool isBail = ContainsName(child.name, "bail");
                bool isStump = !isBail && ContainsName(child.name, "stump");
                if (!isStump && !isBail) continue;

                WicketPart part = FindPart(child);
                if (part == null)
                {
                    part = new WicketPart
                    {
                        Transform = child,
                        IsBail = isBail,
                        OriginalLocalPosition = child.localPosition,
                        OriginalLocalRotation = child.localRotation,
                        OriginalWorldPosition = child.position,
                        OriginalWorldRotation = child.rotation,
                        // -1 for the off-most part, 0 for middle, +1 for the leg-most part;
                        // stumps sit further out than bails, so both scale into [-1, 1].
                        LateralBias = Mathf.Clamp(child.localPosition.x * 10f, -1f, 1f)
                    };
                    parts.Add(part);
                }

                ConfigurePart(part);
            }

            float z = transform.position.z;
            endSign = Mathf.Abs(z) > 0.001f ? Mathf.Sign(z) : 1f;
            initialized = true;
        }

        /// <summary>
        /// Frees the stumps and bails and pushes them away from <paramref name="impulseSource"/>,
        /// with an upward component so they tumble rather than slide.
        /// </summary>
        /// <param name="impulseSource">World position the impact came from (normally the ball).</param>
        /// <param name="force">Impulse magnitude in N·s. Values at or below zero use the default.</param>
        public void Break(Vector3 impulseSource, float force)
        {
            EnsureInitialized();
            if (force <= 0f) force = DefaultBreakForce;

            bool wasBroken = isBroken;
            isBroken = true;

            for (int i = 0; i < parts.Count; i++)
            {
                WicketPart part = parts[i];
                if (part.Transform == null) continue;

                Rigidbody body = GetOrAddBody(part);
                if (body == null) continue;

                body.isKinematic = false;
                if (!part.IsBail) body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.WakeUp();

                Vector3 position = part.Transform.position;
                Vector3 away = position - impulseSource;
                away.y = 0f;
                if (away.sqrMagnitude < 0.0001f) away = transform.forward;
                away.Normalize();

                // Splay the outer stumps slightly so the cluster falls apart instead of
                // translating as one block.
                away += transform.right * (part.LateralBias * 0.25f);

                float lift = part.IsBail ? 0.9f : 0.55f;
                Vector3 direction = (away + Vector3.up * lift).normalized;

                float scale = part.IsBail ? BailImpulseScale : 1f;
                Vector3 impulse = direction * (force * scale);

                // Apply the impulse above the centre of mass so the parts tip over as they fly.
                Vector3 applicationPoint = part.IsBail
                    ? position + Vector3.up * 0.01f + transform.right * (part.LateralBias * 0.02f)
                    : position + Vector3.up * 0.25f;

                body.AddForceAtPosition(impulse, applicationPoint, ForceMode.Impulse);
            }

            if (!wasBroken) Broken?.Invoke();
        }

        /// <summary>
        /// Breaks the wicket using a sensible default impact point and force for the dismissal.
        /// Bowled and leg-before-wicket impacts arrive from the bowler end, stumpings from the
        /// keeper side, hit-wicket from the batter side, and run-outs from square of the wicket.
        /// </summary>
        /// <param name="reason">The dismissal that broke the wicket.</param>
        public void Break(DismissalType reason) => Break(reason, (Vector3?)null);

        /// <summary>
        /// Breaks the wicket for the given dismissal, using the ball's world position as the
        /// impact point when one is supplied.
        /// </summary>
        /// <param name="reason">The dismissal that broke the wicket.</param>
        /// <param name="ballPosition">
        /// World position of the ball at the moment of impact, or null to derive a default
        /// impact point from the dismissal and this wicket's end of the pitch.
        /// </param>
        public void Break(DismissalType reason, Vector3? ballPosition)
        {
            Vector3 source = ballPosition ?? DefaultImpulseSource(reason);
            Break(source, DefaultForceFor(reason));
        }

        /// <summary>
        /// Restores every stump and bail to its recorded local position and rotation, zeroes its
        /// velocities and makes it kinematic again. Also safe to call from editor tooling.
        /// </summary>
        public void Reassemble()
        {
            EnsureInitialized();

            bool wasBroken = isBroken;
            isBroken = false;

            for (int i = 0; i < parts.Count; i++)
            {
                WicketPart part = parts[i];
                if (part.Transform == null) continue;

                Rigidbody body = GetOrAddBody(part);
                if (body != null)
                {
                    if (!body.isKinematic)
                    {
                        body.linearVelocity = Vector3.zero;
                        body.angularVelocity = Vector3.zero;
                    }
                    body.isKinematic = true;
                }

                // The hierarchy is never changed, so local space is the authoritative record.
                part.Transform.localPosition = part.OriginalLocalPosition;
                part.Transform.localRotation = part.OriginalLocalRotation;
            }

            if (wasBroken) Reassembled?.Invoke();
        }

        /// <summary>
        /// Finds both wickets in the loaded scenes and reassembles them. Intended for a match
        /// coordinator's reset-for-next-delivery phase.
        /// </summary>
        public static void ResetAll()
        {
            WicketActor striker = FindStriker();
            if (striker != null) striker.Reassemble();

            WicketActor bowler = FindBowler();
            if (bowler != null) bowler.Reassemble();
        }

        /// <summary>
        /// Finds the striker-end wicket (<c>Wicket_Striker</c>) in the loaded scenes. Adds a
        /// <see cref="WicketActor"/> to it when the scene does not already have one.
        /// Returns null when no such GameObject is loaded.
        /// </summary>
        public static WicketActor FindStriker() => FindWicket(StrikerObjectName);

        /// <summary>
        /// Finds the bowler-end wicket (<c>Wicket_Bowler</c>) in the loaded scenes. Adds a
        /// <see cref="WicketActor"/> to it when the scene does not already have one.
        /// Returns null when no such GameObject is loaded.
        /// </summary>
        public static WicketActor FindBowler() => FindWicket(BowlerObjectName);

        private static WicketActor FindWicket(string objectName)
        {
            // Scan every loaded scene (including inactive objects) rather than relying on
            // GameObject.Find, which only sees active objects in the active scene.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded) continue;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root == null) continue;
                    foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (candidate == null ||
                            !string.Equals(candidate.name, objectName, StringComparison.Ordinal))
                            continue;
                        return AttachTo(candidate.gameObject);
                    }
                }
            }

            GameObject fallback = GameObject.Find(objectName);
            return fallback != null ? AttachTo(fallback) : null;
        }

        private static WicketActor AttachTo(GameObject target)
        {
            WicketActor actor = target.GetComponent<WicketActor>();
            if (actor != null) return actor;

            actor = target.AddComponent<WicketActor>();
#if UNITY_EDITOR
            if (!Application.isPlaying && target.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(target.scene);
#endif
            return actor;
        }

        private void ConfigurePart(WicketPart part)
        {
            if (part.IsBail)
            {
                EnsureBoxCollider(part.Transform);

                Rigidbody body = GetOrAddBody(part);
                if (body == null) return;

                body.mass = BailMass;
                body.linearDamping = BailLinearDamping;
                body.angularDamping = BailAngularDamping;
                body.isKinematic = !isBroken;
                return;
            }

            EnsureCapsuleCollider(part.Transform);

            Rigidbody stumpBody = GetOrAddBody(part);
            if (stumpBody == null) return;

            stumpBody.mass = StumpMass;
            stumpBody.linearDamping = StumpLinearDamping;
            stumpBody.angularDamping = StumpAngularDamping;
            stumpBody.isKinematic = !isBroken;

            // Continuous detection matters while the stumps are tumbling; Unity does not
            // simulate it on kinematic bodies, so only assign it when the body is dynamic.
            if (!stumpBody.isKinematic)
                stumpBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        /// <summary>
        /// Stumps built from a Cylinder primitive keep their capsule collider. When it is
        /// missing, recreate the primitive's local extents (the child's non-uniform scale turns
        /// them into the real stump dimensions).
        /// </summary>
        private static void EnsureCapsuleCollider(Transform stump)
        {
            if (stump.GetComponent<CapsuleCollider>() != null) return;
            if (stump.GetComponent<Collider>() != null) return;

            CapsuleCollider capsule = stump.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.zero;
            capsule.direction = 1; // Y
            capsule.radius = 0.5f;
            capsule.height = 2f;
        }

        /// <summary>
        /// The builder strips bail colliders, so add a small box that matches a Cylinder
        /// primitive's local extents. The bail's rotation and scale turn it into the short,
        /// thin bar that sits across the stumps.
        /// </summary>
        private static void EnsureBoxCollider(Transform bail)
        {
            if (bail.GetComponent<BoxCollider>() != null) return;
            if (bail.GetComponent<Collider>() != null) return;

            BoxCollider box = bail.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(1f, 2f, 1f);
        }

        private static Rigidbody GetOrAddBody(WicketPart part)
        {
            if (part.Body == null)
            {
                part.Body = part.Transform.GetComponent<Rigidbody>();
                if (part.Body == null)
                    part.Body = part.Transform.gameObject.AddComponent<Rigidbody>();
            }
            return part.Body;
        }

        private WicketPart FindPart(Transform partTransform)
        {
            for (int i = 0; i < parts.Count; i++)
                if (parts[i].Transform == partTransform) return parts[i];
            return null;
        }

        private Vector3 DefaultImpulseSource(DismissalType reason)
        {
            Vector3 center = StumpCenter;

            switch (reason)
            {
                case DismissalType.RunOut:
                    // Square of the wicket, from the off side.
                    return center + transform.right * 3f;

                case DismissalType.Stumped:
                    // The keeper is behind the stumps, further from the pitch centre.
                    return center + Vector3.forward * (endSign * 2.5f);

                case DismissalType.HitWicket:
                    // The batter stands between the bowler and the stumps.
                    return center - Vector3.forward * (endSign * 1.5f);

                default:
                    // Bowled, leg before wicket and everything else: the ball arrives from
                    // the bowler's end.
                    return center - Vector3.forward * (endSign * 5f);
            }
        }

        private static float DefaultForceFor(DismissalType reason)
        {
            switch (reason)
            {
                case DismissalType.Bowled:
                case DismissalType.LegBeforeWicket:
                    return BowledBreakForce;
                case DismissalType.RunOut:
                    return RunOutBreakForce;
                case DismissalType.Stumped:
                    return StumpedBreakForce;
                case DismissalType.HitWicket:
                    return HitWicketBreakForce;
                default:
                    return DefaultBreakForce;
            }
        }

        private static bool ContainsName(string objectName, string token)
        {
            return !string.IsNullOrEmpty(objectName) &&
                   objectName.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>One discovered stump or bail, with the pose it must return to.</summary>
        private sealed class WicketPart
        {
            public Transform Transform;
            public Rigidbody Body;
            public bool IsBail;
            public float LateralBias;
            public Vector3 OriginalLocalPosition;
            public Quaternion OriginalLocalRotation;
            public Vector3 OriginalWorldPosition;
            public Quaternion OriginalWorldRotation;
        }
    }
}
