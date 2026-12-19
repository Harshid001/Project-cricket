using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CricketGame.Gameplay.Animation;
using UnityEngine;

/// <summary>
/// Applies a player profile without mutating shared materials. A supplied Humanoid prefab is
/// instantiated alongside the prototype visual and takes visual precedence over that proxy.
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
[DefaultExecutionOrder(10000)] // LateUpdate must run after pose writers (procedural layer, facial rig) so grounding measures the final rendered pose
public sealed class CricketPlayerAppearanceApplier : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

    [SerializeField] private CricketPlayerAppearance appearance;
    [SerializeField] private Transform legacyVisualRoot;
    [SerializeField] private Transform importedModelRoot;
    [SerializeField] private GameObject importedModelPrefab;
    [SerializeField] private Transform scaledVisualRoot;
    [SerializeField] private Vector3 originalVisualScale = Vector3.one;
    [SerializeField] private Transform legacyScaleRoot;
    [SerializeField] private Vector3 legacyBaseScale = Vector3.one;

    private MaterialPropertyBlock propertyBlock;
    private bool reportedModelIssue;
    private bool inOnValidate;
    private CricketTeamUniform teamOverrideForColors;

    // Runtime animation / grounding state (not serialized; rebuilt whenever the model root changes).
    private SkeletonBone[] cachedRestSkeleton;
    private Transform cachedRestSkeletonRoot;
    private Vector3 placementBaseLocalPosition;
    private bool hasPlacementBase;
    private readonly List<SkinnedMeshBinding> skinnedBindings = new List<SkinnedMeshBinding>();
    private readonly List<StaticMeshBinding> staticBindings = new List<StaticMeshBinding>();
    private readonly List<Renderer> cachedMeasureRenderers = new List<Renderer>();
    private bool measureRenderersDirty = true;
    private int framesUntilRendererRescan;

    // Live-measurement tuning: below this vertex count a threaded scan costs more in handoff
    // than the arithmetic itself, so it runs on the main thread. Min() is exact for floats, so
    // chunked partitioning returns the bit-identical global minimum regardless of chunk borders.
    private const int ParallelVertexThreshold = 2048;
    private const int ParallelMinChunkVertices = 512;
    private const int RendererRescanIntervalFrames = 300; // safety net for renderers added without invalidation

    private sealed class SkinnedMeshBinding
    {
        public SkinnedMeshRenderer renderer;
        public Mesh mesh;
        public Vector3[] vertices;
        public BoneWeight[] weights;
        public Matrix4x4[] bindposes;
        public Transform[] bones;
        public Vector4[] rowBuffer;
        public Vector4[] prevRows;      // rows that produced cachedLowest (bit-exact freeze-skip)
        public bool hasCached;          // prevRows holds a measured frame's rows
        public bool hasMeasured;        // cachedLowest came from a completed scan
        public float cachedLowest;
        public float[] chunkMins;
        public Action<int> chunkBody;   // cached once per binding: the closure captures stable references only
    }

    private sealed class StaticMeshBinding
    {
        public Renderer renderer;
        public MeshFilter filter;
        public Mesh mesh;
        public Vector3[] vertices;
        public Matrix4x4 lastMatrix;    // localToWorldMatrix that produced cachedLowest
        public Matrix4x4 pendingMatrix; // matrix for the in-flight parallel scan (written before schedule, read-only in bodies)
        public bool hasCached;          // lastMatrix/mesh/cachedLowest describe a measured frame
        public bool hasMeasured;        // cachedLowest came from a completed scan
        public float cachedLowest;
        public float[] chunkMins;
        public Action<int> chunkBody;
    }

    public CricketPlayerAppearance Appearance => appearance;
    public Transform ImportedModelRoot => importedModelRoot;

    /// <summary>
    /// Uniform currently supplying this instance's kit colours, or null when the appearance
    /// asset's own team is used. Set through <see cref="ApplyTeamOverride"/>.
    /// </summary>
    public CricketTeamUniform TeamOverride => teamOverrideForColors;

    /// <summary>
    /// Temporarily resolve every team colour on this instance from <paramref name="teamOverride"/>.
    /// Neither the appearance asset nor the uniform asset is modified. The override stays active
    /// across later ApplyAppearance/OnEnable/OnValidate calls until it is cleared with
    /// <see cref="ClearTeamOverride"/> or replaced by another ApplyTeamOverride call (null clears it).
    /// </summary>
    public void ApplyTeamOverride(CricketTeamUniform teamOverride)
    {
        teamOverrideForColors = teamOverride;
        if (appearance != null) ApplyAppearance(appearance);
    }

    /// <summary>Clear the temporary team override and re-apply the appearance's own team colours.</summary>
    public void ClearTeamOverride() => ApplyTeamOverride(null);

    public void ApplyAppearance(CricketPlayerAppearance value)
    {
        appearance = value;
        if (appearance == null) return;
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

        legacyVisualRoot = transform.Find("Cricket Player Model");
        if (appearance.HumanoidModelPrefab != null)
            EnsureImportedModel();
        else
            RemoveImportedModel();

        ApplyBodyShape();
        GroundImportedModel();
        ApplyMaterialColors();
        ApplyIdentityMarkers();
        ApplyEquipmentVisibility();
        CricketProceduralPlayer proceduralPlayer = GetComponent<CricketProceduralPlayer>();
        if (proceduralPlayer != null) proceduralPlayer.Configure(proceduralPlayer.IsBatter);
    }

    private void OnEnable()
    {
        if (appearance != null) ApplyAppearance(appearance);
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || appearance == null || importedModelRoot == null) return;
        if (!hasPlacementBase)
        {
            placementBaseLocalPosition = importedModelRoot.localPosition;
            hasPlacementBase = true;
        }

        // Per-frame live-pose grounding: runs after every pose writer (see DefaultExecutionOrder)
        // and after the Animator has evaluated, measures the actual skinned-geometry lowest point
        // and places the model root so that point sits exactly on the rig's ground plane. The
        // correction is always recomputed from the authored placement base (never accumulated) and
        // expressed as a full parent-space vector (exact under rig rotation and non-uniform scale).
        // Both directions are corrected so a re-scaled rig stays planted instead of floating, and
        // because every pose is grounded against real skinned geometry no clip can sink or hover.
        Transform modelParent = importedModelRoot.parent != null ? importedModelRoot.parent : transform;
        if (importedModelRoot.localPosition != placementBaseLocalPosition)
            importedModelRoot.localPosition = placementBaseLocalPosition;

        float lowestWorldY = MeasureLivePoseLowestY();
        if (lowestWorldY == float.MaxValue) return;

        float targetWorldY = transform.position.y + appearance.ModelWorldOffsetMeters.y;
        float correctionWorld = targetWorldY - lowestWorldY;
        if (Mathf.Abs(correctionWorld) <= 0.0005f) return; // already on the ground plane (half-millimetre tolerance)

        Vector3 correctionLocal = modelParent.InverseTransformVector(new Vector3(0f, correctionWorld, 0f));
        if (correctionLocal.sqrMagnitude < 1e-10f) return;

        importedModelRoot.localPosition = placementBaseLocalPosition + correctionLocal;
    }

    private void OnValidate()
    {
        // Unity blocks DestroyImmediate/SendMessage during OnValidate; flag it so the
        // structural work below defers instead of throwing.
        inOnValidate = true;
        try
        {
            if (appearance != null && gameObject.scene.IsValid()) ApplyAppearance(appearance);
        }
        finally
        {
            inOnValidate = false;
        }
    }

    private void EnsureImportedModel()
    {
        // Clean up stray "Imported Humanoid Model" copies left behind by earlier
        // instantiate/destroy cycles (domain reloads, OnValidate re-entry) that this
        // instance no longer tracks. Otherwise they stack up as invisible duplicates.
        // Adopt an existing copy that carries a valid humanoid Animator rather than
        // destroying it — that model may already hold the wired Animator controller.
        Transform adopted = importedModelRoot;
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child == importedModelRoot) continue;
            if (child.name != "Imported Humanoid Model") continue;

            if (adopted == null)
            {
                Animator childAnimator = child.GetComponentInChildren<Animator>(true);
                if (CricketRigUtility.HasUsableRig(childAnimator))
                {
                    adopted = child;
                    continue;
                }
            }

            // DestroyImmediate is illegal during OnValidate; defer it to a delayed callback.
            GameObject stray = child.gameObject;
            if (Application.isPlaying)
                Destroy(stray);
            else if (inOnValidate)
                UnityEditor.EditorApplication.delayCall += () => { if (stray != null) UnityEngine.Object.DestroyImmediate(stray); };
            else
                DestroyImmediate(stray);
        }
        importedModelRoot = adopted;

        if (importedModelRoot != null && importedModelPrefab != appearance.HumanoidModelPrefab)
        {
            RemoveImportedModel();
        }
        if (importedModelRoot == null)
        {
            Transform existing = transform.Find("Imported Humanoid Model");
            if (existing != null && importedModelPrefab == appearance.HumanoidModelPrefab)
                importedModelRoot = existing;
        }

        if (importedModelRoot == null)
        {
            GameObject instance = Instantiate(appearance.HumanoidModelPrefab, transform);
            instance.name = "Imported Humanoid Model";
            importedModelRoot = instance.transform;
            importedModelPrefab = appearance.HumanoidModelPrefab;
            Vector3 counterScale = new Vector3(1f / Mathf.Max(0.01f, transform.localScale.x),
                1f / Mathf.Max(0.01f, transform.localScale.y),
                1f / Mathf.Max(0.01f, transform.localScale.z));
            importedModelRoot.localScale = Vector3.Scale(importedModelRoot.localScale, counterScale);
#if UNITY_EDITOR
            if (!Application.isPlaying && gameObject.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        }

        // A different model root invalidates every cached rest-pose / binding reference.
        if (cachedRestSkeletonRoot != importedModelRoot)
        {
            cachedRestSkeleton = null;
            cachedRestSkeletonRoot = null;
            hasPlacementBase = false;
            skinnedBindings.Clear();
            measureRenderersDirty = true; // the measured renderer subtree changes with the root
        }

        importedModelRoot.localPosition = transform.InverseTransformVector(appearance.ModelWorldOffsetMeters);
        Quaternion playerVisualRotation = legacyVisualRoot != null ? legacyVisualRoot.localRotation : Quaternion.identity;
        importedModelRoot.localRotation = playerVisualRotation * Quaternion.Euler(appearance.ModelLocalEulerAngles);

        Animator modelAnimator = importedModelRoot.GetComponentInChildren<Animator>();
        bool validRig = CricketRigUtility.HasUsableRig(modelAnimator);
        bool validBatSocket = !RequiresBatSocket(appearance.Role) || FindBatGripSocket() != null;
        if (!validRig || !validBatSocket)
        {
            string requirement = !validRig
                ? "a model prefab with a valid Character rig (Humanoid avatar or imported skeleton)"
                : "a correctly posed BatGripSocket on its batting rig";
            if (!reportedModelIssue)
            {
                Debug.LogWarning("Player appearance '" + appearance.name + "' needs " + requirement + ". Keeping the existing gameplay proxy active.", this);
                reportedModelIssue = true;
            }
            RemoveImportedModel();
            return;
        }

        // At runtime the imported players are driven as Generic (transform-path) Animators: the
        // converted clips animate this rig's bones directly, while a Humanoid avatar makes the
        // Animator evaluate humanoid muscle state and ignore those transform curves. Cache the
        // avatar's rest skeleton (for rest-pose grounding) before detaching it.
        if (Application.isPlaying) PrepareForGenericAnimation(modelAnimator);

        if (legacyVisualRoot == null) return;
        if (RequiresBatSocket(appearance.Role)) AttachBatToModelSocket();
        foreach (Renderer renderer in legacyVisualRoot.GetComponentsInChildren<Renderer>(true))
        {
            // Retain the gameplay bat graphic because the existing batting controller animates it.
            Transform batAnchor = renderer.transform;
            while (batAnchor != null && batAnchor != legacyVisualRoot && batAnchor.name != "Bat Grip Anchor")
                batAnchor = batAnchor.parent;
            if (batAnchor == null || batAnchor == legacyVisualRoot)
                renderer.enabled = false;
        }
    }

    private void AttachBatToModelSocket()
    {
        Transform socket = FindBatGripSocket();
        Transform bat = legacyVisualRoot.Find("Bat Grip Anchor/Bat Placeholder");
        if (bat == null) bat = FindBatRoot(importedModelRoot);
        if (socket == null || bat == null)
        {
            if (socket == null)
                Debug.LogWarning("Player appearance '" + appearance.name + "' is a batting role. Add a correctly posed BatGripSocket to its rigged prefab to attach the gameplay bat.", this);
            return;
        }

        if (bat.parent != socket)
        {
            // SendMessage (OnTransformChildrenChanged) is blocked during OnValidate; defer
            // the reparent to a delayed editor callback so validation stays exception-free.
            GameObject batGo = bat.gameObject;
            Transform socketTarget = socket;
            if (inOnValidate)
                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (batGo != null && socketTarget != null) batGo.transform.SetParent(socketTarget, false);
                };
            else bat.SetParent(socketTarget, false);
        }
        bat.localPosition = Vector3.zero;
        bat.localRotation = Quaternion.identity;
        bat.localScale = Vector3.one;
    }

    private void RemoveImportedModel()
    {
        if (importedModelRoot == null) return;
        RestoreBatToProxy();
        // DestroyImmediate is illegal during OnValidate/physics/animation callbacks; in play
        // mode use deferred Destroy, and in edit mode defer only when inside OnValidate.
        GameObject go = importedModelRoot.gameObject;
        if (Application.isPlaying || inOnValidate)
            Destroy(go);
        else
            DestroyImmediate(go);
        importedModelRoot = null;
        importedModelPrefab = null;
        cachedRestSkeleton = null;
        cachedRestSkeletonRoot = null;
        hasPlacementBase = false;
        skinnedBindings.Clear();
        measureRenderersDirty = true; // the measured subtree is going away
        if (legacyVisualRoot != null)
            foreach (Renderer renderer in legacyVisualRoot.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = true;
        scaledVisualRoot = null;
    }

    /// <summary>
    /// Switches the imported rig to Generic (transform-path) playback: caches the rest skeleton
    /// from the Humanoid avatar while it is still attached, then detaches the avatar so the
    /// Animator evaluates the converted clips' bone curves. Idempotent; safe to call repeatedly.
    /// </summary>
    public void PrepareForGenericAnimation(Animator animator)
    {
        if (animator == null) return;
        ResolveRestSkeleton(animator);
        if (animator.avatar != null) animator.avatar = null;
    }

    /// <summary>
    /// Returns the rig's rest SkeletonBone table. Reads it from the attached Humanoid avatar when
    /// available and caches it, so grounding keeps its authored rest pose after the avatar has
    /// been detached for Generic playback.
    /// </summary>
    private SkeletonBone[] ResolveRestSkeleton(Animator animator)
    {
        if (animator != null && animator.avatar != null && animator.avatar.isValid)
        {
            SkeletonBone[] skeleton = animator.avatar.humanDescription.skeleton;
            if (skeleton != null && skeleton.Length > 0)
            {
                cachedRestSkeleton = skeleton;
                cachedRestSkeletonRoot = importedModelRoot;
                return skeleton;
            }
        }
        return cachedRestSkeletonRoot == importedModelRoot && importedModelRoot != null ? cachedRestSkeleton : null;
    }

    private void RestoreBatToProxy()
    {
        if (legacyVisualRoot == null) return;
        Transform anchor = legacyVisualRoot.Find("Bat Grip Anchor");
        if (anchor == null) return;
        Transform bat = FindBatRoot(importedModelRoot);
        if (bat == null) return;
        bat.SetParent(anchor, false);
        bat.localPosition = Vector3.zero;
        bat.localRotation = Quaternion.identity;
        bat.localScale = Vector3.one;
    }

    private static Transform FindBatRoot(Transform root)
    {
        if (root == null) return null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == "Bat Placeholder") return child;
        return null;
    }

    private Transform FindBatGripSocket()
    {
        if (importedModelRoot == null) return null;
        foreach (Transform child in importedModelRoot.GetComponentsInChildren<Transform>(true))
            if (child.name == "BatGripSocket") return child;
        return null;
    }

    private static bool RequiresBatSocket(CricketPlayerRole role)
    {
        return role == CricketPlayerRole.OpeningBatsman || role == CricketPlayerRole.MiddleOrderBatsman ||
            role == CricketPlayerRole.PowerHitter || role == CricketPlayerRole.AllRounder ||
            role == CricketPlayerRole.Wicketkeeper;
    }

    private void ApplyBodyShape()
    {
        if (appearance == null) return;
        Transform visual = importedModelRoot != null ? importedModelRoot : legacyVisualRoot;
        if (visual == null) return;
        Vector3 baseScale;
        if (visual == legacyVisualRoot)
        {
            if (legacyScaleRoot != visual)
            {
                legacyScaleRoot = visual;
                legacyBaseScale = visual.localScale;
            }
            baseScale = legacyBaseScale;
        }
        else
        {
            if (scaledVisualRoot != visual)
            {
                scaledVisualRoot = visual;
                originalVisualScale = visual.localScale;
            }
            baseScale = originalVisualScale;
        }

        float heightScale = appearance.HeightMeters / Mathf.Max(0.1f, appearance.ModelSourceHeightMeters);
        Vector3 buildScale;
        switch (appearance.Build)
        {
            case CricketPlayerBuild.Lean: buildScale = new Vector3(0.94f, 1f, 0.94f); break;
            case CricketPlayerBuild.Powerful: buildScale = new Vector3(1.06f, 1f, 1.04f); break;
            case CricketPlayerBuild.Agile: buildScale = new Vector3(0.97f, 1f, 0.94f); break;
            default: buildScale = Vector3.one; break;
        }

        // The procedural proxy has an inverse-scale correction set by the scene builder.
        visual.localScale = Vector3.Scale(baseScale,
            new Vector3(buildScale.x * heightScale, buildScale.y * heightScale, buildScale.z * heightScale));
    }

    /// <summary>
    /// Grounds the imported model by measuring its authored rest-pose geometry and shifting the
    /// model root so the lowest rendered vertex rests exactly on the rig's ground plane, replacing
    /// the fixed per-model pivot assumption with a per-model geometry-derived offset.
    ///
    /// The placement convention puts the model root at <c>rig.position + ModelWorldOffsetMeters</c>,
    /// which is correct only for ground-origin meshes (pivot at the feet). Imported meshes can
    /// carry any pivot height, so after <see cref="ApplyBodyShape"/> has applied the final
    /// per-model scale, the lowest point of every enabled renderer in the model subtree is
    /// computed exactly and the model root's localPosition.y is nudged until that point sits on
    /// the plane one ModelWorldOffsetMeters.y below the rig root. Ground-origin meshes (the common
    /// case) measure a zero correction and are left untouched, so this is idempotent and never
    /// conflicts with the rest of the placement system.
    ///
    /// Two measurement details make this reliable where renderer bounds are not:
    /// 1. SkinnedMeshRenderer bounds are deliberately padded by the asset importer (~10% of
    ///    character height, for culling) and would wrongly report grounded characters as buried,
    ///    so the skinning math is evaluated per vertex instead.
    /// 2. The skinning math is evaluated in the skeleton's AUTHORED REST POSE rather than the
    ///    live pose. A model can spawn while its Animator is mid-animation, and grounding against
    ///    an animation frame would bake that frame's stance into the model's placement (a crouched
    ///    keeper would be pushed down, a deep batting stance lifted up) and drift every time the
    ///    appearance is re-applied. Rest bone locals come from the Animator avatar's skeleton
    ///    table — the same immutable source <see cref="CricketPlayerPoseUpgrader"/> restores from —
    ///    falling back to current locals only for nodes the table does not cover (statically
    ///    parented equipment, which never animates).
    ///
    /// Covers edit mode (ExecuteAlways/OnValidate) and play mode (runtime-spawned fielders,
    /// keeper, non-striker) through the same code path.
    /// </summary>
    private void GroundImportedModel()
    {
        if (appearance == null || importedModelRoot == null) return;

        Dictionary<string, SkeletonBone> restBonesByName = null;
        // The Animator can live anywhere in the model subtree (imported rigs parent it to the
        // mesh child), so search down as well as up; animating bones must not bleed into the
        // rest-pose measurement below.
        Animator animator = importedModelRoot.GetComponentInParent<Animator>();
        if (animator == null)
            animator = importedModelRoot.GetComponentInChildren<Animator>();
        SkeletonBone[] restSkeleton = ResolveRestSkeleton(animator);
        if (restSkeleton != null && restSkeleton.Length > 0)
        {
            restBonesByName = new Dictionary<string, SkeletonBone>(restSkeleton.Length);
            for (int i = 0; i < restSkeleton.Length; i++)
                restBonesByName[restSkeleton[i].name] = restSkeleton[i];
        }

        // Moving importedModelRoot translates every descendant (skeleton bones included) rigidly,
        // so one correction step is exact and a re-run measures zero.
        bool measuredAnyVertex = false;
        float lowestWorldY = float.MaxValue;
        Matrix4x4 modelRootToWorld = importedModelRoot.localToWorldMatrix;
        Dictionary<Transform, Matrix4x4> restChainCache = new Dictionary<Transform, Matrix4x4>();

        foreach (Renderer renderer in importedModelRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;

            SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
            if (skinned != null && skinned.sharedMesh != null)
            {
                Mesh mesh = skinned.sharedMesh;
                Transform[] bones = skinned.bones;
                Matrix4x4[] bindposes = mesh.bindposes;
                BoneWeight[] weights = mesh.boneWeights;
                Vector3[] vertices = mesh.vertices;

                // Rest-pose skin matrix per bone, expressed from the model root: composed rest
                // locals from each bone up to importedModelRoot, then the inverse bind pose, then
                // the model root's current world transform.
                Matrix4x4[] skinMatrices = new Matrix4x4[bindposes.Length];
                bool[] boneMovesWithRoot = new bool[bindposes.Length];
                for (int boneIndex = 0; boneIndex < bindposes.Length; boneIndex++)
                {
                    Transform bone = boneIndex < bones.Length ? bones[boneIndex] : null;
                    boneMovesWithRoot[boneIndex] = bone != null && bone.IsChildOf(importedModelRoot);
                    if (!boneMovesWithRoot[boneIndex]) continue;
                    Matrix4x4 restChain = ResolveRestChain(bone, importedModelRoot, restChainCache, restBonesByName);
                    skinMatrices[boneIndex] = modelRootToWorld * (restChain * bindposes[boneIndex]);
                }

                for (int i = 0; i < vertices.Length; i++)
                {
                    BoneWeight weight = weights[i];
                    if ((weight.weight0 > 0f && !boneMovesWithRoot[weight.boneIndex0]) ||
                        (weight.weight1 > 0f && !boneMovesWithRoot[weight.boneIndex1]) ||
                        (weight.weight2 > 0f && !boneMovesWithRoot[weight.boneIndex2]) ||
                        (weight.weight3 > 0f && !boneMovesWithRoot[weight.boneIndex3]))
                        continue; // external influence cannot be corrected by moving the model root

                    Vector3 skinnedVertex = Vector3.zero;
                    if (weight.weight0 > 0f)
                        skinnedVertex += weight.weight0 * skinMatrices[weight.boneIndex0].MultiplyPoint3x4(vertices[i]);
                    if (weight.weight1 > 0f)
                        skinnedVertex += weight.weight1 * skinMatrices[weight.boneIndex1].MultiplyPoint3x4(vertices[i]);
                    if (weight.weight2 > 0f)
                        skinnedVertex += weight.weight2 * skinMatrices[weight.boneIndex2].MultiplyPoint3x4(vertices[i]);
                    if (weight.weight3 > 0f)
                        skinnedVertex += weight.weight3 * skinMatrices[weight.boneIndex3].MultiplyPoint3x4(vertices[i]);

                    if (skinnedVertex.y < lowestWorldY) lowestWorldY = skinnedVertex.y;
                    measuredAnyVertex = true;
                }
                continue;
            }

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            Mesh staticMesh = filter != null ? filter.sharedMesh : null;
            if (staticMesh == null) continue;

            // Static/equipment geometry: the renderer's own local transform is set once by the
            // equipment/appearance code and does not animate, so its current locals are its rest
            // locals; ancestors that are skeleton bones resolve through the rest table.
            Matrix4x4 rendererRestToWorld = modelRootToWorld * ResolveRestChain(renderer.transform, importedModelRoot, restChainCache, restBonesByName);
            Vector3[] staticVertices = staticMesh.vertices;
            for (int i = 0; i < staticVertices.Length; i++)
            {
                float vertexWorldY = rendererRestToWorld.MultiplyPoint3x4(staticVertices[i]).y;
                if (vertexWorldY < lowestWorldY) lowestWorldY = vertexWorldY;
            }
            measuredAnyVertex = true;
        }
        if (measuredAnyVertex)
        {
            // The rig's ground plane: one ModelWorldOffsetMeters.y below the rig root — the same
            // plane the original fixed offset placed the model root against.
            float targetWorldY = transform.position.y + appearance.ModelWorldOffsetMeters.y;
            float correctionWorld = targetWorldY - lowestWorldY;
            if (Mathf.Abs(correctionWorld) >= 0.0005f) // half-millimetre tolerance
            {
                // Convert the world-space correction into the model root's parent's local units
                // before applying it to localPosition (handles rig rotation and scale).
                Transform modelParent = importedModelRoot.parent != null ? importedModelRoot.parent : transform;
                Vector3 correctionLocal = modelParent.InverseTransformVector(new Vector3(0f, correctionWorld, 0f));
                if (correctionLocal.sqrMagnitude >= 1e-10f)
                {
                    importedModelRoot.localPosition += correctionLocal;
#if UNITY_EDITOR
                    if (!Application.isPlaying && gameObject.scene.IsValid())
                        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
                }
            }
        }

        // Remember the grounded rest placement: the per-frame live correction is always computed
        // relative to this base so it can never accumulate across frames.
        placementBaseLocalPosition = importedModelRoot.localPosition;
        hasPlacementBase = true;
    }

    /// <summary>
    /// Measures the lowest world-Y of the live skinned geometry under <see cref="importedModelRoot"/>
    /// using per-vertex live skin math: Σ wᵢ·(boneᵢ.localToWorldMatrix·bindposeᵢ)·v.
    /// Mesh data (vertices, weights, bindposes, bones) is cached per renderer and only the world-Y
    /// row of each bone's skin matrix is composed per frame, so the exact per-vertex measurement
    /// stays cheap enough for every rendered player. Returns float.MaxValue when nothing measurable
    /// exists.
    /// </summary>
    /// <summary>
    /// Measures the lowest world-Y of the live skinned geometry under <see cref="importedModelRoot"/>
    /// using per-vertex live skin math: Σ wᵢ·(boneᵢ.localToWorldMatrix·bindposeᵢ)·v.
    /// Mesh data (vertices, weights, bindposes, bones) is cached per renderer, the renderer list
    /// itself is cached (refreshed only on invalidation, never per frame), and only the world-Y row
    /// of each bone's skin matrix is composed per frame. Per-vertex scans are chunked across worker
    /// threads — min is exact for floats, so chunked partitioning returns the bit-identical minimum
    /// a single-threaded scan would — and skipped entirely when every bone's Y-row is bit-identical
    /// to the frame that produced the cached result, because the per-vertex result is a pure
    /// function of (rows, cached vertices, cached weights). Returns float.MaxValue when nothing
    /// measurable exists.
    /// </summary>
    private float MeasureLivePoseLowestY()
    {
        // Renderer-list cache: membership changes only when renderers are added/destroyed, never
        // when equipment toggles (the traversal includes inactive objects, so the per-frame
        // enabled/activeInHierarchy filter below still governs what is measured). Refreshed when
        // the model root changes (measureRenderersDirty set by EnsureImportedModel /
        // RemoveImportedModel), when a cached renderer has been destroyed, and on the periodic
        // rescan safety net for renderers added without an invalidation point.
        if (measureRenderersDirty || --framesUntilRendererRescan <= 0 || ContainsNullMeasureRenderer())
        {
            RefreshMeasureRendererCache();
            framesUntilRendererRescan = RendererRescanIntervalFrames;
        }

        float lowestWorldY = float.MaxValue;
        bool measuredAnyVertex = false;

        for (int i = 0; i < cachedMeasureRenderers.Count; i++)
        {
            Renderer renderer = cachedMeasureRenderers[i];
            if (renderer == null) continue; // destroyed between cache checks; skipping matches the live traversal
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;

            SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
            if (skinned != null && skinned.sharedMesh != null)
            {
                SkinnedMeshBinding binding = FindOrCreateSkinnedBinding(skinned);
                if (binding == null) continue;

                int boneCount = binding.rowBuffer.Length;
                for (int b = 0; b < boneCount; b++)
                {
                    Transform bone = binding.bones[b];
                    if (bone == null) { binding.rowBuffer[b] = Vector4.zero; continue; }
                    Matrix4x4 m = bone.localToWorldMatrix * binding.bindposes[b];
                    binding.rowBuffer[b] = new Vector4(m.m10, m.m11, m.m12, m.m13);
                }

                if (binding.hasCached && SkinnedRowsUnchanged(binding, boneCount))
                {
                    // Bit-identical rows to the measured frame ⇒ identical skinned geometry ⇒ the
                    // cached minimum is exact. No vertex work, no allocations.
                    measuredAnyVertex |= binding.hasMeasured;
                    if (binding.cachedLowest < lowestWorldY) lowestWorldY = binding.cachedLowest;
                    continue;
                }

                float lowest = RunSkinnedVertexScan(binding);
                binding.cachedLowest = lowest;
                binding.hasMeasured = true;
                Array.Copy(binding.rowBuffer, binding.prevRows, boneCount);
                binding.hasCached = true;

                if (lowest < lowestWorldY) lowestWorldY = lowest;
                measuredAnyVertex = true;
                continue;
            }

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            Mesh staticMesh = filter != null ? filter.sharedMesh : null;
            if (staticMesh == null) continue;

            StaticMeshBinding staticBinding = FindOrCreateStaticBinding(renderer, filter, staticMesh);
            if (staticBinding == null) continue;

            Matrix4x4 rendererToWorld = renderer.transform.localToWorldMatrix;
            if (staticBinding.hasCached && staticBinding.mesh == staticMesh && MatrixBitIdentical(ref staticBinding.lastMatrix, ref rendererToWorld))
            {
                // Bit-identical world matrix and same mesh ⇒ identical per-vertex result ⇒ cached
                // minimum exact. (Matrix4x4 == is epsilon-based; bit-compare keeps the skip safe.)
                measuredAnyVertex |= staticBinding.hasMeasured;
                if (staticBinding.cachedLowest < lowestWorldY) lowestWorldY = staticBinding.cachedLowest;
                continue;
            }

            float staticLowest = RunStaticVertexScan(staticBinding, rendererToWorld);
            staticBinding.cachedLowest = staticLowest;
            staticBinding.hasMeasured = true;
            staticBinding.lastMatrix = rendererToWorld;
            staticBinding.mesh = staticMesh;
            staticBinding.hasCached = true;

            if (staticLowest < lowestWorldY) lowestWorldY = staticLowest;
            measuredAnyVertex = true;
        }

        return measuredAnyVertex ? lowestWorldY : float.MaxValue;
    }

    private static bool SkinnedRowsUnchanged(SkinnedMeshBinding binding, int boneCount)
    {
        Vector4[] current = binding.rowBuffer;
        Vector4[] previous = binding.prevRows;
        for (int b = 0; b < boneCount; b++)
        {
            Vector4 a = current[b];
            Vector4 c = previous[b];
            // Bit-exact compare: Unity's Vector4 == operator is epsilon-based, which could
            // wrongly skip a sub-half-millimetre pose change. == on floats is exact.
            if (a.x != c.x || a.y != c.y || a.z != c.z || a.w != c.w) return false;
        }
        return true;
    }

    private static bool MatrixBitIdentical(ref Matrix4x4 a, ref Matrix4x4 b)
    {
        // Bit-exact compare: Unity's Matrix4x4 == operator is epsilon-based, which could
        // wrongly skip a sub-half-millimetre transform change. == on floats is exact.
        return a.m00 == b.m00 && a.m01 == b.m01 && a.m02 == b.m02 && a.m03 == b.m03 &&
               a.m10 == b.m10 && a.m11 == b.m11 && a.m12 == b.m12 && a.m13 == b.m13 &&
               a.m20 == b.m20 && a.m21 == b.m21 && a.m22 == b.m22 && a.m23 == b.m23 &&
               a.m30 == b.m30 && a.m31 == b.m31 && a.m32 == b.m32 && a.m33 == b.m33;
    }

    private float RunSkinnedVertexScan(SkinnedMeshBinding binding)
    {
        int vertexCount = binding.vertices.Length;
        if (vertexCount < ParallelVertexThreshold)
            return ScanSkinnedRange(binding, 0, vertexCount);
        return ScanSkinnedParallel(binding);
    }

    /// <summary>
    /// The exact per-vertex arithmetic from the original single-threaded implementation, verbatim,
    /// over [start, end). Static method so the cached chunk delegate captures only the binding.
    /// </summary>
    private static float ScanSkinnedRange(SkinnedMeshBinding binding, int start, int end)
    {
        Vector3[] vertices = binding.vertices;
        BoneWeight[] weights = binding.weights;
        Vector4[] rows = binding.rowBuffer;
        int boneCount = rows.Length;
        float lowest = float.MaxValue;
        for (int i = start; i < end; i++)
        {
            Vector3 p = vertices[i];
            BoneWeight w = weights[i];
            float y = 0f;
            float totalWeight = 0f;
            if (w.weight0 > 0f && w.boneIndex0 < boneCount)
            {
                Vector4 r = rows[w.boneIndex0];
                y += w.weight0 * (r.x * p.x + r.y * p.y + r.z * p.z + r.w);
                totalWeight += w.weight0;
            }
            if (w.weight1 > 0f && w.boneIndex1 < boneCount)
            {
                Vector4 r = rows[w.boneIndex1];
                y += w.weight1 * (r.x * p.x + r.y * p.y + r.z * p.z + r.w);
                totalWeight += w.weight1;
            }
            if (w.weight2 > 0f && w.boneIndex2 < boneCount)
            {
                Vector4 r = rows[w.boneIndex2];
                y += w.weight2 * (r.x * p.x + r.y * p.y + r.z * p.z + r.w);
                totalWeight += w.weight2;
            }
            if (w.weight3 > 0f && w.boneIndex3 < boneCount)
            {
                Vector4 r = rows[w.boneIndex3];
                y += w.weight3 * (r.x * p.x + r.y * p.y + r.z * p.z + r.w);
                totalWeight += w.weight3;
            }
            if (totalWeight > 0.001f && y < lowest) lowest = y;
        }
        return lowest;
    }

    private float ScanSkinnedParallel(SkinnedMeshBinding binding)
    {
        int vertexCount = binding.vertices.Length;
        int chunkCount = (vertexCount + ParallelMinChunkVertices - 1) / ParallelMinChunkVertices;
        if (binding.chunkMins == null || binding.chunkMins.Length != chunkCount)
            binding.chunkMins = new float[chunkCount];
        for (int c = 0; c < chunkCount; c++) binding.chunkMins[c] = float.MaxValue;
        try
        {
            Parallel.For(0, chunkCount, binding.chunkBody); // cached delegate: no per-frame allocation
        }
        catch (AggregateException)
        {
            // Should not happen (the scan body is read-only over cached arrays); fall back to the
            // exact single-threaded scan rather than dropping the correction.
            return ScanSkinnedRange(binding, 0, vertexCount);
        }
        float lowest = float.MaxValue;
        for (int c = 0; c < chunkCount; c++)
            if (binding.chunkMins[c] < lowest) lowest = binding.chunkMins[c];
        return lowest;
    }

    private static void ScanSkinnedChunk(SkinnedMeshBinding binding, int chunk)
    {
        int start = chunk * ParallelMinChunkVertices;
        int end = Math.Min(start + ParallelMinChunkVertices, binding.vertices.Length);
        binding.chunkMins[chunk] = ScanSkinnedRange(binding, start, end);
    }

    private float RunStaticVertexScan(StaticMeshBinding binding, Matrix4x4 rendererToWorld)
    {
        int vertexCount = binding.vertices.Length;
        if (vertexCount < ParallelVertexThreshold)
            return ScanStaticRange(binding, rendererToWorld, 0, vertexCount);

        int chunkCount = (vertexCount + ParallelMinChunkVertices - 1) / ParallelMinChunkVertices;
        if (binding.chunkMins == null || binding.chunkMins.Length != chunkCount)
            binding.chunkMins = new float[chunkCount];
        for (int c = 0; c < chunkCount; c++) binding.chunkMins[c] = float.MaxValue;
        binding.pendingMatrix = rendererToWorld; // read by the cached chunk body at call time
        try
        {
            Parallel.For(0, chunkCount, binding.chunkBody); // cached delegate: no per-frame allocation
        }
        catch (AggregateException)
        {
            return ScanStaticRange(binding, rendererToWorld, 0, vertexCount);
        }
        float lowest = float.MaxValue;
        for (int c = 0; c < chunkCount; c++)
            if (binding.chunkMins[c] < lowest) lowest = binding.chunkMins[c];
        return lowest;
    }

    /// <summary>
    /// The exact per-vertex arithmetic from the original implementation (MultiplyPoint3x4 kept
    /// verbatim for bit-exactness), over [start, end).
    /// </summary>
    private static float ScanStaticRange(StaticMeshBinding binding, Matrix4x4 rendererToWorld, int start, int end)
    {
        Vector3[] vertices = binding.vertices;
        float lowest = float.MaxValue;
        for (int i = start; i < end; i++)
        {
            float vertexWorldY = rendererToWorld.MultiplyPoint3x4(vertices[i]).y;
            if (vertexWorldY < lowest) lowest = vertexWorldY;
        }
        return lowest;
    }

    private static void ScanStaticChunk(StaticMeshBinding binding, int chunk)
    {
        int start = chunk * ParallelMinChunkVertices;
        int end = Math.Min(start + ParallelMinChunkVertices, binding.vertices.Length);
        binding.chunkMins[chunk] = ScanStaticRange(binding, binding.pendingMatrix, start, end);
    }

    private bool ContainsNullMeasureRenderer()
    {
        for (int i = 0; i < cachedMeasureRenderers.Count; i++)
            if (cachedMeasureRenderers[i] == null) return true;
        return false;
    }

    private void RefreshMeasureRendererCache()
    {
        measureRenderersDirty = false;
        cachedMeasureRenderers.Clear();
        // Prune bindings whose renderer was destroyed (moved here from the per-frame path).
        for (int i = skinnedBindings.Count - 1; i >= 0; i--)
            if (skinnedBindings[i].renderer == null) skinnedBindings.RemoveAt(i);
        for (int i = staticBindings.Count - 1; i >= 0; i--)
            if (staticBindings[i].renderer == null) staticBindings.RemoveAt(i);
        if (importedModelRoot == null) return;
        foreach (Renderer renderer in importedModelRoot.GetComponentsInChildren<Renderer>(true))
            cachedMeasureRenderers.Add(renderer);
    }

    private SkinnedMeshBinding FindOrCreateSkinnedBinding(SkinnedMeshRenderer skinned)
    {
        Mesh mesh = skinned.sharedMesh;
        if (mesh == null) return null;

        for (int i = 0; i < skinnedBindings.Count; i++)
        {
            SkinnedMeshBinding existing = skinnedBindings[i];
            if (existing.renderer != skinned) continue;
            // Per-frame validation is reference-only — the skinned.bones property allocates a
            // fresh array on every access, so it is read only when rebuilding. A mesh swap or a
            // destroyed bone rebuilds the binding. Bone reassignment with an unchanged mesh does
            // not occur at runtime (only rig setup assigns bones, which coincides with a model
            // root change and its invalidation points).
            if (existing.mesh == mesh && existing.bones.Length > 0 && existing.bones[0] != null)
                return existing;
            skinnedBindings.RemoveAt(i);
            break;
        }

        Transform[] bones = skinned.bones;
        if (bones == null || bones.Length == 0) return null;

        var binding = new SkinnedMeshBinding
        {
            renderer = skinned,
            mesh = mesh,
            vertices = mesh.vertices,
            weights = mesh.boneWeights,
            bindposes = mesh.bindposes,
            bones = bones,
        };
        int boneCount = Mathf.Min(bones.Length, binding.bindposes.Length);
        if (boneCount <= 0 || binding.vertices.Length == 0 || binding.weights.Length == 0) return null;
        binding.rowBuffer = new Vector4[boneCount];
        binding.prevRows = new Vector4[boneCount];
        binding.chunkBody = c => ScanSkinnedChunk(binding, c); // captures the stable binding only
        skinnedBindings.Add(binding);
        return binding;
    }

    private StaticMeshBinding FindOrCreateStaticBinding(Renderer renderer, MeshFilter filter, Mesh mesh)
    {
        for (int i = 0; i < staticBindings.Count; i++)
        {
            StaticMeshBinding existing = staticBindings[i];
            if (existing.renderer != renderer) continue;
            if (existing.filter == filter && existing.mesh == mesh) return existing;
            staticBindings.RemoveAt(i);
            break;
        }

        Vector3[] vertices = mesh.vertices; // Mesh.vertices copies; cached once per binding
        if (vertices.Length == 0) return null;

        var binding = new StaticMeshBinding
        {
            renderer = renderer,
            filter = filter,
            mesh = mesh,
            vertices = vertices,
        };
        binding.chunkBody = c => ScanStaticChunk(binding, c); // captures the stable binding only
        staticBindings.Add(binding);
        return binding;
    }

    /// <summary>
    /// Composes the transform chain from <paramref name="node"/> up to (excluding)
    /// <paramref name="stopAt"/> using authored rest locals: skeleton-table values for nodes the
    /// avatar knows about, current locals otherwise. Memoized per call via
    /// <paramref name="cache"/> because sibling bones share ancestors.
    /// </summary>
    private static Matrix4x4 ResolveRestChain(Transform node, Transform stopAt, Dictionary<Transform, Matrix4x4> cache, Dictionary<string, SkeletonBone> restBonesByName)
    {
        if (node == null || node == stopAt) return Matrix4x4.identity;
        Matrix4x4 cached;
        if (cache.TryGetValue(node, out cached)) return cached;

        SkeletonBone rest;
        Matrix4x4 local;
        if (restBonesByName != null && restBonesByName.TryGetValue(node.name, out rest))
            local = Matrix4x4.TRS(rest.position, rest.rotation, rest.scale);
        else
            local = Matrix4x4.TRS(node.localPosition, node.localRotation, node.localScale);

        Matrix4x4 chain = ResolveRestChain(node.parent, stopAt, cache, restBonesByName) * local;
        cache[node] = chain;
        return chain;
    }

    private void ApplyMaterialColors()
    {
        if (appearance == null) return;
        Transform visual = importedModelRoot != null ? importedModelRoot : legacyVisualRoot;
        if (visual == null) return;

        CricketTeamUniform team = ResolveTeam();
        bool isImported = visual == importedModelRoot;
        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            renderer.SetPropertyBlock(null);
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                renderer.SetPropertyBlock(null, materialIndex);
            for (int index = 0; index < materials.Length; index++)
            {
                Material material = materials[index];
                if (material == null) continue;
                bool hasAuthoredTexture = isImported && HasAuthoredTexture(material);
                bool isFacialFeature = IsFacialFeature(renderer.name, material.name);
                if (hasAuthoredTexture && !isFacialFeature) continue;

                if (hasAuthoredTexture)
                {
                    renderer.GetPropertyBlock(propertyBlock, index);
                    // Facial features carry authored UV layouts, so only their PBR finish is
                    // adjusted; shared asset properties are never written (MPB only).
                    ApplyFinish(propertyBlock, renderer.name, material.name);
                    renderer.SetPropertyBlock(propertyBlock, index);
                    changed = true;
                    continue;
                }

                if (!TryResolveColor(renderer.name, material.name, out Color color))
                    continue;

                renderer.GetPropertyBlock(propertyBlock, index);
                bool jersey = IsJersey(renderer.name, material.name);
                Texture2D pattern = jersey ? team?.JerseyPatternTexture : null;
                if (pattern != null)
                {
                    if (material.HasProperty(BaseMapId)) propertyBlock.SetTexture(BaseMapId, pattern);
                    if (material.HasProperty(MainTexId)) propertyBlock.SetTexture(MainTexId, pattern);
                    color = Color.white;
                }
                if (material.HasProperty(BaseColorId)) propertyBlock.SetColor(BaseColorId, color);
                else if (material.HasProperty(ColorId)) propertyBlock.SetColor(ColorId, color);
                ApplyFinish(propertyBlock, renderer.name, material.name);
                renderer.SetPropertyBlock(propertyBlock, index);
                changed = true;
            }
            if (materials.Length == 0) ApplyRendererNameColor(renderer);
            else if (changed) propertyBlock.Clear();
        }
    }

    private void ApplyIdentityMarkers()
    {
        Transform visual = importedModelRoot != null ? importedModelRoot : legacyVisualRoot;
        if (visual == null) return;
        CricketTeamUniform team = ResolveTeam();
        foreach (Transform child in visual.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "JerseyCrestSocket")
            {
                SpriteRenderer crest = child.GetComponent<SpriteRenderer>();
                if (team != null && team.Crest != null)
                {
                    if (crest == null) crest = child.gameObject.AddComponent<SpriteRenderer>();
                    crest.sprite = team.Crest;
                    crest.enabled = true;
                }
                else if (crest != null) crest.enabled = false;
                continue;
            }

            string label;
            float size;
            if (child.name == "JerseyNumberFront" || child.name == "JerseyNumberBack")
            {
                label = appearance.JerseyNumber.ToString("00");
                size = 0.12f;
            }
            else if (child.name == "PlayerNameBack")
            {
                label = appearance.DisplayName.ToUpperInvariant();
                size = 0.055f;
            }
            else continue;

            TextMesh text = child.GetComponent<TextMesh>();
            if (text == null) text = child.gameObject.AddComponent<TextMesh>();
            text.text = label;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontStyle = FontStyle.Bold;
            text.characterSize = size;
            text.fontSize = 64;
            text.color = team != null ? team.Secondary : Color.white;
        }
    }

    private void ApplyEquipmentVisibility()
    {
        Transform visual = importedModelRoot != null ? importedModelRoot : legacyVisualRoot;
        if (visual == null) return;
        foreach (Transform child in visual.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "HelmetRoot") child.gameObject.SetActive(appearance.WearsHelmet);
            else if (child.name == "BattingPadRoot") child.gameObject.SetActive(RequiresBatSocket(appearance.Role));
            else if (child.name == "BattingGloveRoot") child.gameObject.SetActive(RequiresBatSocket(appearance.Role));
            else if (child.name == "WicketkeepingGloveRoot" || child.name == "WicketkeepingPadRoot")
                child.gameObject.SetActive(appearance.WicketkeeperEquipment);
        }
    }

    private void ApplyRendererNameColor(Renderer renderer)
    {
        if (!TryResolveColor(renderer.name, string.Empty, out Color color)) return;
        renderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);
        renderer.SetPropertyBlock(propertyBlock);
        propertyBlock.Clear();
    }

    /// <summary>
    /// Team whose kit colours this instance should resolve. A temporary override (used for
    /// representative/franchise fixtures) wins over the appearance asset's own team; neither
    /// asset is ever written to.
    /// </summary>
    private CricketTeamUniform ResolveTeam()
    {
        if (teamOverrideForColors != null) return teamOverrideForColors;
        return appearance != null ? appearance.Team : null;
    }

    private bool TryResolveColor(string rendererName, string materialName, out Color color)
    {
        string key = (rendererName + " " + materialName).ToLowerInvariant();
        CricketTeamUniform team = ResolveTeam();
        if (ContainsAny(key, "grille", "internal padding", "helmetpadding", "skin detail", "tongue", "mouth"))
        {
            color = default;
            return false;
        }
        if (ContainsAny(key, "raised rib", "padrib", "finger guard", "glovefingerpad", "back pad"))
        {
            color = team != null ? Color.Lerp(team.Gloves, Color.white, 0.55f) : Color.white;
            return true;
        }
        if (ContainsAny(key, "pad strap", "padstrap"))
        {
            color = team != null ? team.Helmet : new Color(0.18f, 0.20f, 0.20f);
            return true;
        }
        // Facial features: fixed natural palette instead of team colours.
        if (ContainsAny(key, "iris", "pupil")) { color = new Color(0.14f, 0.09f, 0.06f); return true; }
        if (ContainsAny(key, "eyebrow", "eyelash")) { color = Color.Lerp(appearance.HairColor, Color.black, 0.35f); return true; }
        if (ContainsAny(key, "eyes", "sclera", "eyeball")) { color = new Color(0.92f, 0.91f, 0.89f); return true; }
        if (ContainsAny(key, "teeth")) { color = new Color(0.90f, 0.88f, 0.84f); return true; }
        if (ContainsAny(key, "skin", "face", "neck", "ear")) color = appearance.SkinTone;
        else if (ContainsAny(key, "facial hair", "beard", "moustache", "mustache")) color = appearance.FacialHairColor;
        else if (ContainsAny(key, "hair")) color = appearance.HairColor;
        else if (team != null && ContainsAny(key, "helmet", "cap")) color = team.Helmet;
        else if (team != null && ContainsAny(key, "glove", "keeper glove")) color = team.Gloves;
        else if (team != null && ContainsAny(key, "shoe", "boot", "sneaker") && !ContainsAny(key, "midsole", "outsole", "lace")) color = team.Shoes;
        else if (team != null && ContainsAny(key, "trouser", "pants", "short", "leg")) color = team.Trousers;
        else if (team != null && ContainsAny(key, "sleeve")) color = team.Sleeves;
        else if (team != null && ContainsAny(key, "pad", "guard")) color = team.Gloves;
        else if (team != null && ContainsAny(key, "number outline")) color = team.Primary;
        else if (team != null && ContainsAny(key, "collar", "cuff", "jersey number", "chest panel", "trim", "stripe", "crest")) color = team.Secondary;
        else if (team != null && ContainsAny(key, "jersey", "shirt", "torso", "fabric", "cloth")) color = team.Primary;
        else
        {
            color = default;
            return false;
        }
        return true;
    }

    private static bool HasAuthoredTexture(Material material)
    {
        if (material == null) return false;
        if (material.HasProperty(BaseMapId) && material.GetTexture(BaseMapId) != null) return true;
        if (material.HasProperty(MainTexId) && material.GetTexture(MainTexId) != null) return true;
        return material.mainTexture != null;
    }

    /// <summary>Face features whose authored UV layout must never be recoloured, only re-finished.</summary>
    private static bool IsFacialFeature(string rendererName, string materialName)
    {
        string key = (rendererName + " " + materialName).ToLowerInvariant();
        return ContainsAny(key, "eyes", "eyeball", "sclera", "iris", "pupil", "teeth", "tongue", "mouth");
    }

    /// <summary>
    /// Physical finish values pushed through the property block so matte cloth / skin / glossy
    /// eyes read correctly regardless of which shared material asset is bound. Never writes to
    /// the shared material — matches the kit-override contract of this component.
    /// </summary>
    private static void ApplyFinish(MaterialPropertyBlock block, string rendererName, string materialName)
    {
        string key = (rendererName + " " + materialName).ToLowerInvariant();
        float smoothness; float metallic;
        if (ContainsAny(key, "eyes", "eyeball", "sclera", "cornea")) { smoothness = 0.85f; metallic = 0f; }
        else if (ContainsAny(key, "iris", "pupil")) { smoothness = 0.55f; metallic = 0f; }
        else if (ContainsAny(key, "teeth")) { smoothness = 0.30f; metallic = 0f; }
        else if (ContainsAny(key, "skin", "face", "neck", "ear")) { smoothness = 0.29f; metallic = 0f; }
        else if (ContainsAny(key, "hair", "eyebrow", "eyelash", "beard", "moustache", "mustache")) { smoothness = 0.21f; metallic = 0f; }
        else if (ContainsAny(key, "helmet", "cap")) { smoothness = 0.45f; metallic = 0.08f; }
        else if (ContainsAny(key, "grille")) { smoothness = 0.55f; metallic = 0.85f; }
        else if (ContainsAny(key, "pad", "guard", "glove")) { smoothness = 0.25f; metallic = 0f; }
        else if (ContainsAny(key, "jersey", "shirt", "torso", "fabric", "cloth", "collar", "cuff", "sleeve", "trim", "stripe")) { smoothness = 0.16f; metallic = 0f; }
        else if (ContainsAny(key, "trouser", "pants", "short")) { smoothness = 0.18f; metallic = 0f; }
        else if (ContainsAny(key, "shoe", "boot", "sneaker")) { smoothness = 0.30f; metallic = 0f; }
        else if (ContainsAny(key, "bat", "willow")) { smoothness = 0.22f; metallic = 0f; }
        else { smoothness = 0.22f; metallic = 0f; }
        if (block == null) return;
        block.SetFloat(SmoothnessId, smoothness);
        block.SetFloat(MetallicId, metallic);
    }

    private static bool IsJersey(string rendererName, string materialName)
    {
        string key = (rendererName + " " + materialName).ToLowerInvariant();
        if (ContainsAny(key, "collar", "cuff", "number", "outline", "trim", "button", "placket"))
            return false;
        return ContainsAny(key, "jersey", "shirt", "torso", "upper body");
    }

    private static bool ContainsAny(string text, params string[] tokens)
    {
        foreach (string token in tokens)
            if (text.IndexOf(token, StringComparison.Ordinal) >= 0) return true;
        return false;
    }
}
