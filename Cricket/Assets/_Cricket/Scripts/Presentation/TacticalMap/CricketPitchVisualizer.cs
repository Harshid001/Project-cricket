using System.Collections.Generic;
using UnityEngine;

namespace CricketGame.Presentation.TacticalMap
{
    /// <summary>
    /// Aligns to the existing striker (Wicket_Striker) and bowler (Wicket_Bowler) wicket
    /// Transforms so all markings match the stadium's exact world position and rotation.
    /// Draws the 22-yard pitch rectangle, bowling/popping/return creases at both ends,
    /// the 30-yard inner fielding circle, and the outer boundary line using LineRenderers.
    /// Uses official dimensions already consistent with CricketStadiumMatchController's
    /// StrikerStumpZ (10.06 m) pitch spacing.
    /// </summary>
    public sealed class CricketPitchVisualizer : MonoBehaviour
    {
        [Header("Existing Wicket References")]
        [SerializeField] private Transform strikerWicket;
        [SerializeField] private Transform nonStrikerWicket;

        [Header("Standard Cricket Dimensions (Meters)")]
        [Tooltip("Official pitch width is 3.05 m (10 ft).")]
        [SerializeField] private float pitchWidth = 3.05f;
        [Tooltip("Popping crease is 1.22 m (4 ft) in front of the stumps.")]
        [SerializeField] private float poppingCreaseOffset = 1.22f;
        [Tooltip("Bowling crease width is 2.64 m (8 ft 8 in).")]
        [SerializeField] private float bowlingCreaseWidth = 2.64f;
        [Tooltip("Popping crease extended width for broadcast clarity.")]
        [SerializeField] private float poppingCreaseWidth = 3.66f;
        [Tooltip("30-yard inner fielding circle radius (27.43 m).")]
        [SerializeField] private float innerCircleRadius = 27.43f;
        [Tooltip("Outer boundary rope radius (typically 60-75 m).")]
        [SerializeField] private float boundaryRadius = 68f;
        [SerializeField] private float lineYOffset = 0.04f;

        [Header("Broadcast Styling")]
        [SerializeField] private Color pitchLineColor = Color.white;
        [SerializeField] private Color innerCircleColor = new Color(1f, 1f, 1f, 0.55f);
        [SerializeField] private Color boundaryColor = new Color(1f, 0.85f, 0.1f, 0.9f);
        [SerializeField] private float creaseLineWidth = 0.12f;
        [SerializeField] private float boundaryLineWidth = 0.45f;

        private readonly List<LineRenderer> lineRenderers = new List<LineRenderer>();
        private Material lineMaterial;
        private bool overlaysVisible = false;

        private void Start()
        {
            RebuildMarkings();
        }

        /// <summary>Runtime wiring for the TacticalMapBootstrapper.</summary>
        public void Initialize(Transform striker, Transform bowlerEnd, float boundary)
        {
            strikerWicket = striker;
            nonStrikerWicket = bowlerEnd;
            boundaryRadius = boundary;
        }

        private void OnDestroy()
        {
            if (lineMaterial != null) Destroy(lineMaterial);
        }

        public void SetOverlayVisible(bool visible)
        {
            overlaysVisible = visible;
            for (int i = 0; i < lineRenderers.Count; i++)
            {
                if (lineRenderers[i] != null) lineRenderers[i].enabled = visible;
            }
        }

        public void SetBoundaryRadius(float radius)
        {
            boundaryRadius = radius;
        }

        public void RebuildMarkings()
        {
            ClearExistingLines();

            if (strikerWicket == null || nonStrikerWicket == null)
            {
                Debug.LogWarning("[CricketPitchVisualizer] Assign both striker and bowler-end wicket Transforms.");
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Unlit/Color");
            if (lineMaterial == null) lineMaterial = new Material(shader);

            Vector3 sPos = strikerWicket.position;
            Vector3 nPos = nonStrikerWicket.position;
            float y = Mathf.Min(sPos.y, nPos.y) + lineYOffset;

            Vector3 pitchAxis = new Vector3(nPos.x - sPos.x, 0f, nPos.z - sPos.z);
            float pitchLength = pitchAxis.magnitude;
            if (pitchLength < 1f) return;

            Vector3 forward = pitchAxis.normalized; // Striker -> Non-striker (bowler end)
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 center = new Vector3((sPos.x + nPos.x) * 0.5f, y, (sPos.z + nPos.z) * 0.5f);

            Vector3 sBase = new Vector3(sPos.x, y, sPos.z);
            Vector3 nBase = new Vector3(nPos.x, y, nPos.z);

            // 1. 22-yard pitch perimeter.
            float halfW = pitchWidth * 0.5f;
            Vector3 p1 = sBase - forward * poppingCreaseOffset - right * halfW;
            Vector3 p2 = sBase - forward * poppingCreaseOffset + right * halfW;
            Vector3 p3 = nBase + forward * poppingCreaseOffset + right * halfW;
            Vector3 p4 = nBase + forward * poppingCreaseOffset - right * halfW;
            CreateLine("PitchOutline", new[] { p1, p2, p3, p4, p1 }, creaseLineWidth, pitchLineColor);

            // 2. Creases at both ends.
            DrawCreaseSet("StrikerEnd", sBase, forward, right);
            DrawCreaseSet("BowlerEnd", nBase, -forward, right);

            // 3. 30-yard inner circle (stadium-shaped oval around the two wickets).
            CreateOvalCircle("InnerCircle30Yd", sBase, nBase, innerCircleRadius, 72, creaseLineWidth * 1.6f, innerCircleColor);

            // 4. Outer boundary rope.
            CreateCircle("BoundaryLine", center, boundaryRadius, 96, boundaryLineWidth, boundaryColor);
        }

        private void DrawCreaseSet(string prefix, Vector3 wicketBase, Vector3 towardCenter, Vector3 right)
        {
            float halfBowl = bowlingCreaseWidth * 0.5f;
            float halfPop = poppingCreaseWidth * 0.5f;

            // Bowling crease (through the stumps).
            CreateLine($"{prefix}_BowlingCrease", new[]
            {
                wicketBase - right * halfBowl,
                wicketBase + right * halfBowl
            }, creaseLineWidth, pitchLineColor);

            // Popping crease (4 ft in front of the stumps).
            Vector3 popCenter = wicketBase + towardCenter * poppingCreaseOffset;
            CreateLine($"{prefix}_PoppingCrease", new[]
            {
                popCenter - right * halfPop,
                popCenter + right * halfPop
            }, creaseLineWidth, pitchLineColor);

            // Return creases (perpendicular, behind the popping crease).
            Vector3 backOffset = -towardCenter * 1.22f;
            CreateLine($"{prefix}_ReturnCreaseL", new[]
            {
                popCenter - right * halfBowl,
                wicketBase + backOffset - right * halfBowl
            }, creaseLineWidth, pitchLineColor);

            CreateLine($"{prefix}_ReturnCreaseR", new[]
            {
                popCenter + right * halfBowl,
                wicketBase + backOffset + right * halfBowl
            }, creaseLineWidth, pitchLineColor);
        }

        private void CreateCircle(string objName, Vector3 center, float radius, int segments, float width, Color color)
        {
            Vector3[] pts = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                pts[i] = new Vector3(center.x + Mathf.Cos(angle) * radius, center.y, center.z + Mathf.Sin(angle) * radius);
            }
            CreateLine(objName, pts, width, color);
        }

        private void CreateOvalCircle(string objName, Vector3 endA, Vector3 endB, float radius, int segments, float width, Color color)
        {
            Vector3 axis = (endB - endA).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, axis).normalized;
            int halfSeg = segments / 2;
            var pts = new List<Vector3>(segments + 2);

            // Semicircle around endB.
            for (int i = 0; i <= halfSeg; i++)
            {
                float a = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / (float)halfSeg);
                pts.Add(endB + (axis * Mathf.Cos(a) + right * Mathf.Sin(a)) * radius);
            }
            // Semicircle around endA.
            for (int i = 0; i <= halfSeg; i++)
            {
                float a = Mathf.Lerp(Mathf.PI * 0.5f, Mathf.PI * 1.5f, i / (float)halfSeg);
                pts.Add(endA + (axis * Mathf.Cos(a) + right * Mathf.Sin(a)) * radius);
            }
            pts.Add(pts[0]);

            CreateLine(objName, pts.ToArray(), width, color);
        }

        private void CreateLine(string objName, Vector3[] points, float width, Color color)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = points.Length;
            lr.SetPositions(points);
            lr.startWidth = width;
            lr.endWidth = width;
            lr.material = lineMaterial;
            lr.startColor = color;
            lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = overlaysVisible;
            lineRenderers.Add(lr);
        }

        private void ClearExistingLines()
        {
            for (int i = lineRenderers.Count - 1; i >= 0; i--)
            {
                if (lineRenderers[i] != null) Destroy(lineRenderers[i].gameObject);
            }
            lineRenderers.Clear();
        }
    }
}
