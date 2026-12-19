using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CricketGame.Presentation.TacticalMap
{
    public enum CricketPlayerRole
    {
        Striker,
        NonStriker,
        Bowler,
        Wicketkeeper,
        Fielder
    }

    [Serializable]
    public class TrackedPlayerEntry
    {
        public string playerName;
        public CricketPlayerRole role;
        public Transform playerTransform;
    }

    /// <summary>
    /// Tracks existing player Transforms (striker, non-striker, bowler, wicketkeeper, fielders)
    /// in LateUpdate and renders lightweight, distance-scaled 3D ground discs with billboarded
    /// world-space text labels that stay readable zoomed out. Uses ugui Text (no TMP) so it
    /// works in this project without the TextMeshPro package.
    /// </summary>
    public sealed class PlayerPositionTracker : MonoBehaviour
    {
        [Header("Camera Reference")]
        [SerializeField] private TacticalCameraController tacticalCamera;

        [Header("Existing Players in Scene")]
        [SerializeField] private List<TrackedPlayerEntry> players = new List<TrackedPlayerEntry>();

        [Header("Marker Sizing & Visuals")]
        [SerializeField] private float groundYOffset = 0.08f;
        [SerializeField] private float baseMarkerRadius = 1.15f;
        [SerializeField] private float distanceScaleFactor = 0.018f;
        [SerializeField] private float labelHeightOffset = 2.6f;
        [SerializeField] private bool showLabels = true;

        [Header("Role Colors")]
        [SerializeField] private Color strikerColor = new Color(0.1f, 0.85f, 1f, 1f);
        [SerializeField] private Color nonStrikerColor = new Color(0.35f, 0.65f, 1f, 1f);
        [SerializeField] private Color bowlerColor = new Color(1f, 0.45f, 0.1f, 1f);
        [SerializeField] private Color wicketkeeperColor = new Color(1f, 0.85f, 0.15f, 1f);
        [SerializeField] private Color fielderColor = new Color(0.2f, 0.95f, 0.45f, 1f);

        private sealed class PlayerMarkerRuntime
        {
            public TrackedPlayerEntry entry;
            public GameObject root;
            public Transform discTransform;
            public Text label;
        }

        private readonly List<PlayerMarkerRuntime> activeMarkers = new List<PlayerMarkerRuntime>();
        private readonly Dictionary<CricketPlayerRole, Material> roleMaterials = new Dictionary<CricketPlayerRole, Material>();
        private static Font labelFont;
        private bool markersVisible = false;

        private void Awake()
        {
            InitializeMaterials();
            BuildAllMarkers();
        }

        private void OnDestroy()
        {
            foreach (var kvp in roleMaterials)
            {
                if (kvp.Value != null) Destroy(kvp.Value);
            }
        }

        private void LateUpdate()
        {
            if (!markersVisible) return;

            Camera cam = tacticalCamera != null ? tacticalCamera.TacticalCamera : Camera.main;
            float camDist = tacticalCamera != null ? tacticalCamera.CurrentDistance : 60f;
            float markerScale = baseMarkerRadius + camDist * distanceScaleFactor;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

            for (int i = 0; i < activeMarkers.Count; i++)
            {
                var m = activeMarkers[i];
                if (m.entry.playerTransform == null)
                {
                    if (m.root.activeSelf) m.root.SetActive(false);
                    continue;
                }

                if (!m.root.activeSelf) m.root.SetActive(true);

                Vector3 p = m.entry.playerTransform.position;
                m.root.transform.position = new Vector3(p.x, p.y + groundYOffset, p.z);
                m.discTransform.localScale = new Vector3(markerScale, 0.04f, markerScale);

                if (m.label != null)
                {
                    bool labelActive = showLabels;
                    if (m.label.gameObject.activeSelf != labelActive)
                        m.label.gameObject.SetActive(labelActive);
                    if (labelActive)
                    {
                        m.label.transform.localPosition = new Vector3(0f, labelHeightOffset + camDist * 0.015f, 0f);
                        m.label.transform.rotation = camRot;
                        // Distance-scaled world-space text: keeps constant screen size as camera zooms.
                        float fontSize = Mathf.Clamp(4.5f + camDist * 0.075f, 5f, 16f);
                        m.label.transform.localScale = Vector3.one * (fontSize / 10f);
                    }
                }
            }
        }

        public void RegisterPlayer(string playerName, CricketPlayerRole role, Transform playerTransform)
        {
            if (playerTransform == null) return;

            // Re-registering the same Transform updates its entry instead of duplicating.
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].playerTransform == playerTransform)
                {
                    players[i].playerName = playerName;
                    players[i].role = role;
                    var marker = activeMarkers.Find(m => m.entry == players[i]);
                    if (marker != null && marker.label != null)
                        marker.label.text = LabelFor(playerName, role);
                    return;
                }
            }

            var entry = new TrackedPlayerEntry
            {
                playerName = playerName,
                role = role,
                playerTransform = playerTransform
            };
            players.Add(entry);
            CreateMarkerForEntry(entry);
        }

        public void UnregisterPlayer(Transform playerTransform)
        {
            for (int i = activeMarkers.Count - 1; i >= 0; i--)
            {
                if (activeMarkers[i].entry.playerTransform == playerTransform)
                {
                    Destroy(activeMarkers[i].root);
                    activeMarkers.RemoveAt(i);
                }
            }
            players.RemoveAll(p => p.playerTransform == playerTransform);
        }

        public void ClearPlayers()
        {
            for (int i = activeMarkers.Count - 1; i >= 0; i--)
                Destroy(activeMarkers[i].root);
            activeMarkers.Clear();
            players.Clear();
        }

        public void SetMarkersVisible(bool visible)
        {
            markersVisible = visible;
            for (int i = 0; i < activeMarkers.Count; i++)
            {
                if (activeMarkers[i].root != null)
                    activeMarkers[i].root.SetActive(visible && activeMarkers[i].entry.playerTransform != null);
            }
        }

        public void SetLabelsVisible(bool visible) => showLabels = visible;

        /// <summary>Runtime wiring for the TacticalMapBootstrapper.</summary>
        public void Initialize(TacticalCameraController camera)
        {
            tacticalCamera = camera;
        }

        private void BuildAllMarkers()
        {
            foreach (var entry in players)
                CreateMarkerForEntry(entry);
        }

        private void CreateMarkerForEntry(TrackedPlayerEntry entry)
        {
            GameObject root = new GameObject($"Marker_{entry.role}_{entry.playerName}");
            root.transform.SetParent(transform, false);

            // Ground tactical disc.
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "RoleDisc";
            disc.transform.SetParent(root.transform, false);
            Destroy(disc.GetComponent<Collider>());

            var rend = disc.GetComponent<Renderer>();
            rend.sharedMaterial = roleMaterials[entry.role];
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            // World-space label (legacy Text rendered in world space).
            GameObject labelObj = new GameObject("RoleLabel");
            labelObj.transform.SetParent(root.transform, false);
            var label = labelObj.AddComponent<Text>();
            label.text = LabelFor(entry.playerName, entry.role);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.font = GetLabelFont();
            label.fontSize = 10;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;

            // Outline effect for readability against turf.
            var outline = labelObj.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            activeMarkers.Add(new PlayerMarkerRuntime
            {
                entry = entry,
                root = root,
                discTransform = disc.transform,
                label = label
            });

            // Respect current visibility so markers registered before the first
            // SetMarkersVisible call don't flash in gameplay view.
            root.SetActive(markersVisible);
        }

        private static string LabelFor(string playerName, CricketPlayerRole role)
        {
            if (!string.IsNullOrEmpty(playerName))
                return playerName;
            return GetShortRoleTag(role);
        }

        private static string GetShortRoleTag(CricketPlayerRole role) => role switch
        {
            CricketPlayerRole.Striker => "BAT",
            CricketPlayerRole.NonStriker => "NS",
            CricketPlayerRole.Bowler => "BWL",
            CricketPlayerRole.Wicketkeeper => "WK",
            _ => "FLD"
        };

        private static Font GetLabelFont()
        {
            if (labelFont != null) return labelFont;
            try
            {
                labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch
            {
                // Fall through to Arial below.
            }
            if (labelFont == null)
            {
                try
                {
                    labelFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch
                {
                    labelFont = null;
                }
            }
            return labelFont;
        }

        private void InitializeMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Unlit/Color");

            roleMaterials[CricketPlayerRole.Striker] = new Material(shader) { color = strikerColor };
            roleMaterials[CricketPlayerRole.NonStriker] = new Material(shader) { color = nonStrikerColor };
            roleMaterials[CricketPlayerRole.Bowler] = new Material(shader) { color = bowlerColor };
            roleMaterials[CricketPlayerRole.Wicketkeeper] = new Material(shader) { color = wicketkeeperColor };
            roleMaterials[CricketPlayerRole.Fielder] = new Material(shader) { color = fielderColor };
        }
    }
}
