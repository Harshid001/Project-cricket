using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CricketArena.CharacterArt
{
    /// <summary>Builds separate cricket helmet, grille, batting-pad and glove meshes on Humanoid rig attachments.</summary>
    [InitializeOnLoad]
    public static class CricketCharacterEquipmentBuilder
    {
        private const string AssetFolder = "Assets/_Cricket/Art/Equipment";
        private const string HelmetShellPath = AssetFolder + "/BattingHelmetShell.asset";
        private const string HelmetGrillePath = AssetFolder + "/BattingHelmetGrille.asset";
        private const string HelmetPaddingPath = AssetFolder + "/BattingHelmetPadding.asset";
        private const string PadShellPath = AssetFolder + "/BattingPadShell.asset";
        private const string PadRibsPath = AssetFolder + "/BattingPadRibs.asset";
        private const string PadStrapsPath = AssetFolder + "/BattingPadStraps.asset";
        private const string LeftGloveShellPath = AssetFolder + "/BattingGloveShell.asset";
        private const string RightGloveShellPath = AssetFolder + "/BattingGloveRightShell.asset";
        private const string LeftGlovePadsPath = AssetFolder + "/BattingGloveFingerPads.asset";
        private const string RightGlovePadsPath = AssetFolder + "/BattingGloveRightFingerPads.asset";
        private const string LeftGloveSegmentPath = AssetFolder + "/BattingGloveFingerSegmentLeft.asset";
        private const string RightGloveSegmentPath = AssetFolder + "/BattingGloveFingerSegmentRight.asset";

        private static readonly HumanBodyBones[] LeftFingerBones =
        {
            HumanBodyBones.LeftIndexProximal,
            HumanBodyBones.LeftIndexIntermediate,
            HumanBodyBones.LeftMiddleProximal,
            HumanBodyBones.LeftMiddleIntermediate,
            HumanBodyBones.LeftRingProximal,
            HumanBodyBones.LeftRingIntermediate,
            HumanBodyBones.LeftLittleProximal,
            HumanBodyBones.LeftLittleIntermediate,
            HumanBodyBones.LeftThumbProximal,
            HumanBodyBones.LeftThumbIntermediate
        };

        private static readonly HumanBodyBones[] RightFingerBones =
        {
            HumanBodyBones.RightIndexProximal,
            HumanBodyBones.RightIndexIntermediate,
            HumanBodyBones.RightMiddleProximal,
            HumanBodyBones.RightMiddleIntermediate,
            HumanBodyBones.RightRingProximal,
            HumanBodyBones.RightRingIntermediate,
            HumanBodyBones.RightLittleProximal,
            HumanBodyBones.RightLittleIntermediate,
            HumanBodyBones.RightThumbProximal,
            HumanBodyBones.RightThumbIntermediate
        };

        static CricketCharacterEquipmentBuilder()
        {
            EditorApplication.delayCall += RefreshStaleEquipmentAssetsOnce;
        }

        private static void RefreshStaleEquipmentAssetsOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RefreshStaleEquipmentAssetsOnce;
                return;
            }

            Mesh padMesh = AssetDatabase.LoadAssetAtPath<Mesh>(PadShellPath);
            Mesh rightGlove = AssetDatabase.LoadAssetAtPath<Mesh>(RightGloveShellPath);
            Mesh fingerSegment = AssetDatabase.LoadAssetAtPath<Mesh>(LeftGloveSegmentPath);
            bool stale = padMesh == null || padMesh.bounds.center.y < 0f || rightGlove == null || fingerSegment == null;
            if (!stale) return;

            CricketGeneratedCharacterBuilder.BuildHumanoidPlayerPrefabs(false);

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && activeScene.path == "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity")
            {
                bool wasDirty = activeScene.isDirty;
                CricketArenaVisualUpgrade.ApplyCharacterModels(activeScene);
                EditorSceneManager.MarkSceneDirty(activeScene);
                if (!wasDirty)
                    EditorSceneManager.SaveScene(activeScene);
            }
        }

        public static void AddBattingEquipment(GameObject characterRoot, Animator animator)
        {
            EnsureFolder(AssetFolder);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform leftShin = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform rightShin = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);

            Material shell = EnsureMaterial("BattingHelmetShell.mat", new Color(0.025f, 0.045f, 0.052f), 0.08f, 0.45f);
            Material metal = EnsureMaterial("BattingHelmetGrille.mat", new Color(0.59f, 0.63f, 0.62f), 0.85f, 0.55f);
            Material padding = EnsureMaterial("BattingHelmetPadding.mat", new Color(0.085f, 0.09f, 0.082f), 0f, 0.30f);
            Material pad = EnsureMaterial("BattingPadShell.mat", new Color(0.86f, 0.84f, 0.77f), 0f, 0.26f);
            Material rib = EnsureMaterial("BattingPadRibs.mat", new Color(0.95f, 0.94f, 0.88f), 0f, 0.24f);
            Material strap = EnsureMaterial("BattingPadStraps.mat", new Color(0.18f, 0.20f, 0.20f), 0f, 0.15f);
            Material glove = EnsureMaterial("BattingGloveShell.mat", new Color(0.89f, 0.87f, 0.80f), 0f, 0.22f);
            Material glovePad = EnsureMaterial("BattingGloveFingerPads.mat", new Color(0.97f, 0.95f, 0.89f), 0f, 0.22f);

            ClearExistingEquipment(characterRoot.transform);

            if (head != null) AddHelmet(head, shell, metal, padding);
            if (leftShin != null) AddPad(leftShin, "Left Batting Pad", pad, rib, strap);
            if (rightShin != null) AddPad(rightShin, "Right Batting Pad", pad, rib, strap);
            if (leftHand != null) AddGlove(animator, leftHand, "Left Batting Glove", true, glove, glovePad);
            if (rightHand != null) AddGlove(animator, rightHand, "Right Batting Glove", false, glove, glovePad);
        }

        private static void ClearExistingEquipment(Transform root)
        {
            if (root == null) return;
            var toDestroy = new List<GameObject>();
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root) continue;
                if (child.name == "HelmetRoot" || child.name == "BattingPadRoot" || child.name == "BattingGloveRoot")
                    toDestroy.Add(child.gameObject);
            }
            foreach (GameObject item in toDestroy)
            {
                if (item != null) UnityEngine.Object.DestroyImmediate(item);
            }
        }

        private static void AddGlove(Animator animator, Transform hand, string name, bool isLeft, Material shell, Material fingerPads)
        {
            float dorsalSign = isLeft ? 1f : -1f;
            Transform root = GetOrCreateChild(hand, "BattingGloveRoot");
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;

            string shellPath = isLeft ? LeftGloveShellPath : RightGloveShellPath;
            string handPadPath = isLeft ? LeftGlovePadsPath : RightGlovePadsPath;
            string segmentPath = isLeft ? LeftGloveSegmentPath : RightGloveSegmentPath;

            Mesh shellMesh = EnsureMesh(shellPath, () => CreateGloveShell(dorsalSign));
            Mesh handPadMesh = EnsureMesh(handPadPath, () => CreateGloveHandPads(dorsalSign));
            Mesh segmentMesh = EnsureMesh(segmentPath, () => CreateGloveFingerSegment(dorsalSign));

            AddPart(root, name + " Palm", shellMesh, shell);
            AddPart(root, name + " Back Pads", handPadMesh, fingerPads);

            HumanBodyBones[] bones = isLeft ? LeftFingerBones : RightFingerBones;
            foreach (HumanBodyBones boneId in bones)
            {
                Transform finger = animator.GetBoneTransform(boneId);
                if (finger == null) continue;

                float segmentLength = EstimateFingerSegmentLength(finger, boneId);
                Transform fingerRoot = GetOrCreateChild(finger, "BattingGloveRoot");
                fingerRoot.localPosition = Vector3.zero;
                fingerRoot.localRotation = Quaternion.identity;
                fingerRoot.localScale = new Vector3(1f, segmentLength / 0.025f, 1f);
                AddPart(fingerRoot, boneId.ToString() + " Guard", segmentMesh, fingerPads);
            }
        }

        private static float EstimateFingerSegmentLength(Transform finger, HumanBodyBones boneId)
        {
            if (finger.childCount > 0)
            {
                float dist = finger.GetChild(0).localPosition.magnitude;
                if (dist > 0.010f && dist < 0.06f)
                    return dist;
            }
            return boneId.ToString().Contains("Thumb") ? 0.028f : 0.024f;
        }

        private static void AddHelmet(Transform head, Material shell, Material metal, Material padding)
        {
            Transform root = GetOrCreateChild(head, "HelmetRoot");
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;

            AddPart(root, "Protective Shell", EnsureMesh(HelmetShellPath, CreateHelmetShell), shell);
            AddPart(root, "Metal Face Grille", EnsureMesh(HelmetGrillePath, CreateHelmetGrille), metal);
            AddPart(root, "Internal Padding", EnsureMesh(HelmetPaddingPath, CreateHelmetPadding), padding);
        }

        private static void AddPad(Transform shin, string name, Material pad, Material ribs, Material straps)
        {
            Transform root = GetOrCreateChild(shin, "BattingPadRoot");
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;
            AddPart(root, name + " Shell", EnsureMesh(PadShellPath, CreatePadShell), pad);
            AddPart(root, name + " Raised Ribs", EnsureMesh(PadRibsPath, CreatePadRibs), ribs);
            AddPart(root, name + " Straps", EnsureMesh(PadStrapsPath, CreatePadStraps), straps);
        }

        private static Mesh CreateHelmetShell()
        {
            const int rows = 11, columns = 36;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            const float cx = 0f, cy = 0.044f, cz = 0.046f;
            const float rxOut = 0.115f, ryOut = 0.136f, rzOut = 0.128f;
            const float rxIn = 0.106f, ryIn = 0.127f, rzIn = 0.119f;

            void AddShellRingVertices(float rx, float ry, float rz)
            {
                for (int r = 0; r <= rows; r++)
                {
                    float rowT = r / (float)rows;
                    float polar = Mathf.Lerp(0.02f, Mathf.PI * 0.54f, rowT);
                    float lowerFactor = Mathf.Clamp01((rowT - 0.65f) / 0.35f);
                    for (int c = 0; c <= columns; c++)
                    {
                        float azimuth = c * Mathf.PI * 2f / columns;
                        float sinA = Mathf.Sin(azimuth);
                        float cosA = Mathf.Cos(azimuth);
                        float ring = Mathf.Sin(polar);
                        float rearSkirt = lowerFactor * Mathf.Clamp01((0.35f - sinA) / 0.85f) * 0.048f;
                        vertices.Add(new Vector3(
                            cx + rx * ring * cosA,
                            cy + ry * Mathf.Cos(polar) - rearSkirt,
                            cz + rz * ring * sinA));
                        uvs.Add(new Vector2(c / (float)columns, rowT));
                    }
                }
            }

            AddShellRingVertices(rxOut, ryOut, rzOut);
            int innerOffset = vertices.Count;
            AddShellRingVertices(rxIn, ryIn, rzIn);

            int stride = columns + 1;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int a = r * stride + c;
                    int b = a + 1;
                    int d = (r + 1) * stride + c;
                    int e = d + 1;
                    triangles.AddRange(new[] { a, b, d, b, e, d });

                    int ia = innerOffset + a;
                    int ib = innerOffset + b;
                    int id = innerOffset + d;
                    int ie = innerOffset + e;
                    triangles.AddRange(new[] { ia, id, ib, ib, id, ie });
                }

            int rimRow = rows * stride;
            for (int c = 0; c < columns; c++)
            {
                int oA = rimRow + c;
                int oB = oA + 1;
                int iA = innerOffset + oA;
                int iB = innerOffset + oB;
                triangles.AddRange(new[] { oA, oB, iA, oB, iB, iA });
            }

            // Front visor peak projecting forward from the brow.
            AppendVisorPeak(vertices, uvs, triangles);
            return MakeMesh("BattingHelmetShell", vertices, uvs, triangles);
        }

        private static void AppendVisorPeak(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            const int arcSegs = 12;
            const int depthSegs = 3;
            int baseStart = vertices.Count;

            for (int side = 0; side < 2; side++)
            {
                float yOffset = side == 0 ? 0.0045f : -0.0045f;
                for (int d = 0; d <= depthSegs; d++)
                {
                    float dt = d / (float)depthSegs;
                    for (int a = 0; a <= arcSegs; a++)
                    {
                        float u = a / (float)arcSegs * 2f - 1f;
                        float x = u * Mathf.Lerp(0.098f, 0.086f, dt * 0.65f);
                        float arch = (1f - u * u) * 0.012f;
                        float z = 0.160f + dt * 0.056f * (1f - u * u * 0.35f);
                        float y = 0.044f + arch - dt * 0.014f + yOffset;
                        vertices.Add(new Vector3(x, y, z));
                        uvs.Add(new Vector2(a / (float)arcSegs, dt));
                    }
                }
            }

            int stride = arcSegs + 1;
            int layerSize = (depthSegs + 1) * stride;
            int bottomStart = baseStart + layerSize;

            for (int d = 0; d < depthSegs; d++)
                for (int a = 0; a < arcSegs; a++)
                {
                    int t0 = baseStart + d * stride + a;
                    int t1 = t0 + 1;
                    int t2 = t0 + stride;
                    int t3 = t2 + 1;
                    triangles.AddRange(new[] { t0, t2, t1, t1, t2, t3 });

                    int b0 = bottomStart + d * stride + a;
                    int b1 = b0 + 1;
                    int b2 = b0 + stride;
                    int b3 = b2 + 1;
                    triangles.AddRange(new[] { b0, b1, b2, b1, b3, b2 });
                }

            for (int a = 0; a < arcSegs; a++)
            {
                int frontTopA = baseStart + depthSegs * stride + a;
                int frontTopB = frontTopA + 1;
                int frontBotA = bottomStart + depthSegs * stride + a;
                int frontBotB = frontBotA + 1;
                triangles.AddRange(new[] { frontTopA, frontBotA, frontTopB, frontTopB, frontBotA, frontBotB });
            }

            for (int d = 0; d < depthSegs; d++)
            {
                int leftTopA = baseStart + d * stride;
                int leftTopB = leftTopA + stride;
                int leftBotA = bottomStart + d * stride;
                int leftBotB = leftBotA + stride;
                triangles.AddRange(new[] { leftTopA, leftBotA, leftTopB, leftTopB, leftBotA, leftBotB });

                int rightTopA = baseStart + d * stride + arcSegs;
                int rightTopB = rightTopA + stride;
                int rightBotA = bottomStart + d * stride + arcSegs;
                int rightBotB = rightBotA + stride;
                triangles.AddRange(new[] { rightTopA, rightTopB, rightBotA, rightTopB, rightBotB, rightBotA });
            }
        }

        private static Mesh CreateHelmetGrille()
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float[] bars = { -0.056f, 0f, 0.056f };
            foreach (float x in bars)
                AppendTube(vertices, uvs, triangles, new[]
                {
                    new Vector3(x * 1.12f, 0.036f, 0.178f),
                    new Vector3(x, -0.018f, 0.196f),
                    new Vector3(x * 0.94f, -0.062f, 0.186f),
                    new Vector3(x * 0.78f, -0.094f, 0.156f)
                }, 0.0040f, 8);

            // Outer cheek bars.
            foreach (float sign in new[] { -1f, 1f })
                AppendTube(vertices, uvs, triangles, new[]
                {
                    new Vector3(sign * 0.098f, 0.022f, 0.125f),
                    new Vector3(sign * 0.094f, -0.024f, 0.165f),
                    new Vector3(sign * 0.072f, -0.074f, 0.168f)
                }, 0.0038f, 7);

            // Two horizontal bars placed cleanly below eye-line (y = +0.025) and ahead of nose (z = +0.156).
            foreach (var row in new[] { (y: -0.020f, zMid: 0.197f, zSide: 0.170f, w: 0.092f), (y: -0.064f, zMid: 0.187f, zSide: 0.160f, w: 0.078f) })
                AppendTube(vertices, uvs, triangles, new[]
                {
                    new Vector3(-row.w, row.y + 0.004f, row.zSide),
                    new Vector3(-row.w * 0.5f, row.y, row.zMid),
                    new Vector3(row.w * 0.5f, row.y, row.zMid),
                    new Vector3(row.w, row.y + 0.004f, row.zSide)
                }, 0.0040f, 8);

            return MakeMesh("BattingHelmetGrille", vertices, uvs, triangles);
        }

        private static Mesh CreateHelmetPadding()
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var ring = new Vector3[29];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / (ring.Length - 1);
                ring[i] = new Vector3(0.104f * Mathf.Cos(angle), 0.036f, 0.046f + 0.116f * Mathf.Sin(angle));
            }
            AppendTube(vertices, uvs, triangles, ring, 0.0085f, 8);

            foreach (float sign in new[] { -1f, 1f })
                AppendTube(vertices, uvs, triangles, new[]
                {
                    new Vector3(sign * 0.101f, 0.024f, 0.058f),
                    new Vector3(sign * 0.098f, -0.022f, 0.088f),
                    new Vector3(sign * 0.076f, -0.064f, 0.118f)
                }, 0.011f, 8);

            AppendTube(vertices, uvs, triangles, new[]
            {
                new Vector3(-0.065f, -0.004f, -0.056f),
                new Vector3(0f, -0.010f, -0.068f),
                new Vector3(0.065f, -0.004f, -0.056f)
            }, 0.010f, 8);
            return MakeMesh("BattingHelmetPadding", vertices, uvs, triangles);
        }

        private static void EvaluatePadProfile(float t, float u, out Vector3 inner, out Vector3 outer)
        {
            // LeftLeg/RightLeg +Y runs downward from knee (0) toward ankle (+0.382).
            float y = Mathf.Lerp(-0.065f, 0.325f, t);
            float taper = Mathf.Lerp(1.02f, 0.84f, Mathf.Pow(t, 1.3f));
            float topRound = t < 0.12f ? Mathf.Lerp(0.84f, 1.0f, Mathf.Sin(t / 0.12f * Mathf.PI * 0.5f)) : 1f;
            float angle = u * (Mathf.PI * 0.47f);
            float sinA = Mathf.Sin(angle);
            float cosA = Mathf.Cos(angle);

            const float zCenter = -0.006f;
            float rxIn = 0.082f * taper * topRound;
            float rzIn = 0.070f * taper;
            inner = new Vector3(rxIn * sinA, y, zCenter + rzIn * cosA);

            float thickness = (0.023f + 0.013f * Mathf.Cos(u * Mathf.PI * 0.5f)) * Mathf.Lerp(0.95f, 0.85f, t);
            Vector3 radial = new Vector3(sinA, 0f, cosA).normalized;
            outer = inner + radial * thickness;
        }

        private static Mesh CreatePadShell()
        {
            const int rows = 14, columns = 10;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var backVertices = new List<Vector3>();

            for (int row = 0; row <= rows; row++)
            {
                float t = row / (float)rows;
                for (int col = 0; col <= columns; col++)
                {
                    float u = col / (float)columns * 2f - 1f;
                    EvaluatePadProfile(t, u, out Vector3 inner, out Vector3 outer);
                    vertices.Add(outer);
                    backVertices.Add(inner);
                    uvs.Add(new Vector2(col / (float)columns, t));
                }
            }

            int frontCount = vertices.Count;
            vertices.AddRange(backVertices);
            int frontUvCount = uvs.Count;
            uvs.AddRange(uvs.GetRange(0, frontUvCount));

            int stride = columns + 1;
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < columns; col++)
                {
                    int a = row * stride + col, b = a + 1, c = a + stride, d = c + 1;
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                    int ba = frontCount + a, bb = frontCount + b, bc = frontCount + c, bd = frontCount + d;
                    triangles.AddRange(new[] { ba, bc, bb, bb, bc, bd });
                }

            for (int row = 0; row < rows; row++)
            {
                int lA = row * stride, lB = (row + 1) * stride;
                triangles.AddRange(new[] { lA, lB, frontCount + lA, lB, frontCount + lB, frontCount + lA });

                int rA = row * stride + columns, rB = (row + 1) * stride + columns;
                triangles.AddRange(new[] { rA, frontCount + rA, rB, rB, frontCount + rA, frontCount + rB });
            }

            for (int col = 0; col < columns; col++)
            {
                int topA = col, topB = col + 1;
                triangles.AddRange(new[] { topA, frontCount + topA, topB, topB, frontCount + topA, frontCount + topB });

                int botA = rows * stride + col, botB = botA + 1;
                triangles.AddRange(new[] { botA, botB, frontCount + botA, botB, frontCount + botB, frontCount + botA });
            }

            return MakeMesh("BattingPadShell", vertices, uvs, triangles);
        }

        private static Mesh CreatePadRibs()
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            // Vertical front cane channels from just below knee roll down to shin base.
            foreach (float u in new[] { -0.54f, -0.18f, 0.18f, 0.54f })
            {
                var path = new Vector3[5];
                for (int i = 0; i < path.Length; i++)
                {
                    float t = Mathf.Lerp(0.24f, 0.96f, i / (float)(path.Length - 1));
                    EvaluatePadProfile(t, u, out _, out Vector3 outer);
                    path[i] = outer + new Vector3(Mathf.Sin(u * Mathf.PI * 0.47f) * 0.002f, 0f, Mathf.Cos(u * Mathf.PI * 0.47f) * 0.002f);
                }
                AppendTube(vertices, uvs, triangles, path, 0.0075f, 8);
            }

            // Horizontal knee-roll bolsters across the knee cap region.
            foreach (float t in new[] { 0.08f, 0.17f })
            {
                var path = new Vector3[7];
                for (int i = 0; i < path.Length; i++)
                {
                    float u = Mathf.Lerp(-0.72f, 0.72f, i / (float)(path.Length - 1));
                    EvaluatePadProfile(t, u, out _, out Vector3 outer);
                    path[i] = outer + new Vector3(0f, 0f, 0.003f);
                }
                AppendTube(vertices, uvs, triangles, path, 0.0085f, 8);
            }

            return MakeMesh("BattingPadRibs", vertices, uvs, triangles);
        }

        private static Mesh CreatePadStraps()
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach (float t in new[] { 0.36f, 0.62f, 0.86f })
            {
                EvaluatePadProfile(t, -1f, out Vector3 leftWing, out _);
                EvaluatePadProfile(t, 1f, out Vector3 rightWing, out _);
                float y = leftWing.y;
                float backZ = -0.105f;
                AppendTube(vertices, uvs, triangles, new[]
                {
                    leftWing,
                    new Vector3(leftWing.x * 0.72f, y, backZ * 0.75f),
                    new Vector3(0f, y, backZ),
                    new Vector3(rightWing.x * 0.72f, y, backZ * 0.75f),
                    rightWing
                }, 0.006f, 7);
            }
            return MakeMesh("BattingPadStraps", vertices, uvs, triangles);
        }

        private static Mesh CreateGloveShell(float dorsalSign)
        {
            // Hand bone +Y points distally (wrist 0 -> knuckles +0.096), +Z toward thumb edge,
            // and dorsalSign * +X points toward the back of the hand.
            return CreateEllipsoidMesh(
                "BattingGloveShell",
                new Vector3(dorsalSign * 0.004f, 0.034f, -0.002f),
                new Vector3(0.029f, 0.062f, 0.047f),
                12, 20);
        }

        private static Mesh CreateGloveHandPads(float dorsalSign)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            foreach (float y in new[] { 0.032f, 0.058f, 0.082f })
            {
                float backX = dorsalSign * 0.032f;
                AppendTube(vertices, uvs, triangles, new[]
                {
                    new Vector3(backX * 0.78f, y, -0.038f),
                    new Vector3(backX, y, 0f),
                    new Vector3(backX * 0.78f, y, 0.034f)
                }, 0.0095f, 8);
            }

            // Wrist strap cuff on the back of the wrist.
            AppendTube(vertices, uvs, triangles, new[]
            {
                new Vector3(dorsalSign * 0.022f, -0.010f, -0.034f),
                new Vector3(dorsalSign * 0.028f, -0.010f, 0f),
                new Vector3(dorsalSign * 0.022f, -0.010f, 0.030f)
            }, 0.008f, 8);

            return MakeMesh("BattingGloveFingerPads", vertices, uvs, triangles);
        }

        private static Mesh CreateGloveFingerSegment(float dorsalSign)
        {
            return CreateEllipsoidMesh(
                "BattingGloveFingerSegment",
                new Vector3(dorsalSign * 0.0085f, 0.0125f, 0f),
                new Vector3(0.0105f, 0.0125f, 0.0105f),
                8, 12);
        }

        private static Mesh CreateEllipsoidMesh(string name, Vector3 center, Vector3 radii, int rings, int sides)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int ring = 0; ring <= rings; ring++)
            {
                float polar = Mathf.PI * ring / rings;
                for (int side = 0; side <= sides; side++)
                {
                    float azimuth = Mathf.PI * 2f * side / sides;
                    vertices.Add(new Vector3(
                        center.x + radii.x * Mathf.Sin(polar) * Mathf.Cos(azimuth),
                        center.y + radii.y * Mathf.Cos(polar),
                        center.z + radii.z * Mathf.Sin(polar) * Mathf.Sin(azimuth)));
                    uvs.Add(new Vector2(side / (float)sides, ring / (float)rings));
                }
            }
            for (int ring = 0; ring < rings; ring++)
                for (int side = 0; side < sides; side++)
                {
                    int a = ring * (sides + 1) + side;
                    int b = a + 1;
                    int c = a + sides + 1;
                    int d = c + 1;
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                }
            return MakeMesh(name, vertices, uvs, triangles);
        }

        private static void AppendTube(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Vector3[] path, float radius, int sides)
        {
            // Cumulative path length drives u so stripes/banding stay even along the tube.
            float total = 0f;
            for (int i = 1; i < path.Length; i++) total += Vector3.Distance(path[i - 1], path[i]);
            float travelled = 0f;
            int start = vertices.Count;
            for (int i = 0; i < path.Length; i++)
            {
                if (i > 0) travelled += Vector3.Distance(path[i - 1], path[i]);
                float u = total > 0.0001f ? travelled / total : 0f;
                Vector3 tangent = i == 0 ? path[1] - path[0] : i == path.Length - 1 ? path[i] - path[i - 1] : path[i + 1] - path[i - 1];
                tangent.Normalize();
                Vector3 axis = Vector3.Cross(tangent, Vector3.forward);
                if (axis.sqrMagnitude < 0.001f) axis = Vector3.Cross(tangent, Vector3.up);
                axis.Normalize();
                Vector3 binormal = Vector3.Cross(tangent, axis).normalized;
                for (int side = 0; side < sides; side++)
                {
                    float angle = side * Mathf.PI * 2f / sides;
                    vertices.Add(path[i] + radius * (Mathf.Cos(angle) * axis + Mathf.Sin(angle) * binormal));
                    uvs.Add(new Vector2(u, side / (float)sides));
                }
            }
            for (int i = 0; i < path.Length - 1; i++)
                for (int side = 0; side < sides; side++)
                {
                    int a = start + i * sides + side;
                    int b = start + i * sides + (side + 1) % sides;
                    int c = start + (i + 1) * sides + (side + 1) % sides;
                    int d = start + (i + 1) * sides + side;
                    triangles.AddRange(new[] { a, b, c, a, c, d });
                }
        }

        private static Mesh EnsureMesh(string path, Func<Mesh> create)
        {
            Mesh fresh = create();
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                existing.indexFormat = fresh.indexFormat;
                existing.SetVertices(fresh.vertices);
                existing.SetUVs(0, fresh.uv);
                existing.SetNormals(fresh.normals);
                existing.SetTriangles(fresh.triangles, 0, true);
                existing.RecalculateBounds();
                existing.name = Path.GetFileNameWithoutExtension(path);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(fresh);
                return existing;
            }

            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }

        private static Material EnsureMaterial(string filename, Color color, float metallic, float smoothness)
        {
            string path = AssetFolder + "/" + filename;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader) { name = Path.GetFileNameWithoutExtension(filename) };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh MakeMesh(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform GetOrCreateChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void AddPart(Transform parent, string name, Mesh mesh, Material material)
        {
            Transform holder = GetOrCreateChild(parent, name);
            MeshFilter filter = holder.GetComponent<MeshFilter>();
            if (filter == null) filter = holder.gameObject.AddComponent<MeshFilter>();
            MeshRenderer renderer = holder.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = holder.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent)) AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
