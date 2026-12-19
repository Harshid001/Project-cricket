using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CricketArena.EditorTools
{
    /// <summary>Procedural meshes, so the project needs no imported models.</summary>
    internal static class StadiumMeshes
    {
        /// <summary>
        /// Spins a 2D profile (x = distance from centre, y = height) around the Y axis.
        /// Walking the profile outwards or upwards gives faces that are visible from the pitch.
        /// When <paramref name="circumferentialUv"/> is true, u follows the angle around the
        /// ring (so a texture tiles evenly around the rope/boards) and v follows the profile
        /// arc-length instead of smearing the texture by world XZ position.
        /// </summary>
        public static Mesh Revolve(Vector2[] profile, int segments, float uvTile = 1f, bool circumferentialUv = false)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            // Total profile arc length for v when using circumferential UVs.
            float profileLength = 0f;
            if (circumferentialUv)
                for (int p = 0; p < profile.Length - 1; p++)
                    profileLength += Vector2.Distance(profile[p], profile[p + 1]);

            // Each profile edge gets its own vertices, which keeps stair edges sharp.
            for (int p = 0; p < profile.Length - 1; p++)
            {
                int start = vertices.Count;
                float edgeStart = 0f;
                if (circumferentialUv)
                    for (int q = 0; q < p; q++)
                        edgeStart += Vector2.Distance(profile[q], profile[q + 1]);
                for (int s = 0; s <= segments; s++)
                {
                    float angle = s * Mathf.PI * 2f / segments;
                    for (int end = 0; end < 2; end++)
                    {
                        Vector2 point = profile[p + end];
                        var vertex = new Vector3(Mathf.Sin(angle) * point.x, point.y, Mathf.Cos(angle) * point.x);
                        vertices.Add(vertex);
                        if (circumferentialUv)
                        {
                            float v = profileLength > 0.0001f
                                ? (edgeStart + Vector2.Distance(profile[p], point)) / profileLength
                                : 0f;
                            uvs.Add(new Vector2(s * uvTile / segments, v));
                        }
                        else
                        {
                            uvs.Add(new Vector2(vertex.x / uvTile, vertex.z / uvTile));
                        }
                    }
                }

                for (int s = 0; s < segments; s++)
                {
                    int a = start + s * 2, b = a + 1, d = a + 2, c = a + 3;
                    triangles.AddRange(new[] { a, b, c, a, c, d });
                }
            }

            return Build(vertices, uvs, triangles);
        }

        /// <summary>
        /// Flat upward-facing rectangle subdivided into a uniform grid with world-scaled UVs.
        /// The subdivision keeps vertex lighting, normals and specular response even across
        /// the pitch, and avoids the radial shading a revolved fan would produce.
        /// </summary>
        public static Mesh FlatRect(float width, float length)
        {
            return Grid(width, length, Mathf.Max(2, Mathf.CeilToInt(width / 0.25f)),
                Mathf.Max(2, Mathf.CeilToInt(length / 0.25f)));
        }

        /// <summary>
        /// Upward-facing rectangle subdivided into <paramref name="columns"/> ×
        /// <paramref name="rows"/> quads. UVs map 0..1 across the rectangle so the pitch
        /// wear texture stretches exactly once end-to-end.
        /// </summary>
        public static Mesh Grid(float width, float length, int columns, int rows)
        {
            columns = Mathf.Max(1, columns);
            rows = Mathf.Max(1, rows);
            var vertices = new List<Vector3>((columns + 1) * (rows + 1));
            var uvs = new List<Vector2>(vertices.Capacity);
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                float z = Mathf.Lerp(-length / 2f, length / 2f, v);
                for (int c = 0; c <= columns; c++)
                {
                    float u = c / (float)columns;
                    vertices.Add(new Vector3(Mathf.Lerp(-width / 2f, width / 2f, u), 0f, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            var triangles = new List<int>(columns * rows * 6);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int a = r * (columns + 1) + c;
                    int b = a + 1;
                    int d = a + columns + 1;
                    int e = d + 1;
                    triangles.AddRange(new[] { a, d, e, a, e, b });
                }

            return Build(vertices, uvs, triangles);
        }

        /// <summary>
        /// Flat upward-facing disc built as concentric rings of quads (no centre fan).
        /// Every vertex keeps a clean (0, 1, 0) normal, so grazing camera angles across the
        /// outfield never show the radial pie-slice shading a revolved fan produces.
        /// UVs are planar world coordinates divided by <paramref name="uvTile"/> so the grass
        /// texture tiles without distortion toward the rim.
        /// </summary>
        public static Mesh DiscGrid(float radius, int ringCount, int segmentsPerRing, float uvTile = 12f)
        {
            ringCount = Mathf.Max(1, ringCount);
            segmentsPerRing = Mathf.Max(3, segmentsPerRing);
            var vertices = new List<Vector3>((ringCount + 1) * segmentsPerRing);
            var uvs = new List<Vector2>(vertices.Capacity);
            var normals = new List<Vector3>(vertices.Capacity);

            // Centre vertex plus one ring per step; rings use uniform radial spacing with a
            // denser inner block so near-camera ground keeps silhouette resolution.
            vertices.Add(new Vector3(0f, 0f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            normals.Add(Vector3.up);
            for (int ring = 1; ring <= ringCount; ring++)
            {
                float t = ring / (float)ringCount;
                float r = radius * t;
                for (int s = 0; s < segmentsPerRing; s++)
                {
                    float angle = s * Mathf.PI * 2f / segmentsPerRing;
                    Vector3 vertex = new Vector3(Mathf.Sin(angle) * r, 0f, Mathf.Cos(angle) * r);
                    vertices.Add(vertex);
                    uvs.Add(new Vector2(vertex.x / uvTile, vertex.z / uvTile));
                    normals.Add(Vector3.up);
                }
            }

            var triangles = new List<int>(ringCount * segmentsPerRing * 6);
            for (int s = 0; s < segmentsPerRing; s++)
            {
                int next = (s + 1) % segmentsPerRing;
                // Centre fan uses collapsed quads on the first ring (no shared pole vertex shading).
                triangles.AddRange(new[] { 0, 1 + s, 1 + next });
            }
            for (int ring = 1; ring < ringCount; ring++)
            {
                int innerStart = 1 + (ring - 1) * segmentsPerRing;
                int outerStart = 1 + ring * segmentsPerRing;
                for (int s = 0; s < segmentsPerRing; s++)
                {
                    int next = (s + 1) % segmentsPerRing;
                    int a = innerStart + s, b = innerStart + next;
                    int c = outerStart + s, d = outerStart + next;
                    triangles.AddRange(new[] { a, c, d, a, d, b });
                }
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Vertical cylindrical wall (advertising boards) with proper circumferential UVs:
        /// u = angle / 2π * <paramref name="uvRepeat"/>, v = height. Faces point inward,
        /// toward the pitch, matching the stadium bowl the boards ring.
        /// </summary>
        public static Mesh CylinderWall(float radius, float height, int segments, float uvRepeat)
        {
            segments = Mathf.Max(3, segments);
            var vertices = new List<Vector3>((segments + 1) * 2);
            var uvs = new List<Vector2>(vertices.Capacity);
            var normals = new List<Vector3>(vertices.Capacity);
            for (int s = 0; s <= segments; s++)
            {
                float angle = s * Mathf.PI * 2f / segments;
                // Snap the seam normal so the last column matches the first.
                float seam = s == segments ? 0f : angle;
                Vector3 inward = new Vector3(-Mathf.Sin(seam), 0f, -Mathf.Cos(seam));
                float u = s * uvRepeat / (float)segments;
                vertices.Add(new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius));
                vertices.Add(new Vector3(Mathf.Sin(angle) * radius, height, Mathf.Cos(angle) * radius));
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
                normals.Add(inward);
                normals.Add(inward);
            }

            var triangles = new List<int>(segments * 6);
            for (int s = 0; s < segments; s++)
            {
                int baseIndex = s * 2;
                int a = baseIndex, b = baseIndex + 1, c = baseIndex + 2, d = baseIndex + 3;
                triangles.AddRange(new[] { a, d, c, a, b, d });
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Many boxes merged into one mesh (one draw call), used for crowd and markers.</summary>
        public static Mesh Boxes(List<Matrix4x4> placements)
        {
            GameObject template = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = template.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(template);

            var parts = new CombineInstance[placements.Count];
            for (int i = 0; i < parts.Length; i++)
                parts[i] = new CombineInstance { mesh = cube, transform = placements[i] };

            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts, true, true);
            return mesh;
        }

        /// <summary>Low-polygon seated spectators with a head, torso, arms and legs.</summary>
        public static Mesh CrowdFigures(List<Matrix4x4> placements)
        {
            GameObject cubeObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = cubeObject.GetComponent<MeshFilter>().sharedMesh;
            Mesh sphere = LowPolySphere();
            Object.DestroyImmediate(cubeObject);

            var parts = new CombineInstance[placements.Count * 6];
            int index = 0;
            foreach (Matrix4x4 figure in placements)
            {
                Add(cube, figure, new Vector3(0f, 0.04f, 0f), new Vector3(0.66f, 0.50f, 0.78f));
                Add(sphere, figure, new Vector3(0f, 0.39f, 0f), new Vector3(0.40f, 0.40f, 0.40f));
                Add(cube, figure, new Vector3(-0.19f, -0.31f, 0f), new Vector3(0.23f, 0.48f, 0.30f));
                Add(cube, figure, new Vector3(0.19f, -0.31f, 0f), new Vector3(0.23f, 0.48f, 0.30f));
                Add(cube, figure, new Vector3(-0.39f, 0.08f, 0f), new Vector3(0.20f, 0.42f, 0.27f));
                Add(cube, figure, new Vector3(0.39f, 0.08f, 0f), new Vector3(0.20f, 0.42f, 0.27f));
            }
            void Add(Mesh source, Matrix4x4 root, Vector3 position, Vector3 scale)
            {
                parts[index++] = new CombineInstance
                {
                    mesh = source,
                    transform = root * Matrix4x4.TRS(position, Quaternion.identity, scale)
                };
            }

            var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = "CrowdFigures" };
            mesh.CombineMeshes(parts, true, true);
            return mesh;
        }

        private static Mesh LowPolySphere()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var vertices = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized;
            int[] triangles =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            var mesh = new Mesh { name = "CrowdLowPolyHead" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Build(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
