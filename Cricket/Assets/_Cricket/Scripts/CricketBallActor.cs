using UnityEngine;

/// <summary>Which playing surface the ball is currently in contact with.</summary>
public enum BallSurfaceType
{
    Unknown,
    Pitch,
    Grass,
}

/// <summary>
/// Prototype ball actor with real cricket flight physics:
/// quadratic aerodynamic drag, pre-bounce Magnus/seam swing,
/// seam-and-spin deviation off the pitch bounce, and surface-specific
/// rolling resistance so the ball actually slows down on grass.
/// </summary>
public sealed class CricketBallActor : MonoBehaviour
{
    public const float BallMass = 0.16f;
    public const float BallRadius = 0.036f;

    [Header("Aerodynamics")]
    [SerializeField] private float airDensity = 1.225f;
    [SerializeField] private float dragCoefficient = 0.5f;
    [Tooltip("Scales the pre-bounce swing (Magnus/seam) force.")]
    [SerializeField] private float swingForceScale = 1.0f;
    [Tooltip("Lateral speed (m/s) added off the pitch bounce per unit spin/seam strength.")]
    [SerializeField] private float pitchDeviationScale = 1.4f;

    [Header("Rolling Resistance")]
    [SerializeField] private float pitchRollingResistance = 0.10f;
    [SerializeField] private float grassRollingResistance = 0.50f;
    [Tooltip("Extra angular damping while rolling on grass (1/s).")]
    [SerializeField] private float grassAngularDecay = 0.9f;

    public bool HasBeenHit { get; private set; }
    public bool HasTouchedGroundSinceHit { get; private set; }
    public float TimeSinceHit { get; private set; }
    public BallSurfaceType CurrentSurface { get; private set; }
    public bool IsDelivered { get; private set; }

    /// <summary>Set true while the delivery's swing phase is active (pre-bounce).</summary>
    public bool SwingActive { get; private set; }

    private Rigidbody body;
    private SphereCollider sphere;
    private static PhysicsMaterial ballPhysics;

    private Vector3 swingLateralAxis;   // unit lateral axis the ball swings toward
    private float swingStrength;        // 0..1 from the delivery profile
    private float spinStrength;         // 0..1 from the delivery profile
    private bool hasBouncedOnPitch;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        sphere = GetComponent<SphereCollider>();

        if (body != null)
            body.interpolation = RigidbodyInterpolation.Interpolate;

        if (ballPhysics == null)
        {
            ballPhysics = new PhysicsMaterial("Prototype Ball Bounce");
            ballPhysics.dynamicFriction = 0.32f;
            ballPhysics.staticFriction = 0.38f;
            ballPhysics.bounciness = 0.56f;
            ballPhysics.frictionCombine = PhysicsMaterialCombine.Average;
            ballPhysics.bounceCombine = PhysicsMaterialCombine.Average;
        }

        if (sphere != null)
            sphere.sharedMaterial = ballPhysics;
    }

    private void Update()
    {
        if (HasBeenHit)
            TimeSinceHit += Time.deltaTime;
    }

    private void FixedUpdate()
    {
        if (body == null || body.isKinematic)
            return;

        Vector3 velocity = body.linearVelocity;

        // Quadratic aerodynamic drag: F = -0.5 * rho * Cd * A * |v| * v
        float area = Mathf.PI * BallRadius * BallRadius;
        float speed = velocity.magnitude;
        if (speed > 0.01f)
        {
            Vector3 drag = -0.5f * airDensity * dragCoefficient * area * speed * velocity;
            body.AddForce(drag, ForceMode.Force);
        }

        bool grounded = IsGrounded(out BallSurfaceType surface);
        if (grounded)
            CurrentSurface = surface;

        // Magnus / seam swing: only pre-bounce, only during delivery flight.
        if (SwingActive && !hasBouncedOnPitch && speed > 5f)
        {
            // Magnus-style lateral force perpendicular to flight.
            Vector3 lateral = swingLateralAxis.sqrMagnitude > 0.01f
                ? swingLateralAxis.normalized
                : Vector3.Cross(velocity.normalized, Vector3.up).normalized;
            float force = swingStrength * swingForceScale * speed * 0.09f;
            body.AddForce(lateral * force, ForceMode.Force);
        }

        // Surface rolling resistance: F = -mu_roll * m * g * dir_xz
        if (grounded && speed > 0.05f)
        {
            Vector3 flatVel = new Vector3(velocity.x, 0f, velocity.z);
            float flatSpeed = flatVel.magnitude;
            if (flatSpeed > 0.05f)
            {
                float mu = surface == BallSurfaceType.Grass ? grassRollingResistance : pitchRollingResistance;
                Vector3 roll = -mu * BallMass * Mathf.Abs(Physics.gravity.y) * flatVel.normalized;
                body.AddForce(roll, ForceMode.Force);

                // Angular decay while rolling: bleed spin toward pure roll.
                if (surface == BallSurfaceType.Grass)
                {
                    Vector3 rollAxis = Vector3.Cross(Vector3.up, flatVel.normalized);
                    Vector3 rollSpin = rollAxis * (flatSpeed / BallRadius);
                    body.angularVelocity = Vector3.MoveTowards(
                        body.angularVelocity, rollSpin, grassAngularDecay * Time.fixedDeltaTime * body.angularVelocity.magnitude);
                }
            }
        }
    }

    private bool IsGrounded(out BallSurfaceType surface)
    {
        surface = BallSurfaceType.Unknown;
        Vector3 origin = transform.position;
        return Physics.SphereCast(
            origin, BallRadius * 0.9f, Vector3.down, out RaycastHit hit, BallRadius * 0.75f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && TryClassify(hit.collider, out surface);
    }

    private static bool TryClassify(Collider collider, out BallSurfaceType surface)
    {
        string n = collider.gameObject.name;
        if (n == "Pitch")
        {
            surface = BallSurfaceType.Pitch;
            return true;
        }
        if (n == "GroundCollider" || n == "Outfield" || n == "Grass")
        {
            surface = BallSurfaceType.Grass;
            return true;
        }
        surface = BallSurfaceType.Unknown;
        return false;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (TryClassify(collision.collider, out BallSurfaceType surface))
        {
            CurrentSurface = surface;
            if (HasBeenHit)
                HasTouchedGroundSinceHit = true;

            if (surface == BallSurfaceType.Pitch)
            {
                hasBouncedOnPitch = true;
                ApplyPitchDeviation();
            }
        }
    }

    /// <summary>Seam/spin lateral impulse applied at the pitch bounce.</summary>
    private void ApplyPitchDeviation()
    {
        // Writing velocity on a kinematic body warns and is ignored; the next
        // Bowl()/Hit() sets a fresh velocity anyway.
        if (body == null || body.isKinematic)
            return;

        float deviation = (swingStrength * 0.6f + spinStrength * 1.0f) * pitchDeviationScale;
        if (deviation <= 0.001f)
            return;

        Vector3 lateral = swingLateralAxis.sqrMagnitude > 0.01f
            ? swingLateralAxis.normalized
            : Vector3.Cross(body.linearVelocity.normalized, Vector3.up).normalized;

        body.linearVelocity += lateral * deviation;
    }

    /// <summary>Configure the delivery's swing/spin character before Bowl() is called.</summary>
    public void BeginDelivery(Vector3 lateralSwingAxis, float swing, float spin)
    {
        swingLateralAxis = lateralSwingAxis.sqrMagnitude > 0.01f ? lateralSwingAxis.normalized : Vector3.right;
        swingStrength = Mathf.Clamp(swing, 0f, 1f);
        spinStrength = Mathf.Clamp(spin, 0f, 1f);
        SwingActive = swingStrength > 0.01f;
        hasBouncedOnPitch = false;
        IsDelivered = true;
    }

    public void Bowl(Vector3 velocity)
    {
        body.isKinematic = false;
        body.linearVelocity = velocity;
        body.angularVelocity = Vector3.zero;
        IsDelivered = true;
    }

    public void Hit(Vector3 velocity)
    {
        HasBeenHit = true;
        HasTouchedGroundSinceHit = false;
        TimeSinceHit = 0f;
        SwingActive = false;
        body.isKinematic = false;
        body.linearVelocity = velocity;
        body.angularVelocity = new Vector3(18f, 0f, 7f);
    }

    /// <summary>Return the ball to the bowler's release state ready for the next ball.</summary>
    public void ResetForDelivery()
    {
        HasBeenHit = false;
        HasTouchedGroundSinceHit = false;
        TimeSinceHit = 0f;
        SwingActive = false;
        IsDelivered = false;
        CurrentSurface = BallSurfaceType.Unknown;
        hasBouncedOnPitch = false;
        swingStrength = 0f;
        spinStrength = 0f;
        swingLateralAxis = Vector3.zero;
        if (body == null) body = GetComponent<Rigidbody>();
        if (body != null)
        {
            // Setting velocity on a kinematic body logs a warning and is ignored,
            // so zero it while still dynamic, then switch to kinematic.
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
        }
    }
}
