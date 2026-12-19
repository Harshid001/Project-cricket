using System.IO;
using UnityEditor;
using UnityEngine;

namespace CricketArena.EditorTools
{
    /// <summary>Creates the fictional demo team kits and eight reusable identity profiles.</summary>
    public static class CricketCharacterCatalogBuilder
    {
        private const string TeamFolder = "Assets/_Cricket/Config/Teams";
        private const string PlayerFolder = "Assets/_Cricket/Config/Players";

        [MenuItem("Tools/Cricket Arena/Create Player Appearance Catalog")]
        public static void CreateCatalog()
        {
            EnsureCatalogAssets();
            CricketArena.CharacterArt.CricketGeneratedCharacterBuilder.BuildHumanoidPlayerPrefabs(false);
            EditorUtility.DisplayDialog("Cricket character catalog",
                "Created two fictional team kits and eight player identity profiles, and built Humanoid prefabs for the batsman, bowler and wicketkeeper.", "OK");
        }

        public static void EnsureCatalogAssets()
        {
            EnsureFolder("Assets/_Cricket/Config");
            EnsureFolder(TeamFolder);
            EnsureFolder(PlayerFolder);

            CricketTeamUniform meridian = EnsureTeam("Meridian", "Meridian Athletic Club",
                Hex("#176C73"), Hex("#E8BC67"), Hex("#E8BC67"), Hex("#23383A"), Hex("#123B41"), Hex("#F2EBDD"), Hex("#18292A"), CricketUniformPattern.ShoulderBands);
            CricketTeamUniform redcliff = EnsureTeam("Redcliff", "Redcliff Comets",
                Hex("#8B3343"), Hex("#E6D8C3"), Hex("#E6D8C3"), Hex("#35323A"), Hex("#48202B"), Hex("#F0E5D4"), Hex("#22242B"), CricketUniformPattern.ChestHoop);

            EnsurePlayer("Ayaan_Roy", "Ayaan Roy", 18, CricketPlayerRole.OpeningBatsman, CricketPlayerBuild.Athletic, 1.78f, Hex("#8D5C3F"), Hex("#20150F"), Hex("#20150F"), meridian, true, false);
            EnsurePlayer("Tomas_Vale", "Tomas Vale", 7, CricketPlayerRole.MiddleOrderBatsman, CricketPlayerBuild.Lean, 1.83f, Hex("#D0A27B"), Hex("#563B2D"), Hex("#563B2D"), meridian, true, false);
            EnsurePlayer("Jamil_Cruz", "Jamil Cruz", 44, CricketPlayerRole.PowerHitter, CricketPlayerBuild.Powerful, 1.86f, Hex("#6B4332"), Hex("#17120F"), Hex("#17120F"), meridian, true, false);
            EnsurePlayer("Kofi_Mensah", "Kofi Mensah", 12, CricketPlayerRole.FastBowler, CricketPlayerBuild.Powerful, 1.94f, Hex("#70472F"), Hex("#17120E"), Hex("#17120E"), redcliff, false, false);
            EnsurePlayer("Ravi_Sen", "Ravi Sen", 29, CricketPlayerRole.SwingBowler, CricketPlayerBuild.Athletic, 1.82f, Hex("#AD7957"), Hex("#211710"), Hex("#211710"), redcliff, false, false);
            EnsurePlayer("Mateo_Silva", "Mateo Silva", 8, CricketPlayerRole.SpinBowler, CricketPlayerBuild.Lean, 1.74f, Hex("#C68B67"), Hex("#3B2419"), Hex("#3B2419"), meridian, false, false);
            EnsurePlayer("Dev_Nair", "Dev Nair", 23, CricketPlayerRole.AllRounder, CricketPlayerBuild.Athletic, 1.79f, Hex("#A97654"), Hex("#251A14"), Hex("#251A14"), redcliff, false, false);
            EnsurePlayer("Elias_Okoro", "Elias Okoro", 1, CricketPlayerRole.Wicketkeeper, CricketPlayerBuild.Agile, 1.76f, Hex("#865638"), Hex("#1A120D"), Hex("#1A120D"), meridian, true, true);

            AssignGeneratedModel("Ayaan_Roy", "Ayaan_Roy", 1.71f);
            AssignGeneratedModel("Tomas_Vale", "Ayaan_Roy", 1.71f);
            AssignGeneratedModel("Jamil_Cruz", "Ayaan_Roy", 1.71f);
            AssignGeneratedModel("Dev_Nair", "Ayaan_Roy", 1.71f);
            AssignGeneratedModel("Kofi_Mensah", "Kofi_Mensah", 1.70f);
            AssignGeneratedModel("Ravi_Sen", "Kofi_Mensah", 1.70f);
            AssignGeneratedModel("Mateo_Silva", "Kofi_Mensah", 1.70f);
            AssignGeneratedModel("Elias_Okoro", "Elias_Okoro", 1.70f);

            AssetDatabase.SaveAssets();
        }

        private static void AssignGeneratedModel(string playerId, string modelId, float measuredSourceHeight)
        {
            CricketPlayerAppearance player = AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(PlayerFolder + "/" + playerId + ".asset");
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Cricket/Prefabs/Players/" + modelId + ".prefab");
            if (player == null || model == null) return;
            if (player.HumanoidModelPrefab != null)
            {
                if (Mathf.Approximately(player.ModelSourceHeightMeters, 1.69f))
                {
                    player.SetImportedModel(player.HumanoidModelPrefab, measuredSourceHeight);
                    EditorUtility.SetDirty(player);
                }
                return;
            }

            player.SetImportedModel(model, measuredSourceHeight, new Vector3(0f, -0.9f, 0f));
            EditorUtility.SetDirty(player);
        }

        public static CricketPlayerAppearance GetProfile(CricketPlayerRole role)
        {
            EnsureCatalogAssets();
            string id = role switch
            {
                CricketPlayerRole.OpeningBatsman => "Ayaan_Roy",
                CricketPlayerRole.MiddleOrderBatsman => "Tomas_Vale",
                CricketPlayerRole.PowerHitter => "Jamil_Cruz",
                CricketPlayerRole.FastBowler => "Kofi_Mensah",
                CricketPlayerRole.SwingBowler => "Ravi_Sen",
                CricketPlayerRole.SpinBowler => "Mateo_Silva",
                CricketPlayerRole.AllRounder => "Dev_Nair",
                CricketPlayerRole.Wicketkeeper => "Elias_Okoro",
                _ => "Ayaan_Roy"
            };
            return AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(PlayerFolder + "/" + id + ".asset");
        }

        private static CricketTeamUniform EnsureTeam(string id, string name, Color primary, Color secondary,
            Color sleeve, Color trousers, Color helmet, Color gloves, Color shoes, CricketUniformPattern pattern)
        {
            string path = TeamFolder + "/" + id + "Uniform.asset";
            CricketTeamUniform team = AssetDatabase.LoadAssetAtPath<CricketTeamUniform>(path);
            if (team != null)
            {
                if (team.JerseyPatternTexture == null)
                {
                    Texture2D savedPattern = EnsurePatternTexture(id, team.Pattern, team.Primary, team.Secondary);
                    team.SetDefinition(team.TeamId, team.DisplayName, team.Primary, team.Secondary,
                        team.Sleeves, team.Trousers, team.Helmet, team.Gloves, team.Shoes,
                        team.Pattern, savedPattern, team.Crest);
                    EditorUtility.SetDirty(team);
                }
                return team;
            }

            Texture2D patternTexture = EnsurePatternTexture(id, pattern, primary, secondary);
            team = ScriptableObject.CreateInstance<CricketTeamUniform>();
            team.name = id + " Uniform";
            AssetDatabase.CreateAsset(team, path);
            team.SetDefinition(id, name, primary, secondary, sleeve, trousers, helmet, gloves, shoes, pattern, patternTexture);
            EditorUtility.SetDirty(team);
            return team;
        }

        private static Texture2D EnsurePatternTexture(string id, CricketUniformPattern pattern, Color primary, Color secondary)
        {
            const int size = 512;
            string path = TeamFolder + "/" + id + "JerseyPattern.asset";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
                {
                    name = id + " Jersey Pattern",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear,
                    anisoLevel = 8
                };
                AssetDatabase.CreateAsset(texture, path);
            }
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.anisoLevel = 8;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    bool accent = pattern switch
                    {
                        CricketUniformPattern.ShoulderBands => v > 0.76f && v < 0.87f || v > 0.69f && v < 0.73f,
                        CricketUniformPattern.ChestHoop => v > 0.40f && v < 0.57f,
                        CricketUniformPattern.Pinstripes => x % 64 < 6,
                        _ => false
                    };
                    // Fabric weave: alternating warp/weft thread shading + soft thread noise,
                    // so the cloth reads as knit rather than flat plastic under daylight.
                    float warpWeft = (Mathf.Sin(x * Mathf.PI) * Mathf.Sin(y * Mathf.PI)) * 0.5f + 0.5f;
                    float threadNoise = Mathf.Sin(x * 0.7f + Mathf.Sin(y * 0.9f) * 2f) * 0.5f + 0.5f;
                    float weave = Mathf.Lerp(0.02f, 0.075f, warpWeft * 0.6f + threadNoise * 0.4f);
                    Color color = accent ? secondary : primary;
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(color.r + weave), Mathf.Clamp01(color.g + weave),
                        Mathf.Clamp01(color.b + weave), 1f);
                }

            texture.SetPixels(pixels);
            texture.Apply(true, false);
            EditorUtility.SetDirty(texture);
            EnsureFabricWeaveNormal(id);
            return texture;
        }

        /// <summary>Matching weave bump map so the jersey pattern catches grazing light as fabric.</summary>
        private static void EnsureFabricWeaveNormal(string id)
        {
            const int size = 512;
            string path = TeamFolder + "/" + id + "JerseyWeaveNormal.asset";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
                {
                    name = id + " Jersey Weave Normal",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear,
                    anisoLevel = 8
                };
                AssetDatabase.CreateAsset(texture, path);
            }

            // Height field of interlaced threads, sampled with central differences.
            var heights = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // 8px thread period, alternate over/under like plain weave.
                    float threadX = Mathf.Sin(x * Mathf.PI * 2f / 8f);
                    float threadY = Mathf.Sin(y * Mathf.PI * 2f / 8f);
                    float overUnder = ((x / 8) + (y / 8)) % 2 == 0 ? 1f : -1f;
                    heights[y * size + x] = Mathf.Max(threadX * overUnder, threadY * -overUnder) * 0.5f + 0.5f;
                }

            var pixels = new Color[size * size];
            const float strength = 1.4f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float hL = heights[y * size + (x + size - 1) % size];
                    float hR = heights[y * size + (x + 1) % size];
                    float hD = heights[(y + size - 1) % size * size + x];
                    float hU = heights[(y + 1) % size * size + x];
                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }

            texture.SetPixels(pixels);
            texture.Apply(true, false);
            EditorUtility.SetDirty(texture);
        }

        private static void EnsurePlayer(string id, string name, int number, CricketPlayerRole role,
            CricketPlayerBuild build, float height, Color skin, Color hair, Color facialHair,
            CricketTeamUniform team, bool helmet, bool wicketkeeper)
        {
            string path = PlayerFolder + "/" + id + ".asset";
            CricketPlayerAppearance player = AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(path);
            if (player != null) return;
            player = ScriptableObject.CreateInstance<CricketPlayerAppearance>();
            player.name = id;
            AssetDatabase.CreateAsset(player, path);
            player.SetDefinition(id, name, number, role, build, height, skin, hair, facialHair, team, helmet, wicketkeeper);
            EditorUtility.SetDirty(player);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string folder = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, folder);
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out Color color);
            return color;
        }
    }
}
