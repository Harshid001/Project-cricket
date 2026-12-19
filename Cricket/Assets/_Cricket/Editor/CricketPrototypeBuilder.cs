#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Creates the first playable graybox scene from the Unity Editor menu.</summary>
public static class CricketPrototypeBuilder
{
    private const string Root = "Assets/_Cricket";

    [MenuItem("Tools/Cricket/Create Prototype Scene")]
    public static void CreatePrototypeScene()
    {
        EnsureFolder(Root + "/Scenes");
        EnsureFolder(Root + "/Prefabs");
        EnsureFolder(Root + "/Materials");

        Material grass = MakeMaterial("Grass", new Color(0.12f, 0.32f, 0.16f));
        Material pitchMat = MakeMaterial("Pitch", new Color(0.58f, 0.43f, 0.27f));
        Material white = MakeMaterial("Crease", new Color(0.9f, 0.9f, 0.82f));
        Material red = MakeMaterial("Ball", new Color(0.72f, 0.06f, 0.04f));
        Material blue = MakeMaterial("Player Blue", new Color(0.08f, 0.28f, 0.72f));
        Material wood = MakeMaterial("Bat Wood", new Color(0.68f, 0.48f, 0.23f));
        PhysicsMaterial pitchPhysics = MakePitchPhysics();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
        RenderSettings.fog = false;

        GameObject ground = CreateCube("Outfield", new Vector3(0f, -0.18f, 0f), new Vector3(100f, 0.2f, 100f), grass);
        ground.GetComponent<Collider>().sharedMaterial = pitchPhysics;
        GameObject pitch = CreateCube("Pitch", new Vector3(0f, -0.02f, 0f), new Vector3(3.05f, 0.12f, 20.12f), pitchMat);
        pitch.GetComponent<Collider>().sharedMaterial = pitchPhysics;

        CreateCube("Bowling Crease", new Vector3(0f, 0.045f, -10.06f), new Vector3(3.66f, 0.015f, 0.08f), white);
        CreateCube("Batting Crease", new Vector3(0f, 0.045f, 8.84f), new Vector3(3.66f, 0.015f, 0.08f), white);
        CreateWicket("Bowler Wicket", -10.06f, white);
        CreateWicket("Batter Wicket", 10.06f, white);

        GameObject bowler = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        bowler.name = "Bowler Placeholder";
        bowler.transform.position = new Vector3(0f, 0.9f, -13.2f);
        bowler.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
        bowler.GetComponent<Renderer>().sharedMaterial = blue;

        GameObject batter = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        batter.name = "Batter Placeholder";
        batter.transform.position = new Vector3(0f, 0.9f, 8.25f);
        batter.transform.localScale = new Vector3(0.75f, 0.9f, 0.75f);
        batter.GetComponent<Renderer>().sharedMaterial = blue;

        GameObject bat = CreateCube("Bat Placeholder", new Vector3(0.5f, 0.62f, 8.95f), new Vector3(0.18f, 1.05f, 0.08f), wood);
        bat.transform.SetParent(batter.transform, true);

        GameObject ballObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ballObject.name = "Cricket Ball";
        ballObject.transform.localScale = Vector3.one * 0.072f;
        ballObject.GetComponent<Renderer>().sharedMaterial = red;
        Rigidbody body = ballObject.AddComponent<Rigidbody>();
        body.mass = 0.16f;
        body.linearDamping = 0.03f;
        body.angularDamping = 0.05f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        ballObject.AddComponent<CricketBallActor>();
        string prefabPath = Root + "/Prefabs/CricketBall.prefab";
        PrefabUtility.SaveAsPrefabAsset(ballObject, prefabPath);
        Object.DestroyImmediate(ballObject);

        GameObject release = new GameObject("Ball Release Point");
        release.transform.position = new Vector3(0f, 1.8f, -12f);

        GameObject ballPrefabObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        GameObject readyBallObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        readyBallObject.name = "Ball at Release Point";
        readyBallObject.transform.position = release.transform.position;
        readyBallObject.transform.localScale = Vector3.one * 0.072f;
        readyBallObject.GetComponent<Renderer>().sharedMaterial = red;
        Rigidbody readyBallBody = readyBallObject.AddComponent<Rigidbody>();
        readyBallBody.mass = 0.16f;
        readyBallBody.linearDamping = 0.03f;
        readyBallBody.angularDamping = 0.05f;
        readyBallBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        readyBallObject.AddComponent<CricketBallActor>();

        GameObject game = new GameObject("Cricket Prototype Game");
        CricketPrototypeGame controller = game.AddComponent<CricketPrototypeGame>();
        SerializedObject serialized = new SerializedObject(controller);
        serialized.FindProperty("ballPrefab").objectReferenceValue = ballPrefabObject.GetComponent<Rigidbody>();
        serialized.FindProperty("readyBall").objectReferenceValue = readyBallObject.GetComponent<Rigidbody>();
        serialized.FindProperty("releasePoint").objectReferenceValue = release.transform;
        serialized.FindProperty("batter").objectReferenceValue = batter.transform;
        serialized.FindProperty("bat").objectReferenceValue = bat.transform;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject cameraObject = new GameObject("Prototype Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 5.5f, -19f);
        cameraObject.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 53f;
        camera.nearClipPlane = 0.05f;
        cameraObject.AddComponent<AudioListener>();

        GameObject lightObject = new GameObject("Sun");
        Light sun = lightObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        string scenePath = Root + "/Scenes/CricketPrototype.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        AssetDatabase.SaveAssets();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
        Debug.Log("Cricket prototype scene created. Press Play, then Space to bowl; use J/K/L to bat.");
    }

    private static GameObject CreateCube(string name, Vector3 position, Vector3 size, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.position = position;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        return obj;
    }

    private static void CreateWicket(string name, float z, Material material)
    {
        GameObject wicket = new GameObject(name);
        for (int i = -1; i <= 1; i++)
            CreateCube("Stump", new Vector3(i * 0.09f, 0.35f, z), new Vector3(0.045f, 0.7f, 0.045f), material).transform.SetParent(wicket.transform, true);
        CreateCube("Bails", new Vector3(0f, 0.72f, z), new Vector3(0.28f, 0.045f, 0.06f), material).transform.SetParent(wicket.transform, true);
    }

    private static Material MakeMaterial(string name, Color color)
    {
        string path = Root + "/Materials/" + name.Replace(" ", "") + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static PhysicsMaterial MakePitchPhysics()
    {
        const string path = Root + "/Materials/PitchBounce.asset";
        PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (material == null)
        {
            material = new PhysicsMaterial("PitchBounce");
            AssetDatabase.CreateAsset(material, path);
        }
        material.dynamicFriction = 0.55f;
        material.staticFriction = 0.65f;
        material.bounciness = 0.42f;
        material.frictionCombine = PhysicsMaterialCombine.Average;
        material.bounceCombine = PhysicsMaterialCombine.Maximum;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
#endif
