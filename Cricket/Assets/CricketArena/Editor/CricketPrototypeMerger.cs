using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Combines the procedural arena with the existing playable graybox loop.</summary>
public static class CricketPrototypeMerger
{
    private const string StadiumPath = "Assets/CricketArena/Scenes/Stadium.unity";
    private const string PrototypePath = "Assets/_Cricket/Scenes/CricketPrototype.unity";
    private const string MergedPath = "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity";

    private static readonly HashSet<string> GameplayRoots = new HashSet<string>
    {
        "Ball Release Point",
        "Bowler Placeholder",
        "Batter Placeholder",
        "Cricket Prototype Game"
    };

    [MenuItem("Tools/Cricket Arena/Merge Stadium With Prototype")]
    public static void Merge()
    {
        if (!File.Exists(StadiumPath) || !File.Exists(PrototypePath))
        {
            EditorUtility.DisplayDialog("Cricket Arena merge", "The Stadium or CricketPrototype scene is missing.", "OK");
            return;
        }

        if (File.Exists(MergedPath) && !EditorUtility.DisplayDialog(
                "Replace merged scene?", "The merged scene already exists. Replace it?", "Replace", "Cancel"))
            return;

        EditorSceneManager.SaveOpenScenes();

        Scene stadium = EditorSceneManager.OpenScene(StadiumPath, OpenSceneMode.Single);
        Scene prototype = EditorSceneManager.OpenScene(PrototypePath, OpenSceneMode.Additive);

        foreach (GameObject root in prototype.GetRootGameObjects())
        {
            if (!GameplayRoots.Contains(root.name))
                continue;

            SceneManager.MoveGameObjectToScene(root, stadium);
            if (root.name == "Cricket Prototype Game")
            {
                var game = new SerializedObject(root.GetComponent<MonoBehaviour>());
                SerializedProperty boundary = game.FindProperty("boundaryRadius");
                if (boundary != null)
                {
                    boundary.floatValue = CricketArena.Core.CricketDimensions.BoundaryRadius;
                    game.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        EditorSceneManager.CloseScene(prototype, true);
        EditorSceneManager.SaveScene(stadium, MergedPath);

        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MergedPath, true)
        };
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.path == MergedPath)
                continue;
            scenes.Add(scene);
        }
        EditorBuildSettings.scenes = scenes.ToArray();

        EditorSceneManager.OpenScene(MergedPath, OpenSceneMode.Single);
        EditorUtility.DisplayDialog("Cricket Arena merge complete",
            "The merged playable scene is open and is now the first build scene. The source scenes are preserved.", "OK");
    }
}
