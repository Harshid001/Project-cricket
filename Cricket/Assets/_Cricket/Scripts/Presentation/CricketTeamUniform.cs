using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum CricketUniformPattern
{
    Solid,
    ShoulderBands,
    ChestHoop,
    Pinstripes
}

/// <summary>Reusable, fictional team kit colors and branding for player appearances.</summary>
[CreateAssetMenu(menuName = "Cricket/Team Uniform", fileName = "TeamUniform")]
public sealed class CricketTeamUniform : ScriptableObject
{
    [SerializeField] private string teamId;
    [SerializeField] private string displayName;
    [SerializeField] private Color primary = Color.white;
    [SerializeField] private Color secondary = Color.gray;
    [SerializeField] private Color sleeves = Color.white;
    [SerializeField] private Color trousers = Color.white;
    [SerializeField] private Color helmet = Color.black;
    [SerializeField] private Color gloves = Color.white;
    [SerializeField] private Color shoes = Color.black;
    [SerializeField] private CricketUniformPattern pattern;
    [SerializeField] private Texture2D jerseyPatternTexture;
    [SerializeField] private Sprite crest;

    public string TeamId => teamId;
    public string DisplayName => displayName;
    public Color Primary => primary;
    public Color Secondary => secondary;
    public Color Sleeves => sleeves;
    public Color Trousers => trousers;
    public Color Helmet => helmet;
    public Color Gloves => gloves;
    public Color Shoes => shoes;
    public CricketUniformPattern Pattern => pattern;
    public Texture2D JerseyPatternTexture => jerseyPatternTexture;
    public Sprite Crest => crest;

#if UNITY_EDITOR
    public void SetDefinition(string id, string teamName, Color main, Color trim,
        Color sleeveColor, Color trouserColor, Color helmetColor, Color gloveColor,
        Color shoeColor, CricketUniformPattern kitPattern, Texture2D patternTexture, Sprite teamCrest = null)
    {
        teamId = id;
        displayName = teamName;
        primary = main;
        secondary = trim;
        sleeves = sleeveColor;
        trousers = trouserColor;
        helmet = helmetColor;
        gloves = gloveColor;
        shoes = shoeColor;
        pattern = kitPattern;
        jerseyPatternTexture = patternTexture;
        crest = teamCrest;
        RegenerateJerseyPatternTexture();
    }

    private void OnValidate() => RegenerateJerseyPatternTexture();

    private void RegenerateJerseyPatternTexture()
    {
        if (jerseyPatternTexture == null) return;
        int width = jerseyPatternTexture.width;
        int height = jerseyPatternTexture.height;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float v = y / (float)height;
                bool accent = pattern switch
                {
                    CricketUniformPattern.ShoulderBands => v > 0.77f && v < 0.87f || v > 0.70f && v < 0.74f,
                    CricketUniformPattern.ChestHoop => v > 0.40f && v < 0.57f,
                    CricketUniformPattern.Pinstripes => x % Mathf.Max(8, width / 8) < Mathf.Max(1, width / 96),
                    _ => false
                };
                float weave = ((x * 17 + y * 31 + (x * y % 19) * 7) & 15) / 1000f;
                Color color = accent ? secondary : primary;
                pixels[y * width + x] = new Color(
                    Mathf.Clamp01(color.r + weave), Mathf.Clamp01(color.g + weave),
                    Mathf.Clamp01(color.b + weave), 1f);
            }
        jerseyPatternTexture.SetPixels(pixels);
        jerseyPatternTexture.Apply(true, false);
#if UNITY_EDITOR
        EditorUtility.SetDirty(jerseyPatternTexture);
#endif
    }
#endif
}
