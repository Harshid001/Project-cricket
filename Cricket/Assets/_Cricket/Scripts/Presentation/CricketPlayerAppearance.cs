using UnityEngine;

public enum CricketPlayerRole
{
    OpeningBatsman,
    MiddleOrderBatsman,
    PowerHitter,
    FastBowler,
    SwingBowler,
    SpinBowler,
    AllRounder,
    Wicketkeeper
}

public enum CricketPlayerBuild
{
    Lean,
    Athletic,
    Powerful,
    Agile
}

/// <summary>
/// Identity and equipment configuration for one fictional player. Assign a rigged FBX prefab
/// with a Unity Humanoid Avatar to supply the actual character geometry.
/// </summary>
[CreateAssetMenu(menuName = "Cricket/Player Appearance", fileName = "PlayerAppearance")]
public sealed class CricketPlayerAppearance : ScriptableObject
{
    [SerializeField] private string playerId;
    [SerializeField] private string displayName;
    [SerializeField] private int jerseyNumber = 1;
    [SerializeField] private CricketPlayerRole role;
    [SerializeField] private CricketPlayerBuild build = CricketPlayerBuild.Athletic;
    [SerializeField, Range(1.58f, 2.05f)] private float heightMeters = 1.8f;
    [SerializeField, Range(1f, 2.5f), Tooltip("Measured source height of the imported Humanoid prefab in metres.")]
    private float modelSourceHeightMeters = 1.8f;
    [SerializeField, Tooltip("World-space offset in metres for the imported prefab origin. The default centres a ground-origin model on the player root.")]
    private Vector3 modelWorldOffsetMeters = new Vector3(0f, -0.9f, 0f);
    [SerializeField, Tooltip("Optional local rotation correction for the imported model, in degrees.")]
    private Vector3 modelLocalEulerAngles;
    [SerializeField] private Color skinTone = new Color(0.48f, 0.31f, 0.22f);
    [SerializeField] private Color hairColor = new Color(0.12f, 0.09f, 0.07f);
    [SerializeField] private Color facialHairColor = new Color(0.12f, 0.09f, 0.07f);
    [SerializeField] private CricketTeamUniform team;
    [SerializeField] private bool wearsHelmet;
    [SerializeField] private bool wicketkeeperEquipment;
    [SerializeField, Tooltip("Imported, animation-ready character prefab. Its FBX rig must be set to Humanoid and include an Avatar.")]
    private GameObject humanoidModelPrefab;

    public string PlayerId => playerId;
    public string DisplayName => displayName;
    public int JerseyNumber => jerseyNumber;
    public CricketPlayerRole Role => role;
    public CricketPlayerBuild Build => build;
    public float HeightMeters => heightMeters;
    public float ModelSourceHeightMeters => modelSourceHeightMeters;
    public Vector3 ModelWorldOffsetMeters => modelWorldOffsetMeters;
    public Vector3 ModelLocalEulerAngles => modelLocalEulerAngles;
    public Color SkinTone => skinTone;
    public Color HairColor => hairColor;
    public Color FacialHairColor => facialHairColor;
    public CricketTeamUniform Team => team;
    public bool WearsHelmet => wearsHelmet;
    public bool WicketkeeperEquipment => wicketkeeperEquipment;
    public GameObject HumanoidModelPrefab => humanoidModelPrefab;

#if UNITY_EDITOR
    public void SetDefinition(string id, string playerName, int number, CricketPlayerRole playerRole,
        CricketPlayerBuild playerBuild, float height, Color skin, Color hair, Color facialHair,
        CricketTeamUniform playerTeam, bool helmet, bool keeper, GameObject modelPrefab = null)
    {
        playerId = id;
        displayName = playerName;
        jerseyNumber = number;
        role = playerRole;
        build = playerBuild;
        heightMeters = height;
        skinTone = skin;
        hairColor = hair;
        facialHairColor = facialHair;
        team = playerTeam;
        wearsHelmet = helmet;
        wicketkeeperEquipment = keeper;
        humanoidModelPrefab = modelPrefab;
    }

    public void SetImportedModel(GameObject modelPrefab, float sourceHeightMeters,
        Vector3? worldOffsetMeters = null, Vector3? localEulerAngles = null)
    {
        humanoidModelPrefab = modelPrefab;
        modelSourceHeightMeters = Mathf.Max(0.1f, sourceHeightMeters);
        if (worldOffsetMeters.HasValue) modelWorldOffsetMeters = worldOffsetMeters.Value;
        if (localEulerAngles.HasValue) modelLocalEulerAngles = localEulerAngles.Value;
    }
#endif
}
