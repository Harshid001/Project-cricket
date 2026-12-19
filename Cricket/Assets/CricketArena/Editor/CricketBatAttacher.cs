using CricketArena.EditorTools;
using CricketGame.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CricketArena.EditorTools
{
    /// <summary>
    /// Attaches the sculpted AAA cricket bat to the batter in the active scene:
    /// a gameplay transform named "Bat Placeholder" (the transform CricketProceduralPlayer
    /// and BattingController drive) carrying "Bat Graphics" built from the sculpted willow
    /// blade, cane handle and chevron rubber grip meshes with the PBR BatWillow/BatGrip
    /// materials. When the player has a rigged Humanoid model, the bat is parented into its
    /// BatGripSocket so the procedural two-handed grip drives it; otherwise it stays under
    /// the legacy "Bat Grip Anchor". Idempotent: re-running rebuilds the graphics in place
    /// and re-wires the match controller's serialized "bat" reference.
    /// </summary>
    public static class CricketBatAttacher
    {
        private const string StadiumScenePath = "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity";
        private const string WillowMaterialPath = "Assets/CricketArena/Generated/BatWillow.mat";
        private const string GripMaterialPath = "Assets/CricketArena/Generated/BatGrip.mat";
        private const string ControllerObjectName = "Cricket Stadium Match Controller";

        [MenuItem("Tools/Cricket Arena/Attach AAA Bat to Batter")]
        public static void AttachBat()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Cricket bat attacher", "Stop Play mode before attaching the bat.", "OK");
                return;
            }

            CricketEquipmentUpgrader.EnsureBatMeshes(out Mesh blade, out Mesh handle, out Mesh grip);
            if (blade == null || handle == null || grip == null)
            {
                EditorUtility.DisplayDialog("Cricket bat attacher", "Could not build the AAA bat meshes. See the Console.", "OK");
                return;
            }

            Material willow = LoadOrFallbackMaterial(WillowMaterialPath, new Color(0.94f, 0.91f, 0.86f), 0.2f);
            Material gripMat = LoadOrFallbackMaterial(GripMaterialPath, new Color(0.16f, 0.15f, 0.14f), 0.32f);

            Scene scene = ResolveSceneWithAnchor();
            if (!scene.IsValid())
            {
                EditorUtility.DisplayDialog("Cricket bat attacher",
                    "No 'Bat Grip Anchor' was found and " + StadiumScenePath + " does not exist.", "OK");
                return;
            }

            int attachedCount = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform anchor in root.GetComponentsInChildren<Transform>(true))
                {
                    if (anchor.name != "Bat Grip Anchor") continue;
                    Transform bat = BuildBat(anchor, blade, handle, grip, willow, gripMat);
                    AttachToRiggedSocket(anchor, bat);
                    attachedCount++;
                }
            }

            if (attachedCount == 0)
            {
                EditorUtility.DisplayDialog("Cricket bat attacher",
                    "No 'Bat Grip Anchor' found in the open scene. Open CricketPrototypeStadium.unity first.", "OK");
                return;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CricketBatAttacher] Attached the AAA willow bat to " + attachedCount +
                      " grip anchor(s) and saved " + scene.path + ".");
        }

        /// <summary>Returns the active scene when it holds a grip anchor; otherwise opens the stadium scene.</summary>
        private static Scene ResolveSceneWithAnchor()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && SceneHasAnchor(active)) return active;

            if (System.IO.File.Exists(StadiumScenePath))
            {
                Scene stadium = EditorSceneManager.OpenScene(StadiumScenePath, OpenSceneMode.Single);
                if (SceneHasAnchor(stadium)) return stadium;
            }
            return active.IsValid() && SceneHasAnchor(active) ? active : default;
        }

        private static bool SceneHasAnchor(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Bat Grip Anchor") return true;
            return false;
        }

        /// <summary>Builds (or rebuilds in place) the "Bat Placeholder" gameplay bat under the anchor.</summary>
        private static Transform BuildBat(Transform anchor, Mesh blade, Mesh handle, Mesh grip,
            Material willow, Material gripMat)
        {
            Transform bat = anchor.Find("Bat Placeholder");
            if (bat == null)
            {
                GameObject batGo = new GameObject("Bat Placeholder");
                batGo.transform.SetParent(anchor, false);
                // Preserve the original gameplay proxy shape: a disabled blade-sized box the
                // batting controller can keep referencing without physical collision.
                BoxCollider proxy = batGo.AddComponent<BoxCollider>();
                proxy.center = new Vector3(0f, -0.47f, 0f);
                proxy.size = new Vector3(0.19f, 0.88f, 0.055f);
                proxy.enabled = false;
                bat = batGo.transform;
            }

            bat.localPosition = Vector3.zero;
            bat.localRotation = Quaternion.identity;
            bat.localScale = Vector3.one;

            Transform graphics = bat.Find("Bat Graphics");
            if (graphics != null) UnityEngine.Object.DestroyImmediate(graphics.gameObject);
            graphics = new GameObject("Bat Graphics").transform;
            graphics.SetParent(bat, false);
            graphics.localScale = Vector3.one;

            // Blade space matches the legacy cube proxy exactly (0.19 x 0.88 x 0.055 at y -0.47),
            // so BattingController's bladeBase/bladeToe sweep segment stays aligned with the art.
            AddPart(graphics, "Willow Blade", blade, willow, new Vector3(0f, -0.47f, 0f), new Vector3(0.19f, 0.88f, 0.055f));
            AddPart(graphics, "Handle", handle, willow, new Vector3(0f, 0.02f, 0f), new Vector3(0.035f, 0.22f, 0.035f));
            AddPart(graphics, "Grip", grip, gripMat, new Vector3(0f, 0.18f, 0f), new Vector3(0.041f, 0.12f, 0.041f));

            return bat;
        }

        /// <summary>
        /// Moves the bat into the rigged model's BatGripSocket (identity local pose) when one
        /// exists, so CricketProceduralPlayer.DrivesRiggedBat picks it up and the two-handed
        /// IK grip animates it. Otherwise the bat stays under the legacy anchor.
        /// </summary>
        private static void AttachToRiggedSocket(Transform anchor, Transform bat)
        {
            Transform playerRoot = anchor;
            while (playerRoot.parent != null) playerRoot = playerRoot.parent;

            // The appearance applier owns the live imported model; use its reference first.
            Transform liveRoot = null;
            CricketPlayerAppearanceApplier applier = playerRoot.GetComponent<CricketPlayerAppearanceApplier>();
            if (applier != null) liveRoot = applier.ImportedModelRoot;
            if (liveRoot == null) liveRoot = playerRoot.Find("Imported Humanoid Model");

            // Destroy stale duplicate "Imported Humanoid Model" objects the applier doesn't
            // reference — they render overlapping characters and hide the bat from the
            // runtime's FindNamedDescendant(liveRoot, "Bat Placeholder") lookup. The bat may
            // currently live inside a stale duplicate, so rescue it before destroying.
            for (int i = playerRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = playerRoot.GetChild(i);
                if (child == liveRoot || child.name != "Imported Humanoid Model") continue;
                if (IsDescendantOf(bat, child))
                {
                    bat.SetParent(playerRoot, false);
                    bat.localPosition = Vector3.zero;
                }
                Debug.LogWarning("[CricketBatAttacher] Removed stale duplicate 'Imported Humanoid Model' under " + playerRoot.name + ".");
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            if (liveRoot == null) return;

            Transform socket = null;
            foreach (Transform candidate in liveRoot.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name != "BatGripSocket") continue;
                if (IsUnderImportedModel(candidate)) { socket = candidate; break; }
                if (socket == null) socket = candidate;
            }

            if (socket == null || bat.parent == socket) return;
            bat.SetParent(socket, false);
            bat.localPosition = Vector3.zero;
            bat.localRotation = Quaternion.identity;
            bat.localScale = Vector3.one;
            RewireMatchControllerBat(bat);
        }

        private static bool IsUnderImportedModel(Transform candidate)
        {
            for (Transform t = candidate.parent; t != null; t = t.parent)
                if (t.name == "Imported Humanoid Model") return true;
            return false;
        }

        private static bool IsDescendantOf(Transform node, Transform ancestor)
        {
            for (Transform t = node; t != null; t = t.parent)
                if (t == ancestor) return true;
            return false;
        }

        private static void RewireMatchControllerBat(Transform bat)
        {
            GameObject controllerObject = GameObject.Find(ControllerObjectName);
            if (controllerObject == null) return;
            CricketStadiumMatchController controller = controllerObject.GetComponent<CricketStadiumMatchController>();
            if (controller == null) return;

            SerializedObject serialized = new SerializedObject(controller);
            SerializedProperty property = serialized.FindProperty("bat");
            if (property == null || property.objectReferenceValue == bat) return;
            property.objectReferenceValue = bat;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddPart(Transform parent, string name, Mesh mesh, Material material,
            Vector3 position, Vector3 scale)
        {
            GameObject part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        private static Material LoadOrFallbackMaterial(string path, Color fallbackColor, float smoothness)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            material.color = fallbackColor;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", fallbackColor);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            Debug.LogWarning("[CricketBatAttacher] " + path + " missing; used a flat fallback material. " +
                             "Run Tools/Cricket Arena/Phase 5 - Upgrade Cricket Equipment for full PBR textures.");
            return material;
        }
    }
}
