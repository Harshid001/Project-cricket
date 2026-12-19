using System.Collections.Generic;
using System.IO;
using CricketArena.Stadium;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using D = CricketArena.Core.CricketDimensions;

namespace CricketArena.EditorTools
{
    /// <summary>Menu: Tools > Cricket Arena > Build Stadium Scene.</summary>
    public static class StadiumBuilder
    {
        private const string Root = "Assets/CricketArena";
        private const string Generated = Root + "/Generated";
        private const string ScenePath = Root + "/Scenes/Stadium.unity";

        private const int Segments = 96;
        private const float GroundRadius = 110f;
        private const float BoardRadius = 71.2f;
        private const float StandRadius = 76f;
        private const float StandBaseHeight = 2f;
        private const float RowDepth = 1f;
        private const float RowRise = 0.6f;
        private const int Rows = 12;

        [MenuItem("Tools/Cricket Arena/Build Stadium Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Notify("Stop Play mode, then build.");
                return;
            }
            if (StadiumMaterials.FindLitShader() == null)
            {
                Notify("No usable shader found. Use a URP (Universal 3D) or Built-in pipeline project.");
                return;
            }
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Cricket Arena",
                    "Stadium.unity already exists. Rebuilding replaces your edits to that scene.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Directory.CreateDirectory(Generated);
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var materials = new StadiumMaterials(Generated);
            Transform stadium = new GameObject("Stadium").transform;

            BuildGround(stadium, materials);
            BuildPitch(stadium, materials);
            BuildCreases(stadium, materials);
            Transform strikerWicket = BuildWicket(stadium, materials, "Wicket_Striker", D.HalfPitchLength);
            Transform bowlerWicket = BuildWicket(stadium, materials, "Wicket_Bowler", -D.HalfPitchLength);
            BuildBoundary(stadium, materials);
            BuildInnerCircle(stadium, materials);
            BuildStands(stadium, materials);
            BuildSightscreens(stadium, materials);
            Light[] floodlights = BuildFloodlights(stadium, materials);
            BuildAnchors(stadium, strikerWicket, bowlerWicket);
            Camera camera = BuildCamera();
            BuildLighting(stadium, floodlights, camera);
            CricketArenaVisualUpgrade.PrepareGeneratedAssets();
            CricketArenaVisualUpgrade.ApplyToScene(scene);

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Cricket Arena: stadium built and saved to " + ScenePath);
        }

        private static void BuildGround(Transform stadium, StadiumMaterials m)
        {
            // Concentric rings instead of a revolved pie fan: no centre-pole shading,
            // no radial specular curves across the outfield at grazing angles.
            AddMesh(stadium, "Grass", StadiumMeshes.DiscGrid(GroundRadius, 56, Segments, 12f), m.Grass);

            var ground = new GameObject("GroundCollider").AddComponent<BoxCollider>();
            ground.transform.SetParent(stadium, false);
            ground.center = new Vector3(0f, -0.5f, 0f);
            ground.size = new Vector3(GroundRadius * 2f, 1f, GroundRadius * 2f);
            ground.sharedMaterial = LoadSurfaceMaterial("OutfieldGrass");
        }

        private static void BuildPitch(Transform stadium, StadiumMaterials m)
        {
            float length = D.PitchLength + 2f * D.ReturnCreaseBehind;
            GameObject pitch = AddMesh(stadium, "Pitch", StadiumMeshes.FlatRect(D.PitchWidth, length), m.Pitch);
            pitch.transform.localPosition = new Vector3(0f, 0.01f, 0f);

            // Separate collider so ball physics can tell a pitch bounce from an outfield bounce.
            var surface = pitch.AddComponent<BoxCollider>();
            surface.center = new Vector3(0f, -0.05f, 0f);
            surface.size = new Vector3(D.PitchWidth, 0.1f, length);
            surface.sharedMaterial = LoadSurfaceMaterial("PitchBounce");
        }

        private static PhysicsMaterial LoadSurfaceMaterial(string name)
        {
            string guid = name == "PitchBounce"
                ? "710f1bbfaf7f98b4189f653e1ac38819"
                : "a3c8d9e2f4b174508c2e6b7d93f0a511";
            string path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        }

        private static void BuildCreases(Transform stadium, StadiumMaterials m)
        {
            Transform parent = Group(stadium, "Creases");
            foreach (float end in new[] { 1f, -1f })
            {
                float stumps = end * D.HalfPitchLength;
                float popping = stumps - end * D.PoppingCreaseOffset;
                float returnLength = D.PoppingCreaseOffset + D.ReturnCreaseBehind;
                float returnCentre = popping + end * returnLength / 2f;

                Line(parent, m, "BowlingCrease", 0f, stumps, D.BowlingCreaseLength, D.CreaseLineWidth);
                Line(parent, m, "PoppingCrease", 0f, popping, D.PoppingCreaseHalfLength * 2f, D.CreaseLineWidth);

                foreach (float side in new[] { -1f, 1f })
                {
                    Line(parent, m, "ReturnCrease", side * D.ReturnCreaseOffset, returnCentre,
                        D.CreaseLineWidth, returnLength);
                    Line(parent, m, "WideGuide", side * D.WideGuideOffset, (popping + stumps) / 2f,
                        D.CreaseLineWidth, D.PoppingCreaseOffset);
                }
            }
        }

        private static Transform BuildWicket(Transform stadium, StadiumMaterials m, string name, float z)
        {
            Transform wicket = Group(stadium, name);
            wicket.localPosition = new Vector3(0f, 0f, z);
            float spacing = (D.WicketWidth - D.StumpDiameter) / 2f;

            for (int i = -1; i <= 1; i++)
            {
                AddPrimitive(wicket, "Stump", PrimitiveType.Cylinder,
                    new Vector3(i * spacing, D.StumpHeight / 2f, 0f),
                    new Vector3(D.StumpDiameter, D.StumpHeight / 2f, D.StumpDiameter), m.Wood, true);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                GameObject bail = AddPrimitive(wicket, "Bail", PrimitiveType.Cylinder,
                    new Vector3(side * spacing / 2f, D.StumpHeight + 0.008f, 0f),
                    new Vector3(0.016f, spacing / 2f, 0.016f), m.Wood);
                bail.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            return wicket;
        }

        private static void BuildBoundary(Transform stadium, StadiumMaterials m)
        {
            const float thickness = 0.12f;
            var rope = new Vector2[9];
            for (int i = 0; i < rope.Length; i++)
            {
                float angle = -i * Mathf.PI * 2f / 8f;
                rope[i] = new Vector2(D.BoundaryRadius + thickness * Mathf.Cos(angle),
                    thickness + thickness * Mathf.Sin(angle));
            }
            // Circumferential UVs so the rope padding texture stripes evenly around the ring
            // (the default world-XZ planar UVs would smear it).
            AddMesh(stadium, "BoundaryRope", StadiumMeshes.Revolve(rope, Segments, 60f, true), m.Rope);

            // Sponsor banner panels wrap the boards; the wall's circumferential UVs tile
            // the texture 48 times around the ring instead of smearing one flat colour.
            AddMesh(stadium, "AdvertisingBoards",
                StadiumMeshes.CylinderWall(BoardRadius + 0.1f, 0.9f, Segments, 48f), m.Boards);
        }

        // Two semicircles centred on each set of stumps, joined by straight lines.
        private static void BuildInnerCircle(Transform stadium, StadiumMaterials m)
        {
            var dots = new List<Matrix4x4>();
            var size = new Vector3(0.3f, 0.004f, 0.3f);
            // 0.013f centre keeps dot bottoms 1mm clear of the pitch top (0.01) — no Z-fighting.
            foreach (float end in new[] { 1f, -1f })
            {
                for (int degrees = -90; degrees <= 90; degrees += 6)
                {
                    float angle = degrees * Mathf.PI / 180f;
                    var position = new Vector3(D.InnerCircleRadius * Mathf.Sin(angle), 0.013f,
                        end * (D.HalfPitchLength + D.InnerCircleRadius * Mathf.Cos(angle)));
                    dots.Add(Matrix4x4.TRS(position, Quaternion.identity, size));
                }
            }
            for (int i = 1; i < 6; i++)
            {
                float z = Mathf.Lerp(-D.HalfPitchLength, D.HalfPitchLength, i / 6f);
                foreach (float side in new[] { -1f, 1f })
                {
                    var position = new Vector3(side * D.InnerCircleRadius, 0.013f, z);
                    dots.Add(Matrix4x4.TRS(position, Quaternion.identity, size));
                }
            }
            AddMesh(stadium, "InnerCircle", StadiumMeshes.Boxes(dots), m.Paint);
        }

        private static void BuildStands(Transform stadium, StadiumMaterials m)
        {
            // Treads and risers are separate revolves so each gets its own concrete shade —
            // the darker risers fake ambient occlusion between seating rows.
            var treads = new List<Vector2> { new Vector2(StandRadius, 0f), new Vector2(StandRadius, StandBaseHeight) };
            var risers = new List<Vector2>();
            float radius = StandRadius, height = StandBaseHeight;
            for (int row = 0; row < Rows; row++)
            {
                radius += RowDepth;
                treads.Add(new Vector2(radius, height));    // horizontal tread
                height += RowRise;
                risers.Add(new Vector2(radius, height - RowRise));
                risers.Add(new Vector2(radius, height));    // vertical riser
            }
            treads.Add(new Vector2(radius, height));
            AddMesh(stadium, "StandTreads", StadiumMeshes.Revolve(treads.ToArray(), Segments), m.Concrete);
            AddMesh(stadium, "StandRisers", StadiumMeshes.Revolve(risers.ToArray(), Segments), m.ConcreteShade);

            // Rear wall and roof edge stay in the base concrete tone.
            var back = new List<Vector2>
            {
                new Vector2(radius, height),
                new Vector2(radius, height + 2f),
                new Vector2(radius + 0.5f, height + 2f),
                new Vector2(radius + 0.5f, 0f)
            };
            AddMesh(stadium, "StandBack", StadiumMeshes.Revolve(back.ToArray(), Segments), m.Concrete);

            var random = new System.Random(3);
            var crowd = new List<Matrix4x4>[m.Crowd.Length];
            for (int i = 0; i < crowd.Length; i++) crowd[i] = new List<Matrix4x4>();

            for (int row = 0; row < Rows; row++)
            {
                float seatRadius = StandRadius + (row + 0.6f) * RowDepth;
                float seatHeight = StandBaseHeight + row * RowRise + 0.4f;
                int seats = Mathf.FloorToInt(2f * Mathf.PI * seatRadius);   // one per metre
                for (int seat = 0; seat < seats; seat++)
                {
                    if (random.NextDouble() > 0.65) continue;               // some empty seats
                    float degrees = seat * 360f / seats;
                    Quaternion around = Quaternion.Euler(0f, degrees, 0f);
                    // Per-seat jitter so the crowd reads as people, not stamped mannequins.
                    Vector3 position = around * new Vector3(
                        (float)random.NextDouble() * 0.3f - 0.15f, 0f, seatRadius)
                        + Vector3.up * (seatHeight + (float)random.NextDouble() * 0.06f);
                    float scaleJitter = 0.85f + (float)random.NextDouble() * 0.3f;
                    crowd[random.Next(crowd.Length)].Add(
                        Matrix4x4.TRS(position, around,
                            new Vector3(0.45f * scaleJitter, 0.8f * scaleJitter, 0.3f * scaleJitter)));
                }
            }

            Transform parent = Group(stadium, "Crowd");
            for (int i = 0; i < crowd.Length; i++)
                AddMesh(parent, "Crowd_" + i, StadiumMeshes.Boxes(crowd[i]), m.Crowd[i]);
        }

        private static void BuildSightscreens(Transform stadium, StadiumMaterials m)
        {
            foreach (float end in new[] { 1f, -1f })
            {
                AddPrimitive(stadium, "Sightscreen", PrimitiveType.Cube,
                    new Vector3(0f, 3f, end * 73.5f), new Vector3(14f, 6f, 0.4f), m.Sightscreen);

                // Support frame: legs and a top rail so the screen reads as built, not floating.
                foreach (float side in new[] { -6.4f, 6.4f })
                {
                    AddPrimitive(stadium, "SightscreenLeg", PrimitiveType.Cube,
                        new Vector3(side, 1.5f, end * 73.5f), new Vector3(0.5f, 3f, 0.7f), m.Metal);
                }
                AddPrimitive(stadium, "SightscreenRail", PrimitiveType.Cube,
                    new Vector3(0f, 6.25f, end * 73.5f), new Vector3(13.9f, 0.5f, 0.7f), m.Metal);
            }
        }

        private static Light[] BuildFloodlights(Transform stadium, StadiumMaterials m)
        {
            Transform parent = Group(stadium, "Floodlights");
            var lights = new Light[4];
            for (int i = 0; i < lights.Length; i++)
            {
                Vector3 foot = Quaternion.Euler(0f, 45f + i * 90f, 0f) * new Vector3(0f, 0f, 95f);
                Vector3 head = foot + Vector3.up * 37f;
                Quaternion aim = Quaternion.LookRotation(-head);

                AddPrimitive(parent, "Pole", PrimitiveType.Cylinder,
                    foot + Vector3.up * 18f, new Vector3(1f, 18f, 1f), m.Metal);
                GameObject bank = AddPrimitive(parent, "LampBank", PrimitiveType.Cube,
                    head, new Vector3(9f, 4f, 0.6f), m.Lamp);
                bank.transform.localRotation = aim;

                var lamp = new GameObject("Floodlight").AddComponent<Light>();
                lamp.transform.SetParent(parent, false);
                lamp.transform.localPosition = head + aim * Vector3.forward;
                lamp.transform.localRotation = aim;
                lamp.type = LightType.Spot;
                lamp.spotAngle = 75f;
                lamp.range = 220f;
                lights[i] = lamp;
            }
            return lights;
        }

        private static void BuildAnchors(Transform stadium, Transform strikerWicket, Transform bowlerWicket)
        {
            var anchors = stadium.gameObject.AddComponent<PitchAnchors>();
            Transform parent = Group(stadium, "Anchors");
            float crease = D.HalfPitchLength - D.PoppingCreaseOffset;

            anchors.strikerStumps = strikerWicket;
            anchors.bowlerStumps = bowlerWicket;
            anchors.batterStance = Anchor(parent, "BatterStance", new Vector3(0.25f, 0f, crease));
            anchors.bowlerRunUpStart = Anchor(parent, "BowlerRunUpStart", new Vector3(-0.8f, 0f, -25f));
            anchors.ballReleasePoint = Anchor(parent, "BallReleasePoint", new Vector3(-0.4f, 2.1f, -crease));
        }

        // Behind the bowler's arm: screen-left is the off side for a right-hander.
        private static Camera BuildCamera()
        {
            var holder = new GameObject("Main Camera");
            holder.tag = "MainCamera";
            var camera = holder.AddComponent<Camera>();
            holder.AddComponent<AudioListener>();
            camera.fieldOfView = 25f;
            camera.farClipPlane = 500f;
            camera.transform.position = new Vector3(0f, 8f, -42f);
            camera.transform.LookAt(new Vector3(0f, 0.5f, 6f));
            return camera;
        }

        private static void BuildLighting(Transform stadium, Light[] floodlights, Camera camera)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // The two pipelines measure spotlight brightness on very different scales.
            float lampIntensity = GraphicsSettings.currentRenderPipeline != null ? 6000f : 4.5f;
            stadium.gameObject.AddComponent<StadiumLighting>().Configure(sun, floodlights, camera, lampIntensity);
        }

        private static void Line(Transform parent, StadiumMaterials m, string name,
            float x, float z, float width, float length)
        {
            // Bottom face sits 1mm above the pitch surface (y=0.01) so the coplanar faces
            // cannot Z-fight; the cube is still only 4mm tall and reads as painted line.
            AddPrimitive(parent, name, PrimitiveType.Cube,
                new Vector3(x, 0.013f, z), new Vector3(width, 0.004f, length), m.Paint);
        }

        private static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static Transform Anchor(Transform parent, string name, Vector3 position)
        {
            Transform anchor = Group(parent, name);
            anchor.localPosition = position;
            return anchor;
        }

        private static GameObject AddMesh(Transform parent, string name, Mesh mesh, Material material)
        {
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, Generated + "/" + name + ".asset");

            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            holder.AddComponent<MeshRenderer>().sharedMaterial = material;
            return holder;
        }

        private static GameObject AddPrimitive(Transform parent, string name, PrimitiveType type,
            Vector3 position, Vector3 scale, Material material, bool keepCollider = false)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            item.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!keepCollider) Object.DestroyImmediate(item.GetComponent<Collider>());
            return item;
        }

        private static void Notify(string message)
        {
            EditorUtility.DisplayDialog("Cricket Arena", message, "OK");
        }
    }
}
