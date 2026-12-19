using System.IO;
using CricketGame.Gameplay;
using CricketGame.Gameplay.Fielding;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor setup for the stadium match: drops the Phase 3
/// <c>CricketStadiumMatchController</c> into <c>CricketPrototypeStadium.unity</c>,
/// wires its scene references, and disables the legacy <c>CricketMatchCamera</c>
/// rig so the <c>CricketCameraDirector</c>'s rig set owns rendering.
/// Idempotent: running it repeatedly repairs wiring without duplicating components.
/// </summary>
public static class CricketStadiumMatchSetup
{
    private const string ScenePath = "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity";
    private const string BallPrefabPath = "Assets/_Cricket/Prefabs/CricketBall.prefab";
    private const string ControllerObjectName = "Cricket Stadium Match Controller";

    [MenuItem("Tools/Cricket Arena/Setup Stadium Match Controller")]
    public static void Setup()
    {
        if (!File.Exists(ScenePath))
        {
            EditorUtility.DisplayDialog("Cricket Arena setup",
                "The merged stadium scene is missing. Run Tools/Cricket Arena/Merge Stadium With Prototype first.", "OK");
            return;
        }

        EditorSceneManager.SaveOpenScenes();
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        GameObject controllerObject = LocateControllerObject(scene);
        CricketStadiumMatchController controller = controllerObject.GetComponent<CricketStadiumMatchController>();
        bool added = controller == null;
        if (controller == null)
            controller = controllerObject.AddComponent<CricketStadiumMatchController>();

        SerializedObject serialized = new SerializedObject(controller);
        int wired = 0;
        wired += WireReference(serialized, "ballPrefab", LoadPrefabRigidbody());
        wired += WireReference(serialized, "batter", FindObject("Batter Placeholder"));
        wired += WireReference(serialized, "bowler", FindObject("Bowler Placeholder"));
        wired += WireReference(serialized, "bat", FindObjectUnder("Batter Placeholder", "Bat Placeholder")
                                              ?? FindObject("Bat Placeholder"));
        wired += WireReference(serialized, "ballReleasePoint", FindObject("Ball Release Point")
                                              ?? FindObject("BallReleasePoint"));
        wired += WireReference(serialized, "bowlerRunUpMark", FindObjectUnder("Anchors", "BowlerRunUpStart")
                                              ?? FindObject("BowlerRunUpStart"));
        serialized.ApplyModifiedPropertiesWithoutUndo();

        DisableLegacyMatchCamera();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string summary = added
            ? "Added " + ControllerObjectName + " and wired"
            : "Verified existing " + ControllerObjectName + " wiring:";
        Debug.Log("[CricketStadiumMatchSetup] " + summary + " " + wired + " scene references. " +
                  "Legacy CricketMatchCamera on Main Camera is disabled (the CricketCameraDirector rig set " +
                  "owns rendering; the Camera GameObject itself is untouched). " +
                  "The coordinator bootstraps every landed phase component at runtime, so no further " +
                  "scene wiring is required. Saved to " + ScenePath + ".");
    }

    /// <summary>Finds or creates the dedicated controller GameObject.</summary>
    private static GameObject LocateControllerObject(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == ControllerObjectName)
                return root;
        }

        GameObject created = new GameObject(ControllerObjectName);
        return created;
    }

    /// <summary>Loads the CricketBall prefab's Rigidbody (the component the bowling controller instantiates).</summary>
    private static Rigidbody LoadPrefabRigidbody()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BallPrefabPath);
        return prefab != null ? prefab.GetComponent<Rigidbody>() : null;
    }

    /// <summary>Writes one object reference into the controller's serialized fields. Returns 1 when wired.</summary>
    private static int WireReference(SerializedObject serialized, string propertyPath, Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyPath);
        if (property == null)
        {
            Debug.LogWarning("[CricketStadiumMatchSetup] Controller has no serialized field named '" + propertyPath + "'.");
            return 0;
        }

        if (value == null)
        {
            Debug.LogWarning("[CricketStadiumMatchSetup] Could not resolve a scene/prefab reference for '" +
                             propertyPath + "'. The coordinator will fall back to its runtime lookup.");
            return 0;
        }

        if (property.objectReferenceValue == value)
            return 0;

        property.objectReferenceValue = value;
        return 1;
    }

    /// <summary>Finds an active-or-inactive scene object by exact name, scanning all roots.</summary>
    private static Transform FindObject(string name)
    {
        GameObject found = GameObject.Find(name);
        if (found != null)
            return found.transform;

        // GameObject.Find only sees active objects; fall back to a full hierarchy scan.
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (!scene.IsValid() || !scene.isLoaded)
                continue;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
                {
                    if (candidate != null && candidate.name == name)
                        return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>Resolves a child of a named parent by exact name.</summary>
    private static Transform FindObjectUnder(string parentName, string childName)
    {
        Transform parent = FindObject(parentName);
        return parent != null ? parent.Find(childName) : null;
    }

    /// <summary>
    /// Disables the legacy <c>CricketMatchCamera</c> component on the Main Camera so the
    /// <c>CricketCameraDirector</c>'s rig set owns rendering. The GameObject and its Camera
    /// component are preserved. The director runs with <c>enforceExclusiveInRigsOnly = true</c>,
    /// so it never disables cameras outside its rigs — leaving this one enabled would render
    /// two overlapping cameras.
    /// </summary>
    private static void DisableLegacyMatchCamera()
    {
        GameObject mainCamera = GameObject.Find("Main Camera");
        if (mainCamera == null)
        {
            Debug.LogWarning("[CricketStadiumMatchSetup] Main Camera not found; legacy CricketMatchCamera left as-is.");
            return;
        }

        foreach (Component component in mainCamera.GetComponents<Component>())
        {
            if (component == null || component.GetType().Name != "CricketMatchCamera")
                continue;

            Behaviour behaviour = component as Behaviour;
            if (behaviour == null || !behaviour.enabled)
                return; // already disabled

            Undo.RecordObject(behaviour, "Disable legacy CricketMatchCamera");
            behaviour.enabled = false;
            EditorUtility.SetDirty(behaviour);
            Debug.Log("[CricketStadiumMatchSetup] Disabled legacy CricketMatchCamera on Main Camera " +
                      "(GameObject and Camera component kept).", behaviour);
            return;
        }

        Debug.Log("[CricketStadiumMatchSetup] No legacy CricketMatchCamera on Main Camera; nothing to disable.");
    }

    // -------------------------------------------------------------- humanoid wiring

    private const string AppearanceFolder = "Assets/_Cricket/Config/Players";

    /// <summary>
    /// Wires the humanoid appearance assets into the stadium scene: the non-striker on the
    /// controller, the wicketkeeper and the outfielder cycle on the fielding manager. Idempotent
    /// and repeatable — shared assets are referenced, never modified.
    /// </summary>
    [MenuItem("Tools/Cricket Arena/Wire Humanoid Players (Stadium)")]
    public static void WireHumanoidPlayers()
    {
        if (!File.Exists(ScenePath))
        {
            EditorUtility.DisplayDialog("Cricket Arena setup",
                "The merged stadium scene is missing. Run Tools/Cricket Arena/Merge Stadium With Prototype first.", "OK");
            return;
        }

        EditorSceneManager.SaveOpenScenes();
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        GameObject controllerObject = LocateControllerObject(scene);
        CricketStadiumMatchController controller = controllerObject.GetComponent<CricketStadiumMatchController>()
            ?? controllerObject.AddComponent<CricketStadiumMatchController>();
        FieldingManager fielding = controllerObject.GetComponent<FieldingManager>()
            ?? controllerObject.AddComponent<FieldingManager>();

        int wired = 0;
        wired += WireAppearance(controller, "nonStrikerAppearance", "Tomas_Vale");
        wired += WireAppearance(fielding, "keeperAppearance", "Elias_Okoro");
        wired += WireAppearanceList(fielding, "fielderAppearances",
            new[] { "Kofi_Mensah", "Ravi_Sen", "Mateo_Silva", "Kofi_Mensah", "Ravi_Sen", "Mateo_Silva", "Kofi_Mensah", "Ravi_Sen", "Mateo_Silva" });

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[CricketStadiumMatchSetup] Wired " + wired + " humanoid appearance references into " +
                  ScenePath + " (non-striker Tomas_Vale; keeper Elias_Okoro; outfielders cycle " +
                  "Kofi_Mensah/Ravi_Sen/Mateo_Silva). Shared appearance assets are referenced, not modified.");
    }

    /// <summary>Writes one appearance object reference onto a component's serialized field.</summary>
    private static int WireAppearance(Object host, string fieldName, string appearanceName)
    {
        if (host == null)
        {
            Debug.LogWarning("[CricketStadiumMatchSetup] Cannot wire '" + fieldName + "': host component missing.");
            return 0;
        }

        CricketPlayerAppearance appearance = LoadAppearance(appearanceName);
        if (appearance == null)
        {
            Debug.LogWarning("[CricketStadiumMatchSetup] Appearance asset not found: " + appearanceName);
            return 0;
        }

        SerializedObject serialized = new SerializedObject(host);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogWarning("[CricketStadiumMatchSetup] " + host.GetType().Name + " has no field '" + fieldName + "'.");
            return 0;
        }

        if (property.objectReferenceValue == appearance) return 0;
        property.objectReferenceValue = appearance;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return 1;
    }

    /// <summary>Writes an appearance array onto a component's serialized field.</summary>
    private static int WireAppearanceList(Object host, string fieldName, string[] appearanceNames)
    {
        if (host == null)
        {
            Debug.LogWarning("[CricketStadiumMatchSetup] Cannot wire '" + fieldName + "': host component missing.");
            return 0;
        }

        SerializedObject serialized = new SerializedObject(host);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null || !property.isArray)
        {
            Debug.LogWarning("[CricketStadiumMatchSetup] " + host.GetType().Name + " has no array field '" + fieldName + "'.");
            return 0;
        }

        property.arraySize = appearanceNames.Length;
        for (int i = 0; i < appearanceNames.Length; i++)
        {
            CricketPlayerAppearance appearance = LoadAppearance(appearanceNames[i]);
            if (appearance == null)
            {
                Debug.LogWarning("[CricketStadiumMatchSetup] Appearance asset not found: " + appearanceNames[i]);
                continue;
            }
            property.GetArrayElementAtIndex(i).objectReferenceValue = appearance;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        return 1;
    }

    private static CricketPlayerAppearance LoadAppearance(string name)
    {
        string path = AppearanceFolder + "/" + name + ".asset";
        return AssetDatabase.LoadAssetAtPath<CricketPlayerAppearance>(path);
    }
}
