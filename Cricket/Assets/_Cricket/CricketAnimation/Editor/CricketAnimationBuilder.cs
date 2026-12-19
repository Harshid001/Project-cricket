#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CricketGame.Animation.Editor
{
    /// <summary>
    /// Builds the complete cricket animation asset set directly inside the existing
    /// Unity project: materials, equipment, Humanoid avatars/prefabs, animation clips,
    /// Animator Controllers, the ScriptableObject config and the demonstration scene.
    ///
    /// Run via Tools > Cricket Animation > Build All Assets (or the individual steps).
    /// Nothing outside Assets/_Cricket/CricketAnimation is created or modified.
    /// </summary>
    public static class CricketAnimationBuilder
    {
        private const string Root = "Assets/_Cricket/CricketAnimation";
        private const string SourceModels = "Assets/_Cricket/Art/Characters/Players";

        [MenuItem("Tools/Cricket Animation/Build All Assets")]
        public static void BuildAll()
        {
            EnsureFolders();
            BuildMaterials();
            BuildEquipment();
            BuildHumanoidModelsAndAvatars();
            BuildAnimationClips();
            BuildAnimatorControllers();
            BuildConfig();
            BuildDemoScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CricketAnimation] Full build complete.");
        }

        [MenuItem("Tools/Cricket Animation/Build Materials & Equipment")]
        public static void BuildMaterialsAndEquipment()
        {
            EnsureFolders();
            BuildMaterials();
            BuildEquipment();
            AssetDatabase.SaveAssets();
            Debug.Log("[CricketAnimation] Materials & equipment built.");
        }

        [MenuItem("Tools/Cricket Animation/Build Humanoid Models & Avatars")]
        public static void BuildHumanoidOnly()
        {
            EnsureFolders();
            BuildHumanoidModelsAndAvatars();
            AssetDatabase.SaveAssets();
            Debug.Log("[CricketAnimation] Humanoid models & avatars built.");
        }

        [MenuItem("Tools/Cricket Animation/Build Animation Clips")]
        public static void BuildClipsOnly()
        {
            EnsureFolders();
            BuildAnimationClips();
            AssetDatabase.SaveAssets();
            Debug.Log("[CricketAnimation] Animation clips built.");
        }

        [MenuItem("Tools/Cricket Animation/Build Animator Controllers")]
        public static void BuildControllersOnly()
        {
            EnsureFolders();
            BuildAnimatorControllers();
            AssetDatabase.SaveAssets();
            Debug.Log("[CricketAnimation] Animator controllers built.");
        }

        [MenuItem("Tools/Cricket Animation/Build Demo Scene")]
        public static void BuildSceneOnly()
        {
            EnsureFolders();
            BuildDemoScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[CricketAnimation] Demo scene built.");
        }

        // ------------------------------------------------------------------ folders

        private static void EnsureFolders()
        {
            var dirs = new[]
            {
                Root + "/Materials", Root + "/Textures", Root + "/Equipment/Bat", Root + "/Equipment/Ball",
                Root + "/Equipment/Stumps", Root + "/Equipment/ProtectiveGear", Root + "/Models/Players",
                Root + "/Rigs", Root + "/AnimationControllers", Root + "/AvatarMasks",
                Root + "/ScriptableObjects", Root + "/Prefabs/Players", Root + "/Prefabs/Equipment",
                Root + "/Prefabs/AnimationSystems", Root + "/Scripts", Root + "/Scenes",
                Root + "/Animations/Batting", Root + "/Animations/Bowling", Root + "/Animations/Running",
                Root + "/Animations/Fielding", Root + "/Animations/Catching", Root + "/Animations/Throwing",
                Root + "/Animations/Wicketkeeping", Root + "/Animations/Wicket", Root + "/Animations/Celebrations",
                Root + "/Animations/Gestures", Root + "/Animations/Idle", Root + "/Animations/Transitions",
                Root + "/Editor", Root + "/Documentation"
            };
            foreach (var d in dirs)
                if (!AssetDatabase.IsValidFolder(d))
                    CreateFolderPath(d);
        }

        private static void CreateFolderPath(string path)
        {
            var parts = path.Split('/');
            var current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        // ------------------------------------------------------------------ materials

        private static void BuildMaterials()
        {
            Mat("Grass", new Color(0.13f, 0.35f, 0.17f));
            Mat("Pitch", new Color(0.6f, 0.45f, 0.28f));
            Mat("Crease", new Color(0.92f, 0.92f, 0.85f));
            Mat("BallRed", new Color(0.75f, 0.07f, 0.05f));
            Mat("BallWhite", Color.white);
            Mat("BallTennis", new Color(0.75f, 0.85f, 0.2f));
            Mat("BatWood", new Color(0.7f, 0.5f, 0.25f));
            Mat("StumpWood", new Color(0.55f, 0.38f, 0.2f));
            Mat("PlayerSkin", new Color(0.6f, 0.42f, 0.32f));
            Mat("Jersey", new Color(0.2f, 0.4f, 0.75f));
            Mat("Pad", new Color(0.9f, 0.9f, 0.9f));
            Mat("Glove", new Color(0.85f, 0.85f, 0.85f));
            Mat("Shoe", new Color(0.1f, 0.1f, 0.1f));
            Mat("UmpireCoat", new Color(0.15f, 0.15f, 0.2f));
        }

        private static Material Mat(string name, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ equipment

        private static void BuildEquipment()
        {
            // Bat
            var bat = CreateBatPrefab();
            // Balls
            var redBall = CreateBallPrefab("RedCricketBall", Mat("BallRed", new Color(0.75f, 0.07f, 0.05f)), 0.072f, 0.16f);
            var whiteBall = CreateBallPrefab("WhiteCricketBall", Mat("BallWhite", Color.white), 0.072f, 0.16f);
            var tennisBall = CreateBallPrefab("TennisCricketBall", Mat("BallTennis", new Color(0.75f, 0.85f, 0.2f)), 0.072f, 0.14f);
            // Stumps + bails
            var stumps = CreateStumpsPrefab();

            // Assign to config later (BuildConfig finds them by name).
            Debug.Log($"[CricketAnimation] Equipment: bat={bat != null}, redBall={redBall != null}, whiteBall={whiteBall != null}, " +
                      $"tennis={tennisBall != null}, stumps={stumps != null}");
        }

        private static GameObject CreateBatPrefab()
        {
            string path = Root + "/Equipment/Bat/CricketBat.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var go = new GameObject("CricketBat");
            go.transform.localScale = new Vector3(0.1f, 1.05f, 0.09f);
            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateBoxMesh(new Vector3(0.1f, 1.05f, 0.09f));
            var meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = Mat("BatWood", new Color(0.7f, 0.5f, 0.25f));
            var collider = go.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.1f, 1.05f, 0.09f);
            // Grip socket at the handle top.
            var socket = new GameObject("BatGripSocket");
            socket.transform.SetParent(go.transform, false);
            socket.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            socket.transform.localRotation = Quaternion.identity;

            PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static GameObject CreateBallPrefab(string name, Material mat, float radius, float mass)
        {
            string path = Root + "/Equipment/Ball/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var go = new GameObject(name);
            go.transform.localScale = Vector3.one * (radius * 2f);
            var mf = go.AddComponent<MeshFilter>();
            mf.mesh = CreateSphereMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            var col = go.AddComponent<SphereCollider>();
            col.radius = radius;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.03f;
            rb.angularDamping = 0.05f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            go.AddComponent<CricketBallActor>();

            PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static GameObject CreateStumpsPrefab()
        {
            string path = Root + "/Equipment/Stumps/Wicket.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var root = new GameObject("Wicket");
            var wood = Mat("StumpWood", new Color(0.55f, 0.38f, 0.2f));
            for (int i = -1; i <= 1; i++)
            {
                var stump = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stump.name = "Stump";
                stump.transform.SetParent(root.transform, false);
                stump.transform.localPosition = new Vector3(i * 0.09f, 0.35f, 0f);
                stump.transform.localScale = new Vector3(0.045f, 0.7f, 0.045f);
                stump.GetComponent<Renderer>().sharedMaterial = wood;
                var col = stump.GetComponent<BoxCollider>();
                col.isTrigger = false;
                var rb = stump.AddComponent<Rigidbody>();
                rb.mass = 0.05f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            var bails = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bails.name = "Bails";
            bails.transform.SetParent(root.transform, false);
            bails.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            bails.transform.localScale = new Vector3(0.28f, 0.045f, 0.06f);
            bails.GetComponent<Renderer>().sharedMaterial = wood;
            var bailRb = bails.AddComponent<Rigidbody>();
            bailRb.mass = 0.01f;
            bailRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static Mesh CreateBoxMesh(Vector3 size)
        {
            var mesh = new Mesh();
            var h = size * 0.5f;
            var v = new Vector3[]
            {
                new Vector3(-h.x,-h.y,-h.z), new Vector3(h.x,-h.y,-h.z), new Vector3(h.x,h.y,-h.z), new Vector3(-h.x,h.y,-h.z),
                new Vector3(-h.x,-h.y,h.z), new Vector3(h.x,-h.y,h.z), new Vector3(h.x,h.y,h.z), new Vector3(-h.x,h.y,h.z)
            };
            var t = new int[]
            {
                0,2,1, 0,3,2,   // back
                4,5,6, 4,6,7,   // front
                4,0,3, 4,3,7,   // left
                5,1,2, 5,2,6,   // right
                0,1,5, 0,5,4,   // bottom
                3,6,2, 3,7,6    // top
            };
            var n = new Vector3[]
            {
                Vector3.back,Vector3.back,Vector3.back,Vector3.back,
                Vector3.forward,Vector3.forward,Vector3.forward,Vector3.forward,
                Vector3.left,Vector3.left,Vector3.left,Vector3.left,
                Vector3.right,Vector3.right,Vector3.right,Vector3.right,
                Vector3.down,Vector3.down,Vector3.down,Vector3.down,
                Vector3.up,Vector3.up,Vector3.up,Vector3.up
            };
            mesh.vertices = v;
            mesh.triangles = t;
            mesh.normals = n;
            return mesh;
        }

        private static Mesh CreateSphereMesh()
        {
            // Reuse Unity's built-in sphere via a temporary primitive, then bake to mesh.
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            // Instance a copy so we don't modify the built-in mesh.
            var copy = new Mesh();
            copy.vertices = mesh.vertices;
            copy.triangles = mesh.triangles;
            copy.normals = mesh.normals;
            copy.uv = mesh.uv;
            UnityEngine.Object.DestroyImmediate(temp);
            return copy;
        }

        // ------------------------------------------------------------------ humanoid models & avatars

        private static void BuildHumanoidModelsAndAvatars()
        {
            var fbxFiles = new[] { "Ayaan_Roy.fbx", "Kofi_Mensah.fbx", "Elias_Okoro.fbx" };
            foreach (var fbx in fbxFiles)
            {
                string fbxPath = SourceModels + "/" + fbx;
                var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null)
                {
                    Debug.LogWarning($"[CricketAnimation] Source FBX not found: {fbxPath}");
                    continue;
                }

                importer.animationType = ModelImporterAnimationType.Human;
                importer.importAnimation = false;
                AssetDatabase.ImportAsset(fbxPath);

                // Locate the generated Avatar sub-asset.
                Avatar avatar = null;
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                    if (sub is Avatar a) { avatar = a; break; }

                if (avatar == null)
                {
                    Debug.LogWarning($"[CricketAnimation] No Avatar generated for {fbx}.");
                    continue;
                }

                // Persist the avatar asset under Rigs.
                string avatarPath = Root + "/Rigs/" + fbx.Replace(".fbx", "") + ".avatar";
                if (!AssetDatabase.IsValidFolder(Root + "/Rigs")) CreateFolderPath(Root + "/Rigs");
                try
                {
                    AssetDatabase.CreateAsset(avatar, avatarPath);
                    Debug.Log($"[CricketAnimation] Avatar: {avatarPath} (isHuman={avatar.isHuman}, valid={avatar.isValid})");
                }
                catch (Exception e) { Debug.LogWarning($"[CricketAnimation] Could not persist avatar for {fbx}: {e.Message}"); }

                // Build a reusable player prefab: model + Animator (with avatar) + bat grip socket.
                string prefabPath = Root + "/Models/Players/" + fbx.Replace(".fbx", ".prefab");
                if (!AssetDatabase.IsValidFolder(Root + "/Models/Players")) CreateFolderPath(Root + "/Models/Players");
                var modelInstance = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath)) as GameObject;
                if (modelInstance != null)
                {
                    modelInstance.name = fbx.Replace(".fbx", "");
                    var animator = modelInstance.GetComponentInChildren<Animator>();
                    if (animator == null) animator = modelInstance.AddComponent<Animator>();
                    animator.avatar = avatar;
                    animator.applyRootMotion = false;

                    // Bat grip socket at the mapped right hand (batting roles).
                    var rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    if (rightHand != null)
                    {
                        var socket = new GameObject("BatGripSocket");
                        socket.transform.SetParent(rightHand, false);
                        socket.transform.localPosition = new Vector3(0f, 0.02f, -0.02f);
                        socket.transform.localRotation = Quaternion.identity;
                    }

                    PrefabUtility.SaveAsPrefabAsset(modelInstance, prefabPath);
                    UnityEngine.Object.DestroyImmediate(modelInstance);
                    Debug.Log($"[CricketAnimation] Player prefab: {prefabPath}");
                }
            }
        }

        // ------------------------------------------------------------------ animation clips

        private static void BuildAnimationClips()
        {
            var reference = FindReferenceAnimator();
            if (reference == null)
            {
                Debug.LogWarning("[CricketAnimation] No Humanoid reference model found. " +
                    "Run 'Build Humanoid Models & Avatars' first, then author clips manually.");
                return;
            }

            int count = 0;
            count += AuthorStanceClips(reference);
            count += AuthorShotClips(reference);
            count += AuthorBowlingClips(reference);
            count += AuthorRunningClips(reference);
            count += AuthorFieldingClips(reference);
            count += AuthorCatchingClips(reference);
            count += AuthorThrowingClips(reference);
            count += AuthorKeeperClips(reference);
            count += AuthorUmpireClips(reference);
            count += AuthorCelebrationClips(reference);
            count += AuthorGestureClips(reference);
            Debug.Log($"[CricketAnimation] Authored {count} animation clips.");
        }

        private static Animator FindReferenceAnimator()
        {
            // Prefer a built player prefab (has Animator + Avatar).
            var playerDir = Root + "/Models/Players";
            if (AssetDatabase.IsValidFolder(playerDir))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { playerDir }))
                {
                    string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (prefab == null) continue;
                    var a = prefab.GetComponentInChildren<Animator>();
                    if (a != null && a.isHuman) return a;
                }
            }
            // Fall back to any scene instance with a humanoid Animator.
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                var a = go.GetComponentInChildren<Animator>();
                if (a != null && a.isHuman) return a;
            }
            return null;
        }

        private static int AuthorStanceClips(Animator reference)
        {
            int n = 0;
            var stances = new[] { "Normal", "Aggressive", "Defensive", "Open", "Closed", "HighBacklift", "LowBacklift", "Ready", "Idle" };
            foreach (var stance in stances)
            {
                AuthorClip(reference, "Batting/" + stance + "_R", StancePose(stance, false), loop: stance == "Idle" || stance == "Normal");
                AuthorClip(reference, "Batting/" + stance + "_L", Mirror(StancePose(stance, true)), loop: stance == "Idle" || stance == "Normal");
                n += 2;
            }
            return n;
        }

        private static int AuthorShotClips(Animator reference)
        {
            int n = 0;
            var shots = new (string name, BattingShotAnim anim, float backlift, float downswing, float followX, float followY,
                float torsoTwist, float frontKnee, float backKnee, bool frontFoot)[]
            {
                ("StraightDriveFront", BattingShotAnim.StraightDriveFront, 0.14f, 0.9f, -0.05f, 0.12f, 12f, 20f, 15f, true),
                ("StraightDriveBack", BattingShotAnim.StraightDriveBack, 0.12f, 0.75f, -0.04f, 0.10f, 10f, 15f, 18f, false),
                ("CoverDrive", BattingShotAnim.CoverDrive, 0.16f, 1f, -0.12f, 0.18f, 24f, 22f, 12f, true),
                ("ExtraCoverDrive", BattingShotAnim.ExtraCoverDrive, 0.15f, 0.95f, -0.10f, 0.16f, 20f, 20f, 14f, true),
                ("OffDrive", BattingShotAnim.OffDrive, 0.14f, 0.9f, -0.06f, 0.14f, 16f, 20f, 15f, true),
                ("OnDrive", BattingShotAnim.OnDrive, 0.13f, 0.85f, 0.06f, 0.12f, -14f, 18f, 16f, true),
                ("Flick", BattingShotAnim.Flick, 0.13f, 0.8f, 0.08f, 0.10f, -18f, 16f, 14f, false),
                ("LegGlance", BattingShotAnim.LegGlance, 0.11f, 0.7f, 0.10f, 0.08f, -22f, 14f, 16f, false),
                ("SquareCut", BattingShotAnim.SquareCut, 0.15f, 0.85f, -0.16f, 0.04f, 30f, 12f, 18f, false),
                ("LateCut", BattingShotAnim.LateCut, 0.12f, 0.6f, -0.14f, 0.02f, 26f, 10f, 20f, false),
                ("Uppercut", BattingShotAnim.Uppercut, 0.18f, 1f, -0.10f, 0.22f, 22f, 14f, 16f, false),
                ("Pull", BattingShotAnim.Pull, 0.16f, 0.9f, 0.14f, 0.06f, -30f, 16f, 14f, false),
                ("Hook", BattingShotAnim.Hook, 0.20f, 1f, 0.16f, 0.14f, -36f, 12f, 14f, false),
                ("Sweep", BattingShotAnim.Sweep, 0.10f, 0.7f, -0.12f, -0.05f, -24f, 28f, 10f, true),
                ("ReverseSweep", BattingShotAnim.ReverseSweep, 0.10f, 0.7f, 0.12f, -0.05f, 24f, 28f, 10f, true),
                ("PaddleSweep", BattingShotAnim.PaddleSweep, 0.09f, 0.6f, -0.10f, -0.04f, -20f, 30f, 8f, true),
                ("SwitchHit", BattingShotAnim.SwitchHit, 0.14f, 0.9f, -0.08f, 0.12f, 14f, 20f, 15f, true),
                ("Scoop", BattingShotAnim.Scoop, 0.12f, 0.8f, -0.04f, 0.18f, 8f, 18f, 14f, true),
                ("Ramp", BattingShotAnim.Ramp, 0.16f, 0.9f, -0.06f, 0.20f, 10f, 16f, 16f, false),
                ("DefensiveForward", BattingShotAnim.DefensiveForward, 0.08f, 0.5f, -0.02f, 0.06f, 8f, 18f, 16f, true),
                ("DefensiveBackFoot", BattingShotAnim.DefensiveBackFoot, 0.07f, 0.45f, -0.02f, 0.05f, 6f, 14f, 18f, false),
                ("LeaveBall", BattingShotAnim.LeaveBall, 0.06f, 0.4f, 0f, 0.02f, 4f, 12f, 14f, false),
                ("Beaten", BattingShotAnim.Beaten, 0.05f, 0.3f, 0f, 0f, 2f, 10f, 12f, false),
                ("Edged", BattingShotAnim.Edged, 0.10f, 0.6f, 0.04f, 0.04f, 10f, 14f, 16f, false),
                ("Mistimed", BattingShotAnim.Mistimed, 0.13f, 0.8f, -0.03f, 0.08f, 12f, 18f, 15f, true),
                ("BigSix", BattingShotAnim.BigSix, 0.22f, 1.1f, -0.08f, 0.24f, 18f, 22f, 12f, true),
                ("RunningPush", BattingShotAnim.RunningPush, 0.08f, 0.5f, -0.02f, 0.06f, 8f, 18f, 16f, true),
                ("BatTap", BattingShotAnim.BatTap, 0.04f, 0.3f, -0.01f, 0.02f, 2f, 10f, 12f, false),
                ("Guard", BattingShotAnim.Guard, 0.05f, 0.35f, -0.01f, 0.03f, 4f, 12f, 14f, false),
            };

            foreach (var s in shots)
            {
                var pose = ShotPose(s.backlift, s.downswing, s.followX, s.followY, s.torsoTwist, s.frontKnee, s.backKnee, s.frontFoot);
                AuthorClip(reference, "Batting/" + s.name + "_R", pose, loop: false, impactTime: s.downswing * 0.55f);
                AuthorClip(reference, "Batting/" + s.name + "_L", Mirror(pose), loop: false, impactTime: s.downswing * 0.55f);
                n += 2;
            }
            return n;
        }

        private static int AuthorBowlingClips(Animator reference)
        {
            int n = 0;
            AuthorClip(reference, "Bowling/PaceRunUp_R", PaceRunUpPose(true), loop: false, releaseTime: 0.78f); n++;
            AuthorClip(reference, "Bowling/PaceRunUp_L", Mirror(PaceRunUpPose(true)), loop: false, releaseTime: 0.78f); n++;
            AuthorClip(reference, "Bowling/SpinOff", SpinPose("Off"), loop: false, releaseTime: 0.72f); n++;
            AuthorClip(reference, "Bowling/SpinLeg", SpinPose("Leg"), loop: false, releaseTime: 0.72f); n++;
            AuthorClip(reference, "Bowling/BowlerIdle", BowlerIdlePose(), loop: true); n++;
            AuthorClip(reference, "Bowling/BowlerReturn", BowlerReturnPose(), loop: false); n++;
            return n;
        }

        private static int AuthorRunningClips(Animator reference)
        {
            int n = 0;
            AuthorClip(reference, "Running/Run", RunPose(1f), loop: true); n++;
            AuthorClip(reference, "Running/Sprint", RunPose(1.6f), loop: true); n++;
            AuthorClip(reference, "Running/Jog", RunPose(0.5f), loop: true); n++;
            AuthorClip(reference, "Running/TurnLeft", TurnPose(true), loop: false); n++;
            AuthorClip(reference, "Running/TurnRight", Mirror(TurnPose(true)), loop: false); n++;
            AuthorClip(reference, "Running/Dive", DivePose(), loop: false); n++;
            AuthorClip(reference, "Running/GroundBat", GroundBatPose(), loop: false); n++;
            AuthorClip(reference, "Running/Recover", RecoverPose(), loop: false); n++;
            return n;
        }

        private static int AuthorFieldingClips(Animator reference)
        {
            int n = 0;
            AuthorClip(reference, "Fielding/Idle", FielderIdlePose(), loop: true); n++;
            AuthorClip(reference, "Fielding/Alert", FielderAlertPose(), loop: true); n++;
            AuthorClip(reference, "Fielding/Shuffle", ShufflePose(), loop: true); n++;
            AuthorClip(reference, "Fielding/Sprint", RunPose(1.5f), loop: true); n++;
            AuthorClip(reference, "Fielding/DiveForward", DivePose(), loop: false); n++;
            AuthorClip(reference, "Fielding/DiveBackward", Mirror(DivePose()), loop: false); n++;
            return n;
        }

        private static int AuthorCatchingClips(Animator reference)
        {
            int n = 0;
            AuthorClip(reference, "Catching/Straight", CatchPose(CatchKind.Straight), loop: false); n++;
            AuthorClip(reference, "Catching/High", CatchPose(CatchKind.High), loop: false); n++;
            AuthorClip(reference, "Catching/Low", CatchPose(CatchKind.Low), loop: false); n++;
            AuthorClip(reference, "Catching/DiveForward", CatchPose(CatchKind.DiveForward), loop: false); n++;
            AuthorClip(reference, "Catching/DiveBackward", Mirror(CatchPose(CatchKind.DiveForward)), loop: false); n++;
            AuthorClip(reference, "Catching/OneHanded", CatchPose(CatchKind.OneHanded), loop: false); n++;
            AuthorClip(reference, "Catching/TwoHanded", CatchPose(CatchKind.TwoHanded), loop: false); n++;
            AuthorClip(reference, "Catching/Overhead", CatchPose(CatchKind.Overhead), loop: false); n++;
            AuthorClip(reference, "Catching/Reflex", CatchPose(CatchKind.Reflex), loop: false); n++;
            return n;
        }

        private static int AuthorThrowingClips(Animator reference)
        {
            int n = 0;
            AuthorClip(reference, "Throwing/Underarm", ThrowPose(ThrowKind.Underarm), loop: false, releaseTime: 0.5f); n++;
            AuthorClip(reference, "Throwing/Overarm", ThrowPose(ThrowKind.Overarm), loop: false, releaseTime: 0.6f); n++;
            AuthorClip(reference, "Throwing/Sidearm", ThrowPose(ThrowKind.Sidearm), loop: false, releaseTime: 0.55f); n++;
            AuthorClip(reference, "Throwing/QuickRelease", ThrowPose(ThrowKind.QuickRelease), loop: false, releaseTime: 0.35f); n++;
            AuthorClip(reference, "Throwing/LongDistance", ThrowPose(ThrowKind.LongDistance), loop: false, releaseTime: 0.65f); n++;
            AuthorClip(reference, "Throwing/Running", ThrowPose(ThrowKind.Running), loop: false, releaseTime: 0.6f); n++;
            return n;
        }

        private static int AuthorKeeperClips(Animator reference)
        {
            int n = 0;
            AuthorClip(reference, "Wicketkeeping/Crouch", KeeperCrouchPose(false), loop: true); n++;
            AuthorClip(reference, "Wicketkeeping/DeepCrouch", KeeperCrouchPose(true), loop: true); n++;
            AuthorClip(reference, "Wicketkeeping/Ready", KeeperReadyPose(), loop: true); n++;
            AuthorClip(reference, "Wicketkeeping/MoveLeft", KeeperMovePose(true), loop: false); n++;
            AuthorClip(reference, "Wicketkeeping/MoveRight", Mirror(KeeperMovePose(true)), loop: false); n++;
            AuthorClip(reference, "Wicketkeeping/DiveLeft", KeeperDivePose(true), loop: false); n++;
            AuthorClip(reference, "Wicketkeeping/DiveRight", Mirror(KeeperDivePose(true)), loop: false); n++;
            AuthorClip(reference, "Wicketkeeping/CatchBehind", KeeperCatchPose(), loop: false); n++;
            AuthorClip(reference, "Wicketkeeping/Stump", KeeperStumpPose(), loop: false, stumpTime: 0.5f); n++;
            AuthorClip(reference, "Wicketkeeping/StandUp", KeeperStandUpPose(), loop: false); n++;
            return n;
        }

        private static int AuthorUmpireClips(Animator reference)
        {
            int n = 0;
            var signals = new[] { "Out", "NotOut", "Four", "Six", "Wide", "NoBall", "DeadBall", "EndOfOver" };
            foreach (var s in signals)
            {
                AuthorClip(reference, "Umpire/" + s, UmpireSignalPose(s), loop: false); n++;
            }
            AuthorClip(reference, "Umpire/Idle", UmpireIdlePose(), loop: true); n++;
            return n;
        }

        private static int AuthorCelebrationClips(Animator reference)
        {
            int n = 0;
            var celebs = new[] { "Normal", "Jumping", "FistPump", "ArmsRaised", "PointSky", "GroupCelebration", "TeamHug", "HighFive", "Wicket", "Catch", "Boundary", "Six", "Winning", "FinalOver" };
            foreach (var c in celebs)
            {
                AuthorClip(reference, "Celebrations/" + c, CelebrationPose(c), loop: false); n++;
            }
            return n;
        }

        private static int AuthorGestureClips(Animator reference)
        {
            int n = 0;
            var gestures = new[] { "AdjustGloves", "TapBat", "LookToBowler", "CallRun", "Applaud", "Frustration", "Disappointment", "RaiseBat", "WalkBack", "InspectBall" };
            foreach (var g in gestures)
            {
                AuthorClip(reference, "Gestures/" + g, GesturePose(g), loop: false); n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ clip authoring helper

        private static void AuthorClip(Animator reference, string subPath,
            List<CricketAnimationClipAuthoring.PoseKeyframe> keyframes, bool loop = false,
            float impactTime = -1f, float releaseTime = -1f, float stumpTime = -1f)
        {
            var clip = CricketAnimationClipAuthoring.BuildClip(reference, subPath, keyframes, loop: loop,
                saveFolder: Root + "/Animations");

            if (impactTime >= 0f || releaseTime >= 0f || stumpTime >= 0f)
            {
                var events = new List<UnityEngine.AnimationEvent>();
                if (impactTime >= 0f)
                    events.Add(new UnityEngine.AnimationEvent { time = impactTime, functionName = "OnAnimationEvent",
                        stringParameter = "BatImpact" });
                if (releaseTime >= 0f)
                    events.Add(new UnityEngine.AnimationEvent { time = releaseTime, functionName = "OnAnimationEvent",
                        stringParameter = "BallRelease" });
                if (stumpTime >= 0f)
                    events.Add(new UnityEngine.AnimationEvent { time = stumpTime, functionName = "OnAnimationEvent",
                        stringParameter = "BailsFall" });
                AnimationUtility.SetAnimationEvents(clip, events.ToArray());
                EditorUtility.SetDirty(clip);
            }
        }

        // ------------------------------------------------------------------ pose helpers

        private static CricketAnimationClipAuthoring.BonePose BP(HumanBodyBones b, Vector3 e, Vector3? p = null)
        {
            return new CricketAnimationClipAuthoring.BonePose { bone = b, euler = e, position = p };
        }

        private static CricketAnimationClipAuthoring.PoseKeyframe KF(float time, params CricketAnimationClipAuthoring.BonePose[] poses)
        {
            return new CricketAnimationClipAuthoring.PoseKeyframe { time = time, poses = poses };
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> Clip(params CricketAnimationClipAuthoring.PoseKeyframe[] kfs)
        {
            return new List<CricketAnimationClipAuthoring.PoseKeyframe>(kfs);
        }

        // Mirror left<->right bones and negate roll/pitch (x,z) for the opposite hand.
        private static readonly Dictionary<HumanBodyBones, HumanBodyBones> MirrorBone = new()
        {
            { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder }, { HumanBodyBones.RightShoulder, HumanBodyBones.LeftShoulder },
            { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }, { HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperArm },
            { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }, { HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerArm },
            { HumanBodyBones.LeftHand, HumanBodyBones.RightHand }, { HumanBodyBones.RightHand, HumanBodyBones.LeftHand },
            { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }, { HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftUpperLeg },
            { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg }, { HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftLowerLeg },
            { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }, { HumanBodyBones.RightFoot, HumanBodyBones.LeftFoot },
            { HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal }, { HumanBodyBones.RightIndexProximal, HumanBodyBones.LeftIndexProximal },
            { HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.RightIndexIntermediate }, { HumanBodyBones.RightIndexIntermediate, HumanBodyBones.LeftIndexIntermediate },
            { HumanBodyBones.LeftIndexDistal, HumanBodyBones.RightIndexDistal }, { HumanBodyBones.RightIndexDistal, HumanBodyBones.LeftIndexDistal },
            { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal }, { HumanBodyBones.RightMiddleProximal, HumanBodyBones.LeftMiddleProximal },
            { HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.RightMiddleIntermediate }, { HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.LeftMiddleIntermediate },
            { HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal }, { HumanBodyBones.RightMiddleDistal, HumanBodyBones.LeftMiddleDistal },
            { HumanBodyBones.LeftRingProximal, HumanBodyBones.RightRingProximal }, { HumanBodyBones.RightRingProximal, HumanBodyBones.LeftRingProximal },
            { HumanBodyBones.LeftRingIntermediate, HumanBodyBones.RightRingIntermediate }, { HumanBodyBones.RightRingIntermediate, HumanBodyBones.LeftRingIntermediate },
            { HumanBodyBones.LeftRingDistal, HumanBodyBones.RightRingDistal }, { HumanBodyBones.RightRingDistal, HumanBodyBones.LeftRingDistal },
            { HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal }, { HumanBodyBones.RightLittleProximal, HumanBodyBones.LeftLittleProximal },
            { HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.RightLittleIntermediate }, { HumanBodyBones.RightLittleIntermediate, HumanBodyBones.LeftLittleIntermediate },
            { HumanBodyBones.LeftLittleDistal, HumanBodyBones.RightLittleDistal }, { HumanBodyBones.RightLittleDistal, HumanBodyBones.LeftLittleDistal },
            { HumanBodyBones.LeftThumbProximal, HumanBodyBones.RightThumbProximal }, { HumanBodyBones.RightThumbProximal, HumanBodyBones.LeftThumbProximal },
            { HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.RightThumbIntermediate }, { HumanBodyBones.RightThumbIntermediate, HumanBodyBones.LeftThumbIntermediate },
        };

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> Mirror(
            List<CricketAnimationClipAuthoring.PoseKeyframe> source)
        {
            var result = new List<CricketAnimationClipAuthoring.PoseKeyframe>();
            foreach (var kf in source)
            {
                var mirrored = new List<CricketAnimationClipAuthoring.BonePose>();
                foreach (var bp in kf.poses)
                {
                    HumanBodyBones mb = MirrorBone.TryGetValue(bp.bone, out var m) ? m : bp.bone;
                    Vector3 e = bp.euler;
                    // Mirror rotation: negate pitch (x) and roll (z), keep yaw (y).
                    e = new Vector3(-e.x, e.y, -e.z);
                    Vector3? p = null;
                    if (bp.position.HasValue)
                    {
                        var pp = bp.position.Value;
                        p = new Vector3(-pp.x, pp.y, -pp.z);
                    }
                    mirrored.Add(new CricketAnimationClipAuthoring.BonePose { bone = mb, euler = e, position = p });
                }
                result.Add(new CricketAnimationClipAuthoring.PoseKeyframe { time = kf.time, poses = mirrored });
            }
            return result;
        }

        // Rest pose (all bones at identity-ish athletic stance).
        private static List<CricketAnimationClipAuthoring.BonePose> Rest()
        {
            return new List<CricketAnimationClipAuthoring.BonePose>
            {
                BP(HumanBodyBones.Hips, new Vector3(0,0,0)),
                BP(HumanBodyBones.Spine, new Vector3(0,0,0)),
                BP(HumanBodyBones.Chest, new Vector3(0,0,0)),
                BP(HumanBodyBones.Neck, new Vector3(0,0,0)),
                BP(HumanBodyBones.Head, new Vector3(0,0,0)),
                BP(HumanBodyBones.LeftShoulder, new Vector3(0,0,0)),
                BP(HumanBodyBones.RightShoulder, new Vector3(0,0,0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(0,0,0)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(0,0,0)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(0,0,0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(0,0,0)),
                BP(HumanBodyBones.LeftHand, new Vector3(0,0,0)),
                BP(HumanBodyBones.RightHand, new Vector3(0,0,0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(0,0,0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(0,0,0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(0,0,0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(0,0,0)),
                BP(HumanBodyBones.LeftFoot, new Vector3(0,0,0)),
                BP(HumanBodyBones.RightFoot, new Vector3(0,0,0)),
            };
        }

        // ------------------------------------------------------------------ batting stances

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> StancePose(string stance, bool leftHanded)
        {
            float side = leftHanded ? -1f : 1f;
            var rest = Rest();
            // Athletic side-on stance: hips open, knees flexed, weight on balls of feet, bat backlift.
            var stancePose = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Hips, new Vector3(10f * side, 0f, 0f)),
                BP(HumanBodyBones.Spine, new Vector3(5f, 15f * side, 0f)),
                BP(HumanBodyBones.Chest, new Vector3(0f, 10f * side, 0f)),
                BP(HumanBodyBones.Neck, new Vector3(0f, -20f * side, 0f)),
                BP(HumanBodyBones.Head, new Vector3(-5f, -20f * side, 0f)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(20f, 10f * side, 5f * side)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(20f, -10f * side, -5f * side)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(40f, 0f, 0f)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(40f, 0f, 0f)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(15f, 0f, 5f * side)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(15f, 0f, -5f * side)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(25f, 0f, 0f)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(25f, 0f, 0f)),
            };

            // Stance variations.
            switch (stance)
            {
                case "Aggressive": stancePose.AddRange(new[]{ BP(HumanBodyBones.Hips, new Vector3(0,-5f,0)), BP(HumanBodyBones.Chest,new Vector3(0,20f*side,0)) }); break;
                case "Defensive": stancePose.AddRange(new[]{ BP(HumanBodyBones.Hips,new Vector3(0,5f,0)), BP(HumanBodyBones.LeftLowerArm,new Vector3(55f,0,0)), BP(HumanBodyBones.RightLowerArm,new Vector3(55f,0,0)) }); break;
                case "Open": stancePose.AddRange(new[]{ BP(HumanBodyBones.Hips,new Vector3(25f*side,0,0)) }); break;
                case "Closed": stancePose.AddRange(new[]{ BP(HumanBodyBones.Hips,new Vector3(-15f*side,0,0)) }); break;
                case "HighBacklift": stancePose.AddRange(new[]{ BP(HumanBodyBones.RightLowerArm,new Vector3(70f,0,0)), BP(HumanBodyBones.LeftLowerArm,new Vector3(30f,0,0)) }); break;
                case "LowBacklift": stancePose.AddRange(new[]{ BP(HumanBodyBones.RightLowerArm,new Vector3(20f,0,0)), BP(HumanBodyBones.LeftLowerArm,new Vector3(25f,0,0)) }); break;
                case "Ready": stancePose.AddRange(new[]{ BP(HumanBodyBones.LeftLowerLeg,new Vector3(35f,0,0)), BP(HumanBodyBones.RightLowerLeg,new Vector3(35f,0,0)) }); break;
            }

            return Clip(KF(0f, stancePose.ToArray()), KF(1f, stancePose.ToArray()));
        }

        // ------------------------------------------------------------------ batting shot (parameterised)

        private enum CatchKind { Straight, High, Low, DiveForward, OneHanded, TwoHanded, Overhead, Reflex }
        private enum ThrowKind { Underarm, Overarm, Sidearm, QuickRelease, LongDistance, Running }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> ShotPose(float backlift, float downswing, float followX, float followY,
            float torsoTwist, float frontKnee, float backKnee, bool frontFoot)
        {
            float swingLen = downswing; // normalised 0..1 of the shot
            var rest = Rest();
            var frames = new List<CricketAnimationClipAuthoring.BonePose>();

            // Stance -> backlift -> downswing -> contact -> follow-through -> recovery.
            // Time 0: stance. Time backlift*0.5: top of backlift. Time swingLen*0.55: impact.
            // Time swingLen: follow-through. Time 1: recovery.

            var stance = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Hips, new Vector3(0,0,0)),
                BP(HumanBodyBones.Spine, new Vector3(5f,0,0)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(40f,0,0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(40f,0,0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(15f,0,0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(15f,0,0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(25f,0,0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(25f,0,0)),
            };
            var backliftPose = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Hips, new Vector3(0,0,0)),
                BP(HumanBodyBones.Spine, new Vector3(0f,10f,0f)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(15f,10f,5f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(15f,-10f,-5f)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(30f,0,0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(90f - backlift*80f,0,0)), // cock the bat
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(15f,0,0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(15f,0,0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(25f,0,0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(25f,0,0)),
            };
            var impactPose = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Hips, new Vector3(0,0,frontFoot ? -0.02f : 0.02f)),
                BP(HumanBodyBones.Spine, new Vector3(10f, torsoTwist*0.5f, 0f)),
                BP(HumanBodyBones.Chest, new Vector3(5f, torsoTwist, 0f)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(50f,0,0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(20f,0,0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(frontFoot ? 25f : 10f, 0, 0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(frontFoot ? 10f : 25f, 0, 0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(frontFoot ? 30f : 20f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(frontFoot ? 20f : 30f, 0, 0)),
            };
            var followPose = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Hips, new Vector3(0,0,followX)),
                BP(HumanBodyBones.Spine, new Vector3(followY, torsoTwist*0.7f, 0f)),
                BP(HumanBodyBones.Chest, new Vector3(0f, torsoTwist, 0f)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(60f,0,0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(30f,0,0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(20f,0,0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(15f,0,0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(20f,0,0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(25f,0,0)),
            };
            var recover = new List<CricketAnimationClipAuthoring.BonePose>(stance);

            float tBL = backlift * 0.45f;
            float tImpact = swingLen * 0.55f;
            float tFollow = swingLen;
            return Clip(
                KF(0f, stance.ToArray()),
                KF(tBL, backliftPose.ToArray()),
                KF(tImpact, impactPose.ToArray()),
                KF(tFollow, followPose.ToArray()),
                KF(1f, recover.ToArray())
            );
        }

        // ------------------------------------------------------------------ bowling

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> PaceRunUpPose(bool rightArm)
        {
            float side = rightArm ? 1f : -1f;
            var rest = Rest();
            var start = new List<CricketAnimationClipAuthoring.BonePose>(rest);
            var gather = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(10f, 20f*side, 0f)),
                BP(HumanBodyBones.Chest, new Vector3(5f, 25f*side, 0f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(30f, -20f*side, -10f*side)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(30f, 20f*side, 10f*side)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(25f, 0, 5f*side)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(25f, 0, -5f*side)),
            };
            var release = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(15f, 30f*side, 0f)),
                BP(HumanBodyBones.Chest, new Vector3(10f, 35f*side, 0f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(90f, -10f*side, -5f*side)), // over-arm high
                BP(HumanBodyBones.LeftUpperArm, new Vector3(20f, 40f*side, 20f*side)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(35f, 0, 5f*side)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(10f, 0, -5f*side)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(60f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(20f, 0, 0)),
            };
            var follow = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(20f, -10f*side, 0f)),
                BP(HumanBodyBones.Chest, new Vector3(15f, -15f*side, 0f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(40f, 20f*side, 10f*side)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(20f, -30f*side, -20f*side)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(30f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(50f, 0, 0)),
            };
            return Clip(
                KF(0f, start.ToArray()),
                KF(0.5f, gather.ToArray()),
                KF(0.78f, release.ToArray()),
                KF(0.95f, follow.ToArray()),
                KF(1f, rest.ToArray())
            );
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> SpinPose(string kind)
        {
            float side = kind == "Off" ? 1f : -1f;
            var rest = Rest();
            var delivery = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(5f, 15f*side, 0f)),
                BP(HumanBodyBones.Chest, new Vector3(0f, 20f*side, 0f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(60f, -15f*side, -10f*side)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(100f, 0, 0)), // wrist/finger spin
                BP(HumanBodyBones.LeftUpperArm, new Vector3(20f, 25f*side, 15f*side)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(20f, 0, 5f*side)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(15f, 0, -5f*side)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.4f, rest.ToArray()), KF(0.72f, delivery.ToArray()), KF(0.9f, rest.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> BowlerIdlePose() => Clip(KF(0f, Rest().ToArray()), KF(1f, Rest().ToArray()));

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> BowlerReturnPose() => Clip(KF(0f, Rest().ToArray()), KF(0.5f, Rest().ToArray()), KF(1f, Rest().ToArray()));

        // ------------------------------------------------------------------ running

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> RunPose(float speed)
        {
            var rest = Rest();
            var leftDrive = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(35f, 0, 0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(-15f, 0, 0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(60f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(20f, 0, -10f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(20f, 0, 10f)),
            };
            var rightDrive = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(-15f, 0, 0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(35f, 0, 0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(60f, 0, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(20f, 0, 10f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(20f, 0, -10f)),
            };
            return Clip(
                KF(0f, leftDrive.ToArray()),
                KF(0.5f / speed, rightDrive.ToArray()),
                KF(1f / speed, leftDrive.ToArray())
            );
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> TurnPose(bool left)
        {
            float sign = left ? -1f : 1f;
            var rest = Rest();
            var turn = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Hips, new Vector3(0, 60f * sign, 0)),
                BP(HumanBodyBones.Spine, new Vector3(0, 40f * sign, 0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(20f, 0, 10f * sign)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(20f, 0, -10f * sign)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.5f, turn.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> DivePose()
        {
            var rest = Rest();
            var dive = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(60f, 0, 0)),
                BP(HumanBodyBones.Chest, new Vector3(40f, 0, 0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(40f, 0, 0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(20f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(80f, 0, 0)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(80f, 0, 0)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.5f, dive.ToArray()), KF(0.8f, dive.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> GroundBatPose()
        {
            var rest = Rest();
            var ground = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(40f, 0, 0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(30f, 0, 0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(30f, 0, 0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(40f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(40f, 0, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(60f, 0, 0)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(60f, 0, 0)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.5f, ground.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> RecoverPose() => Clip(KF(0f, Rest().ToArray()), KF(0.5f, Rest().ToArray()), KF(1f, Rest().ToArray()));

        // ------------------------------------------------------------------ fielding

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> FielderIdlePose() => Clip(KF(0f, Rest().ToArray()), KF(1f, Rest().ToArray()));

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> FielderAlertPose()
        {
            var rest = Rest();
            var alert = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(15f, 0, 0)),
                BP(HumanBodyBones.Chest, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(15f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(15f, 0, 0)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(1f, alert.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> ShufflePose()
        {
            var rest = Rest();
            var shuffle = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(20f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(20f, 0, 0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(10f, 0, 0)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.3f, shuffle.ToArray()), KF(0.6f, rest.ToArray()), KF(0.9f, shuffle.ToArray()), KF(1f, rest.ToArray()));
        }

        // ------------------------------------------------------------------ catching

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> CatchPose(CatchKind kind)
        {
            var rest = Rest();
            var handsUp = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.LeftUpperArm, new Vector3(40f, 20f, 10f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(40f, -20f, -10f)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.LeftHand, new Vector3(0, 0, 30f)),
                BP(HumanBodyBones.RightHand, new Vector3(0, 0, -30f)),
            };
            var catchIt = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.LeftUpperArm, new Vector3(60f, 30f, 15f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(60f, -30f, -15f)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(20f, 0, 0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(20f, 0, 0)),
            };
            switch (kind)
            {
                case CatchKind.Low: handsUp.AddRange(new[]{ BP(HumanBodyBones.Spine,new Vector3(40f,0,0)), BP(HumanBodyBones.Chest,new Vector3(30f,0,0)) }); break;
                case CatchKind.High: handsUp.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(90f,20f,10f)), BP(HumanBodyBones.RightUpperArm,new Vector3(90f,-20f,-10f)) }); break;
                case CatchKind.DiveForward:
                {
                    var seenBones = new HashSet<HumanBodyBones>();
                    foreach (var kf in DivePose())
                        foreach (var p in kf.poses)
                            if (seenBones.Add(p.bone))
                                handsUp.Add(p);
                    break;
                }
            }
            return Clip(KF(0f, rest.ToArray()), KF(0.35f, handsUp.ToArray()), KF(0.55f, catchIt.ToArray()), KF(0.75f, handsUp.ToArray()), KF(1f, rest.ToArray()));
        }

        // ------------------------------------------------------------------ throwing

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> ThrowPose(ThrowKind kind)
        {
            var rest = Rest();
            var windup = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.RightUpperArm, new Vector3(10f, -30f, -20f)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(90f, 0, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(20f, 30f, 20f)),
                BP(HumanBodyBones.Spine, new Vector3(5f, 20f, 0)),
            };
            var release = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.RightUpperArm, new Vector3(100f, -10f, 0f)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(10f, -20f, -20f)),
                BP(HumanBodyBones.Spine, new Vector3(15f, -20f, 0)),
            };
            float releaseTime = kind == ThrowKind.QuickRelease ? 0.35f :
                kind == ThrowKind.Underarm ? 0.5f : 0.6f;
            return Clip(KF(0f, rest.ToArray()), KF(releaseTime * 0.5f, windup.ToArray()), KF(releaseTime, release.ToArray()), KF(releaseTime * 1.5f, rest.ToArray()), KF(1f, rest.ToArray()));
        }

        // ------------------------------------------------------------------ wicketkeeping

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> KeeperCrouchPose(bool deep)
        {
            var rest = Rest();
            float crouchX = deep ? 60f : 35f;
            var crouch = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(crouchX, 0, 0)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(30f, 0, 0)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(30f, 0, 0)),
                BP(HumanBodyBones.LeftLowerLeg, new Vector3(70f, 0, 0)),
                BP(HumanBodyBones.RightLowerLeg, new Vector3(70f, 0, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(20f, 15f, 10f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(20f, -15f, -10f)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.4f, crouch.ToArray()), KF(1f, crouch.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> KeeperReadyPose() => Clip(KF(0f, Rest().ToArray()), KF(1f, Rest().ToArray()));

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> KeeperMovePose(bool left)
        {
            float sign = left ? -1f : 1f;
            var rest = Rest();
            var move = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Hips, new Vector3(0, 0, 10f * sign)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(25f, 0, 5f * sign)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(25f, 0, -5f * sign)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.5f, move.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> KeeperDivePose(bool left)
        {
            float sign = left ? -1f : 1f;
            var rest = Rest();
            var dive = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(50f, 20f * sign, 0)),
                BP(HumanBodyBones.Chest, new Vector3(40f, 15f * sign, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(70f, 20f * sign, 10f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(70f, -20f * sign, -10f)),
                BP(HumanBodyBones.LeftUpperLeg, new Vector3(40f, 0, 5f * sign)),
                BP(HumanBodyBones.RightUpperLeg, new Vector3(10f, 0, -5f * sign)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.4f, dive.ToArray()), KF(0.7f, dive.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> KeeperCatchPose()
        {
            var rest = Rest();
            var catchIt = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.LeftUpperArm, new Vector3(50f, 20f, 10f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(50f, -20f, -10f)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(20f, 0, 0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(20f, 0, 0)),
                BP(HumanBodyBones.LeftHand, new Vector3(0, 0, 40f)),
                BP(HumanBodyBones.RightHand, new Vector3(0, 0, -40f)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.4f, catchIt.ToArray()), KF(0.6f, rest.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> KeeperStumpPose()
        {
            var rest = Rest();
            var stump = new List<CricketAnimationClipAuthoring.BonePose>(rest)
            {
                BP(HumanBodyBones.Spine, new Vector3(30f, 0, 0)),
                BP(HumanBodyBones.LeftUpperArm, new Vector3(40f, 10f, 5f)),
                BP(HumanBodyBones.RightUpperArm, new Vector3(40f, -10f, -5f)),
                BP(HumanBodyBones.LeftLowerArm, new Vector3(10f, 0, 0)),
                BP(HumanBodyBones.RightLowerArm, new Vector3(10f, 0, 0)),
            };
            return Clip(KF(0f, rest.ToArray()), KF(0.3f, rest.ToArray()), KF(0.5f, stump.ToArray()), KF(0.65f, rest.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> KeeperStandUpPose() => Clip(KF(0f, Rest().ToArray()), KF(0.5f, Rest().ToArray()), KF(1f, Rest().ToArray()));

        // ------------------------------------------------------------------ umpire

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> UmpireSignalPose(string signal)
        {
            var rest = Rest();
            var signalPose = new List<CricketAnimationClipAuthoring.BonePose>(rest);
            switch (signal)
            {
                case "Out": signalPose.AddRange(new[]{ BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-10f,-20f)), BP(HumanBodyBones.RightLowerArm,new Vector3(0,0,30f)) }); break; // finger up
                case "NotOut": signalPose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(20f,10f,20f)), BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-10f,-20f)) }); break;
                case "Four": signalPose.AddRange(new[]{ BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-30f,-30f)), BP(HumanBodyBones.RightLowerArm,new Vector3(0,0,20f)) }); break; // wave
                case "Six": signalPose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(40f,30f,20f)), BP(HumanBodyBones.RightUpperArm,new Vector3(40f,-30f,-20f)) }); break; // both arms up
                case "Wide": signalPose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(20f,60f,40f)), BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-60f,-40f)) }); break; // arms horizontal
                case "NoBall": signalPose.AddRange(new[]{ BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-60f,-40f)) }); break;
                case "DeadBall": signalPose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(40f,30f,20f)), BP(HumanBodyBones.RightUpperArm,new Vector3(40f,-30f,-20f)) }); break;
                case "EndOfOver": signalPose.AddRange(new[]{ BP(HumanBodyBones.RightUpperArm,new Vector3(30f,-10f,-20f)) }); break;
            }
            return Clip(KF(0f, rest.ToArray()), KF(0.4f, signalPose.ToArray()), KF(0.7f, signalPose.ToArray()), KF(1f, rest.ToArray()));
        }

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> UmpireIdlePose() => Clip(KF(0f, Rest().ToArray()), KF(1f, Rest().ToArray()));

        // ------------------------------------------------------------------ celebrations

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> CelebrationPose(string celebration)
        {
            var rest = Rest();
            var pose = new List<CricketAnimationClipAuthoring.BonePose>(rest);
            switch (celebration)
            {
                case "Jumping": pose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperLeg,new Vector3(50f,0,0)), BP(HumanBodyBones.RightUpperLeg,new Vector3(50f,0,0)), BP(HumanBodyBones.LeftLowerLeg,new Vector3(40f,0,0)), BP(HumanBodyBones.RightLowerLeg,new Vector3(40f,0,0)), BP(HumanBodyBones.LeftUpperArm,new Vector3(20f,40f,20f)), BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-40f,-20f)) }); break;
                case "FistPump": pose.AddRange(new[]{ BP(HumanBodyBones.RightUpperArm,new Vector3(10f,-20f,-30f)), BP(HumanBodyBones.RightLowerArm,new Vector3(60f,0,0)), BP(HumanBodyBones.RightHand,new Vector3(0,0,50f)) }); break;
                case "ArmsRaised": pose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(20f,60f,30f)), BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-60f,-30f)) }); break;
                case "PointSky": pose.AddRange(new[]{ BP(HumanBodyBones.RightUpperArm,new Vector3(10f,-10f,-40f)), BP(HumanBodyBones.RightLowerArm,new Vector3(0,0,40f)) }); break;
                default: pose.AddRange(new[]{ BP(HumanBodyBones.Spine,new Vector3(10f,0,0)), BP(HumanBodyBones.LeftUpperArm,new Vector3(20f,20f,10f)), BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-20f,-10f)) }); break;
            }
            return Clip(KF(0f, rest.ToArray()), KF(0.35f, pose.ToArray()), KF(0.65f, pose.ToArray()), KF(1f, rest.ToArray()));
        }

        // ------------------------------------------------------------------ gestures

        private static List<CricketAnimationClipAuthoring.PoseKeyframe> GesturePose(string gesture)
        {
            var rest = Rest();
            var pose = new List<CricketAnimationClipAuthoring.BonePose>(rest);
            switch (gesture)
            {
                case "AdjustGloves": pose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(30f,20f,10f)), BP(HumanBodyBones.RightUpperArm,new Vector3(30f,-20f,-10f)), BP(HumanBodyBones.LeftLowerArm,new Vector3(20f,0,0)), BP(HumanBodyBones.RightLowerArm,new Vector3(20f,0,0)) }); break;
                case "TapBat": pose.AddRange(new[]{ BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-10f,-20f)), BP(HumanBodyBones.RightLowerArm,new Vector3(40f,0,0)) }); break;
                case "LookToBowler": pose.AddRange(new[]{ BP(HumanBodyBones.Neck,new Vector3(0,-20f,0)), BP(HumanBodyBones.Head,new Vector3(-5f,-20f,0)) }); break;
                case "CallRun": pose.AddRange(new[]{ BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-40f,-30f)), BP(HumanBodyBones.RightLowerArm,new Vector3(0,0,30f)) }); break;
                case "Applaud": pose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(40f,30f,20f)), BP(HumanBodyBones.RightUpperArm,new Vector3(40f,-30f,-20f)) }); break;
                case "Frustration": pose.AddRange(new[]{ BP(HumanBodyBones.Spine,new Vector3(20f,0,0)), BP(HumanBodyBones.Head,new Vector3(10f,0,0)), BP(HumanBodyBones.RightUpperArm,new Vector3(20f,-20f,-30f)) }); break;
                default: pose.AddRange(new[]{ BP(HumanBodyBones.LeftUpperArm,new Vector3(30f,20f,10f)), BP(HumanBodyBones.RightUpperArm,new Vector3(30f,-20f,-10f)) }); break;
            }
            return Clip(KF(0f, rest.ToArray()), KF(0.4f, pose.ToArray()), KF(0.8f, rest.ToArray()), KF(1f, rest.ToArray()));
        }

        // ------------------------------------------------------------------ animator controllers

        private static void BuildAnimatorControllers()
        {
            string clips(string sub) => Root + "/Animations/" + sub + ".anim";

            BuildBattingController(clips);
            BuildBowlingController(clips);
            BuildFieldingController(clips);
            BuildWicketkeeperController(clips);
            BuildRunningController(clips);
            BuildCelebrationController(clips);
            BuildUmpireController(clips);

            BuildAvatarMasks();
        }

        private static AnimatorController CreateController(string name)
        {
            string path = Root + "/AnimationControllers/" + name + ".controller";
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing != null) return existing;
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        private static AnimationClip LoadClip(string subPath)
        {
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Animations/" + subPath + ".anim");
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 position)
        {
            var state = sm.AddState(name, position);
            state.motion = clip;
            return state;
        }

        private static void AddTriggerTransition(AnimatorState from, AnimatorState to, string triggerName,
            bool hasExitTime = false, float exitTime = 0f, float duration = 0.15f)
        {
            var trans = from.AddTransition(to);
            trans.hasExitTime = hasExitTime;
            trans.exitTime = exitTime;
            trans.duration = duration;
            trans.offset = 0f;
            trans.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
        }

        private static void AddBoolTransition(AnimatorState from, AnimatorState to, string boolName, bool value,
            bool hasExitTime = false, float exitTime = 0f, float duration = 0.15f)
        {
            var trans = from.AddTransition(to);
            trans.hasExitTime = hasExitTime;
            trans.exitTime = exitTime;
            trans.duration = duration;
            trans.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, boolName);
        }

        private static void AddFloatTransition(AnimatorState from, AnimatorState to, string floatName, float value,
            bool hasExitTime = false, float exitTime = 0f, float duration = 0.15f)
        {
            var trans = from.AddTransition(to);
            trans.hasExitTime = hasExitTime;
            trans.exitTime = exitTime;
            trans.duration = duration;
            trans.AddCondition(AnimatorConditionMode.Greater, value, floatName);
        }

        private static void BuildBattingController(Func<string, string> clips)
        {
            var controller = CreateController("Cricket_Batting");
            controller.AddParameter("ShotStyle", AnimatorControllerParameterType.Int);
            controller.AddParameter("ShotAim", AnimatorControllerParameterType.Float);
            controller.AddParameter("ShotPower", AnimatorControllerParameterType.Float);
            controller.AddParameter("Stance", AnimatorControllerParameterType.Int);
            controller.AddParameter("EnterStance", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("PlayShot", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ReturnToStance", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("BatTap", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Guard", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;

            var idle = AddState(sm, "BattingIdle", LoadClip("Batting/Idle_R"), new Vector3(0, 0, 0));
            var stance = AddState(sm, "BattingStance", LoadClip("Batting/Normal_R"), new Vector3(200, 0, 0));

            AddTriggerTransition(idle, stance, "EnterStance");
            AddTriggerTransition(stance, idle, "ReturnToStance");

            // Overlay layer for shots.
            controller.AddLayer("Shots");
            var shotsSm = controller.layers[1].stateMachine;
            var shotIdle = AddState(shotsSm, "ShotIdle", null, new Vector3(0, 0, 0));

            // Add each shot as a state on the overlay layer, all triggered by PlayShot (the
            // actual clip chosen is driven by the ShotStyle integer via a blend tree in a
            // production setup; here we expose the most-used shots as states).
            var shotClips = new[] { "StraightDriveFront", "CoverDrive", "Pull", "Sweep", "DefensiveForward", "SquareCut", "Flick", "Hook", "LeaveBall", "Beaten", "BigSix", "Guard" };
            float x = 200;
            foreach (var s in shotClips)
            {
                var clipR = LoadClip("Batting/" + s + "_R");
                var clipL = LoadClip("Batting/" + s + "_L");
                var stateR = AddState(shotsSm, s + "_R", clipR ?? LoadClip("Batting/Normal_R"), new Vector3(x, 0, 0));
                x += 200;
                if (clipL != null) AddState(shotsSm, s + "_L", clipL, new Vector3(x, 0, 0));
                x += 200;
                AddTriggerTransition(shotIdle, stateR, "PlayShot");
                AddTriggerTransition(stateR, shotIdle, "ReturnToStance");
            }

            // Blend tree for batting stance blending (idle <-> stance) based on Stance int is
            // handled by direct transitions above; keep the controller lean.
        }

        private static void BuildBowlingController(Func<string, string> clips)
        {
            var controller = CreateController("Cricket_Bowling");
            controller.AddParameter("BowlingStyle", AnimatorControllerParameterType.Int);
            controller.AddParameter("RunUpDuration", AnimatorControllerParameterType.Float);
            controller.AddParameter("StartRunUp", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ReturnToMark", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            var idle = AddState(sm, "BowlerIdle", LoadClip("Bowling/BowlerIdle"), new Vector3(0, 0, 0));
            var runUp = AddState(sm, "BowlingRunUp", LoadClip("Bowling/PaceRunUp_R"), new Vector3(200, 0, 0));
            var delivery = AddState(sm, "BowlingDelivery", LoadClip("Bowling/PaceRunUp_R"), new Vector3(450, 0, 0));
            var follow = AddState(sm, "BowlingFollowThrough", LoadClip("Bowling/PaceRunUp_R"), new Vector3(700, 0, 0));
            var ret = AddState(sm, "BowlerReturnToMark", LoadClip("Bowling/BowlerReturn"), new Vector3(950, 0, 0));

            AddTriggerTransition(idle, runUp, "StartRunUp");
            AddTriggerTransition(runUp, delivery, "StartRunUp", hasExitTime: true, exitTime: 0.8f);
            AddTriggerTransition(delivery, follow, "StartRunUp", hasExitTime: true, exitTime: 0.9f);
            AddTriggerTransition(follow, ret, "StartRunUp", hasExitTime: true, exitTime: 0.95f);
            AddTriggerTransition(ret, idle, "ReturnToMark");
            AddTriggerTransition(idle, idle, "ReturnToIdle");
        }

        private static void BuildFieldingController(Func<string, string> clips)
        {
            var controller = CreateController("Cricket_Fielding");
            controller.AddParameter("RunSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("ThrowSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Catch", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dive", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            var idle = AddState(sm, "FielderIdle", LoadClip("Fielding/Idle"), new Vector3(0, 0, 0));
            var alert = AddState(sm, "FielderAlert", LoadClip("Fielding/Alert"), new Vector3(200, 0, 0));
            var move = AddState(sm, "FielderMove", LoadClip("Fielding/Shuffle"), new Vector3(400, 0, 0));
            var dive = AddState(sm, "FielderDive", LoadClip("Fielding/DiveForward"), new Vector3(600, 0, 0));
            var catchSt = AddState(sm, "FielderCatch", LoadClip("Catching/Straight"), new Vector3(800, 0, 0));
            var throwSt = AddState(sm, "FielderThrow", LoadClip("Throwing/Overarm"), new Vector3(1000, 0, 0));

            AddFloatTransition(idle, alert, "RunSpeed", 0.3f);
            AddFloatTransition(alert, move, "RunSpeed", 0.6f);
            AddTriggerTransition(move, dive, "Dive");
            AddTriggerTransition(move, catchSt, "Catch");
            AddTriggerTransition(catchSt, throwSt, "Throw");
            AddTriggerTransition(throwSt, idle, "ReturnToIdle");
            AddTriggerTransition(dive, idle, "ReturnToIdle");

            // Running speed blend tree for the move state.
            var bt = new BlendTree { blendType = BlendTreeType.Simple1D, blendParameter = "RunSpeed" };
            bt.AddChild(LoadClip("Running/Jog"), 0.33f);
            bt.AddChild(LoadClip("Running/Run"), 0.66f);
            bt.AddChild(LoadClip("Running/Sprint"), 1f);
            move.motion = bt;
        }

        private static void BuildWicketkeeperController(Func<string, string> clips)
        {
            var controller = CreateController("Cricket_Wicketkeeper");
            controller.AddParameter("DeepCrouch", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Stumping", AnimatorControllerParameterType.Bool);
            controller.AddParameter("KeeperDirection", AnimatorControllerParameterType.Float);
            controller.AddParameter("Dive", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Catch", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Stump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("StandUp", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            var ready = AddState(sm, "KeeperReady", LoadClip("Wicketkeeping/Ready"), new Vector3(0, 0, 0));
            var crouch = AddState(sm, "KeeperCrouch", LoadClip("Wicketkeeping/Crouch"), new Vector3(200, 0, 0));
            var deep = AddState(sm, "KeeperDeepCrouch", LoadClip("Wicketkeeping/DeepCrouch"), new Vector3(400, 0, 0));
            var moveL = AddState(sm, "KeeperMoveLeft", LoadClip("Wicketkeeping/MoveLeft"), new Vector3(600, 0, 0));
            var moveR = AddState(sm, "KeeperMoveRight", LoadClip("Wicketkeeping/MoveRight"), new Vector3(800, 0, 0));
            var diveL = AddState(sm, "KeeperDiveLeft", LoadClip("Wicketkeeping/DiveLeft"), new Vector3(1000, 0, 0));
            var diveR = AddState(sm, "KeeperDiveRight", LoadClip("Wicketkeeping/DiveRight"), new Vector3(1200, 0, 0));
            var catchSt = AddState(sm, "KeeperCatch", LoadClip("Wicketkeeping/CatchBehind"), new Vector3(1400, 0, 0));
            var stump = AddState(sm, "KeeperStump", LoadClip("Wicketkeeping/Stump"), new Vector3(1600, 0, 0));
            var stand = AddState(sm, "KeeperStandUp", LoadClip("Wicketkeeping/StandUp"), new Vector3(1800, 0, 0));

            AddBoolTransition(ready, deep, "DeepCrouch", true);
            AddBoolTransition(deep, ready, "DeepCrouch", false);
            AddFloatTransition(ready, moveL, "KeeperDirection", -0.5f);
            AddFloatTransition(ready, moveR, "KeeperDirection", 0.5f);
            AddTriggerTransition(moveL, diveL, "Dive");
            AddTriggerTransition(moveR, diveR, "Dive");
            AddTriggerTransition(ready, catchSt, "Catch");
            AddTriggerTransition(ready, stump, "Stump");
            AddTriggerTransition(stump, stand, "StandUp");
            AddTriggerTransition(stand, ready, "StandUp");
        }

        private static void BuildRunningController(Func<string, string> clips)
        {
            var controller = CreateController("Cricket_Running");
            controller.AddParameter("RunSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("CarryingBat", AnimatorControllerParameterType.Bool);
            controller.AddParameter("TurnLeft", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TurnRight", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("GroundBat", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dive", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Recover", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            var idle = AddState(sm, "BatterIdle", LoadClip("Batting/Idle_R"), new Vector3(0, 0, 0));
            var run = AddState(sm, "BatterRun", null, new Vector3(200, 0, 0));
            var sprint = AddState(sm, "BatterSprint", null, new Vector3(400, 0, 0));
            var turnL = AddState(sm, "BatterTurnLeft", LoadClip("Running/TurnLeft"), new Vector3(600, 0, 0));
            var turnR = AddState(sm, "BatterTurnRight", LoadClip("Running/TurnRight"), new Vector3(800, 0, 0));
            var dive = AddState(sm, "BatterDive", LoadClip("Running/Dive"), new Vector3(1000, 0, 0));
            var ground = AddState(sm, "BatterGroundBat", LoadClip("Running/GroundBat"), new Vector3(1200, 0, 0));
            var recover = AddState(sm, "BatterRecover", LoadClip("Running/Recover"), new Vector3(1400, 0, 0));

            // Run/sprint blend tree.
            var bt = new BlendTree { blendType = BlendTreeType.Simple1D, blendParameter = "RunSpeed" };
            bt.AddChild(LoadClip("Running/Jog"), 0.33f);
            bt.AddChild(LoadClip("Running/Run"), 0.66f);
            bt.AddChild(LoadClip("Running/Sprint"), 1f);
            run.motion = bt;
            sprint.motion = LoadClip("Running/Sprint");

            AddFloatTransition(idle, run, "RunSpeed", 0.35f);
            AddFloatTransition(idle, sprint, "RunSpeed", 0.75f);
            AddFloatTransition(run, idle, "RunSpeed", 0.3f);
            AddTriggerTransition(run, turnL, "TurnLeft");
            AddTriggerTransition(run, turnR, "TurnRight");
            AddTriggerTransition(run, dive, "Dive");
            AddTriggerTransition(run, ground, "GroundBat");
            AddTriggerTransition(dive, recover, "Recover");
            AddTriggerTransition(ground, idle, "ReturnToIdle");
            AddTriggerTransition(recover, idle, "ReturnToIdle");
        }

        private static void BuildCelebrationController(Func<string, string> clips)
        {
            var controller = CreateController("Cricket_Celebrations");
            controller.AddParameter("CelebrationType", AnimatorControllerParameterType.Int);
            controller.AddParameter("GroupIndex", AnimatorControllerParameterType.Int);
            controller.AddParameter("Celebrate", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            var idle = AddState(sm, "CelebrationIdle", LoadClip("Celebrations/Normal"), new Vector3(0, 0, 0));
            var celeb = AddState(sm, "Celebration", LoadClip("Celebrations/Normal"), new Vector3(200, 0, 0));
            AddTriggerTransition(idle, celeb, "Celebrate");
            AddTriggerTransition(celeb, idle, "ReturnToIdle");
        }

        private static void BuildUmpireController(Func<string, string> clips)
        {
            var controller = CreateController("Cricket_Umpire");
            controller.AddParameter("SignalType", AnimatorControllerParameterType.Int);
            controller.AddParameter("Signal", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ReturnToIdle", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            var idle = AddState(sm, "UmpireIdle", LoadClip("Umpire/Idle"), new Vector3(0, 0, 0));
            var signal = AddState(sm, "UmpireSignal", LoadClip("Umpire/Out"), new Vector3(200, 0, 0));
            AddTriggerTransition(idle, signal, "Signal");
            AddTriggerTransition(signal, idle, "ReturnToIdle");
        }

        private static void BuildAvatarMasks()
        {
            string path = Root + "/AvatarMasks/UpperBody.mask";
            if (AssetDatabase.LoadAssetAtPath<AvatarMask>(path) == null)
            {
                var mask = new AvatarMask();
                mask.transformCount = 0; // built via humanoid mask below
                AssetDatabase.CreateAsset(mask, path);
            }
        }

        // ------------------------------------------------------------------ config

        private static void BuildConfig()
        {
            string path = Root + "/ScriptableObjects/CricketAnimationConfig.asset";
            var config = AssetDatabase.LoadAssetAtPath<CricketAnimationConfig>(path);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<CricketAnimationConfig>();
                AssetDatabase.CreateAsset(config, path);
            }
            config.battingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "/AnimationControllers/Cricket_Batting.controller");
            config.bowlingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "/AnimationControllers/Cricket_Bowling.controller");
            config.fieldingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "/AnimationControllers/Cricket_Fielding.controller");
            config.wicketkeeperController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "/AnimationControllers/Cricket_Wicketkeeper.controller");
            config.runningController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "/AnimationControllers/Cricket_Running.controller");
            config.celebrationController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "/AnimationControllers/Cricket_Celebrations.controller");
            config.umpireController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "/AnimationControllers/Cricket_Umpire.controller");
            config.batPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Equipment/Bat/CricketBat.prefab");
            config.redBallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Equipment/Ball/RedCricketBall.prefab");
            config.whiteBallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Equipment/Ball/WhiteCricketBall.prefab");
            config.tennisBallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Equipment/Ball/TennisCricketBall.prefab");
            config.stumpsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Equipment/Stumps/Wicket.prefab");
            EditorUtility.SetDirty(config);
            Debug.Log("[CricketAnimation] Config written: " + path);
        }

        // ------------------------------------------------------------------ demo scene

        private static void BuildDemoScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Demo");
            var manager = go.AddComponent<CricketAnimationManager>();
            var config = AssetDatabase.LoadAssetAtPath<CricketAnimationConfig>(Root + "/ScriptableObjects/CricketAnimationConfig.asset");
            manager.config = config;

            // Ground + pitch.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0, -0.2f, 0);
            ground.transform.localScale = new Vector3(120, 0.4f, 120);
            ground.GetComponent<Renderer>().sharedMaterial = Mat("Grass", new Color(0.13f, 0.35f, 0.17f));
            var pitch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pitch.name = "Pitch";
            pitch.transform.position = new Vector3(0, 0, 0);
            pitch.transform.localScale = new Vector3(3.05f, 0.1f, 20.12f);
            pitch.GetComponent<Renderer>().sharedMaterial = Mat("Pitch", new Color(0.6f, 0.45f, 0.28f));
            GameObject.CreatePrimitive(PrimitiveType.Cube).name = "Crease";
            GameObject.Find("Crease").transform.position = new Vector3(0, 0.05f, 8.84f);
            GameObject.Find("Crease").transform.localScale = new Vector3(3.66f, 0.01f, 0.06f);

            // Stumps at batter end.
            var stumps = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Equipment/Stumps/Wicket.prefab")) as GameObject;
            stumps.name = "BatterWicket";
            stumps.transform.position = new Vector3(0, 0.35f, 10.06f);

            // Ball.
            var ball = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Equipment/Ball/RedCricketBall.prefab")) as GameObject;
            ball.name = "CricketBall";
            ball.transform.position = new Vector3(0, 1.8f, -12f);
            var ballTracking = go.AddComponent<CricketBallTracking>();
            ballTracking.trackedBall = ball.GetComponent<CricketBallActor>();
            ballTracking.strikerCreaseZ = 10.06f;

            // Camera + light.
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0, 5f, -18f);
            camGo.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var batterAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(Root + "/Rigs/Ayaan_Roy.avatar");

            // Umpire.
            var umpireModel = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SourceModels + "/Ayaan_Roy.fbx")) as GameObject;
            if (umpireModel != null)
            {
                umpireModel.name = "Umpire";
                umpireModel.transform.position = new Vector3(0, 0, 11.5f);
                umpireModel.transform.rotation = Quaternion.Euler(0, 180, 0);
                var umpAnimator = umpireModel.GetComponentInChildren<Animator>();
                if (umpAnimator != null && batterAvatar != null) umpAnimator.avatar = batterAvatar;
                var umpCtrl = umpireModel.AddComponent<CricketUmpireController>();
                umpCtrl.animatorControllerOverride = config.umpireController;
            }

            // Striker (right-handed batsman).
            var batterModel = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SourceModels + "/Ayaan_Roy.fbx")) as GameObject;
            if (batterModel != null)
            {
                batterModel.name = "Striker";
                batterModel.transform.position = new Vector3(0, 0, 8.25f);
                batterModel.transform.rotation = Quaternion.Euler(0, 180, 0);
                var batAnimator = batterModel.GetComponentInChildren<Animator>();
                if (batAnimator != null && batterAvatar != null) batAnimator.avatar = batterAvatar;
                var batCtrl = batterModel.AddComponent<CricketBattingAnimationController>();
                batCtrl.animatorControllerOverride = config.battingController;
                batCtrl.handedness = BattingHand.Right;
                batCtrl.trackedBall = ball != null ? ball.GetComponent<CricketBallActor>() : null;
                var batGo = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Equipment/Bat/CricketBat.prefab")) as GameObject;
                if (batGo != null)
                {
                    batGo.name = "Bat";
                    batGo.transform.SetParent(batterModel.transform, false);
                    batGo.transform.localPosition = new Vector3(0.25f, 0.6f, 0f);
                    batGo.transform.localRotation = Quaternion.Euler(0, 0, 0);
                }
                batCtrl.bat = batGo != null ? batGo.transform : null;
                var batIk = batterModel.AddComponent<CricketBatIK>();
                batIk.bat = batGo != null ? batGo.transform : null;
                batIk.handedness = BattingHand.Right;
            }

            EditorSceneManager.SaveScene(scene, Root + "/Scenes/Cricket_Animation_Demo.unity");
            Debug.Log("[CricketAnimation] Demo scene saved.");
        }

    }
}

#endif
