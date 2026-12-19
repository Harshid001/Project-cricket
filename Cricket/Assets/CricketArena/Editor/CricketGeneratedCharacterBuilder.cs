using System;
using System.IO;
using CricketArena.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CricketArena.CharacterArt
{
    /// <summary>Builds reusable prefabs from the original rigged human character FBXs.</summary>
    public static class CricketGeneratedCharacterBuilder
    {
        private const string SourceFolder = "Assets/_Cricket/Art/Characters/Players/";
        private const string PrefabFolder = "Assets/_Cricket/Prefabs/Players";

        private static readonly string[] CharacterFiles =
        {
            "Ayaan_Roy.fbx", "Kofi_Mensah.fbx", "Elias_Okoro.fbx"
        };

        [MenuItem("Tools/Cricket Arena/Build Humanoid Player Prefabs")]
        public static void BuildHumanoidPlayerPrefabs() => BuildHumanoidPlayerPrefabs(true);

        public static void BuildHumanoidPlayerPrefabs(bool showDialog)
        {
            EnsureFolder(PrefabFolder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (string file in CharacterFiles)
            {
                string modelPath = SourceFolder + file;
                if (!File.Exists(modelPath))
                {
                    Debug.LogError("Missing generated character FBX: " + modelPath);
                    continue;
                }

                ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
                bool reimport = false;
                if (importer != null)
                {
                    if (importer.animationType != ModelImporterAnimationType.Human ||
                        importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel ||
                        !importer.importAnimation || importer.optimizeGameObjects ||
                        importer.meshCompression != ModelImporterMeshCompression.Off)
                    {
                        importer.animationType = ModelImporterAnimationType.Human;
                        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                        importer.importAnimation = true;
                        importer.optimizeGameObjects = false;
                        importer.meshCompression = ModelImporterMeshCompression.Off;
                        reimport = true;
                    }
                }
                if (reimport) importer.SaveAndReimport();
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (source == null)
                {
                    Debug.LogError("Unity could not load character model: " + modelPath);
                    continue;
                }

                GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (instance == null)
                {
                    Debug.LogError("Unity could not instantiate imported character: " + modelPath);
                    continue;
                }

                try
                {
                    Animator animator = instance.GetComponentInChildren<Animator>(true);
                    if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                    {
                        Debug.LogError("Character needs a valid Humanoid Avatar before prefab creation: " + modelPath);
                        continue;
                    }

                    string avatarName = animator.avatar.name;
                    string modelId = Path.GetFileNameWithoutExtension(file);
                    instance.name = modelId + " Character Mesh";
                    animator.applyRootMotion = false;
                    SanitizeCharacterMaterials(instance, modelId);
                    EnsureBatGripSocket(animator);
                    if (modelId == "Ayaan_Roy" || modelId == "Elias_Okoro")
                        CricketCharacterEquipmentBuilder.AddBattingEquipment(instance, animator);

                    GameObject prefabRoot = new GameObject(Path.GetFileNameWithoutExtension(file) + " Player");
                    instance.transform.SetParent(prefabRoot.transform, false);
                    string prefabPath = PrefabFolder + "/" + Path.GetFileNameWithoutExtension(file) + ".prefab";
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                    Debug.Log("Built Humanoid cricket character prefab: " + prefabPath + " (" + avatarName + ")");
                    UnityEngine.Object.DestroyImmediate(prefabRoot);
                }
                finally
                {
                    if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
                }
            }

            AssetDatabase.SaveAssets();
            CricketCharacterCatalogBuilder.EnsureCatalogAssets();
            if (showDialog)
                EditorUtility.DisplayDialog("Cricket character models",
                    "Built the Humanoid prefabs for the batsman, bowler and wicketkeeper. Check the Console for Avatar validation results.", "OK");
        }

        [MenuItem("Tools/Cricket Arena/Apply Humanoid Characters to Active Scene")]
        public static void ApplyHumanoidCharactersToActiveScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Cricket character models", "Stop Play mode before replacing the scene player visuals.", "OK");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                EditorUtility.DisplayDialog("Cricket character models", "Open a cricket scene before applying the Humanoid characters.", "OK");
                return;
            }

            CricketArenaVisualUpgrade.ApplyCharacterModels(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorUtility.DisplayDialog("Cricket character models", "Applied the rigged batter and bowler to the active scene and saved it.", "OK");
        }

        /// <summary>
        /// Detaches materials from the FBX remap (embedded materials are transient), persists
        /// sanitized copies per character, and enforces physical daylight-safe PBR profiles:
        /// matte skin, non-metallic cloth, glossy-only eyes, matte hair. Kept out of Play Mode —
        /// this runs once per prefab rebuild, never at runtime, so shared assets are stable.
        /// </summary>
        private static void SanitizeCharacterMaterials(GameObject instance, string modelId)
        {
            string folder = PrefabFolder + "/Materials";
            EnsureFolder(folder);
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];
                    if (source == null) continue;
                    string assetName = modelId + "_" + SanitizeFileName(source.name) + ".mat";
                    string path = folder + "/" + assetName;
                    Material persistent = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (persistent == null)
                    {
                        persistent = new Material(source.shader) { name = Path.GetFileNameWithoutExtension(assetName) };
                        if (source.HasProperty("_BaseMap") && source.GetTexture("_BaseMap") != null)
                            persistent.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                        else if (source.mainTexture != null) persistent.mainTexture = source.mainTexture;
                        AssetDatabase.CreateAsset(persistent, path);
                    }
                    ApplyPbrProfile(persistent, source.name.ToLowerInvariant());
                    materials[i] = persistent;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        private static void ApplyPbrProfile(Material material, string key)
        {
            float smoothness; float metallic;
            if (Contains(key, "eyes", "eyeball", "sclera", "cornea")) { smoothness = 0.85f; metallic = 0f; }
            else if (Contains(key, "iris", "pupil")) { smoothness = 0.55f; metallic = 0f; }
            else if (Contains(key, "teeth")) { smoothness = 0.30f; metallic = 0f; }
            else if (Contains(key, "skin", "face", "neck", "ear", "body")) { smoothness = 0.29f; metallic = 0f; }
            else if (Contains(key, "hair", "eyebrow", "eyelash", "beard", "moustache", "mustache")) { smoothness = 0.21f; metallic = 0f; }
            else if (Contains(key, "jersey", "shirt", "fabric", "cloth", "uniform")) { smoothness = 0.16f; metallic = 0f; }
            else if (Contains(key, "trouser", "pants", "short")) { smoothness = 0.18f; metallic = 0f; }
            else if (Contains(key, "shoe", "boot", "sneaker")) { smoothness = 0.30f; metallic = 0f; }
            else { smoothness = 0.26f; metallic = 0f; }

            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 1f);
            if (material.HasProperty("_EnvReflections")) material.SetFloat("_EnvReflections", 1f);
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Replace(' ', '_');
        }

        private static bool Contains(string text, params string[] tokens)
        {
            foreach (string token in tokens)
                if (text.IndexOf(token, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static void EnsureBatGripSocket(Animator animator)
        {
            Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (rightHand == null)
            {
                Debug.LogWarning("Imported character has no mapped right hand; no bat grip socket was added.", animator);
                return;
            }

            Transform existing = rightHand.Find("BatGripSocket");
            if (existing == null)
            {
                existing = new GameObject("BatGripSocket").transform;
                existing.SetParent(rightHand, false);
            }

            Vector3 handleDir = new Vector3(0.05f, 0.25f, 1f).normalized;
            Vector3 palmCenter = new Vector3(0.022f, 0.076f, -0.006f);
            Vector3 orthoFace = Vector3.ProjectOnPlane(new Vector3(0.75f, 0.55f, 0f), handleDir).normalized;
            existing.localPosition = palmCenter - handleDir * 0.12f;
            existing.localRotation = Quaternion.LookRotation(orthoFace, handleDir);
            existing.localScale = Vector3.one;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string folder = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent)) AssetDatabase.CreateFolder(parent, folder);
        }
    }
}
