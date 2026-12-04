using System;
using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Exploration
{
    /// <summary>
    /// Interactive Valley Map ([M]) with procedural topographic relief baked directly
    /// from WorldTopology, live Player / Horse / Boat markers, all 11 valley regions,
    /// dynamic flood/hazard route status, click-to-set Waypoint, and active 3D Waypoint Beacon.
    /// </summary>
    public sealed class WorldMapOverlayController : MonoBehaviour
    {
        public static WorldMapOverlayController Instance { get; private set; }

        private const float MapExtentHalf = 220f; // Displays [-220, +220] core valley nicely
        private const int TexRes = 512;

        private Texture2D _mapTexture;
        private Texture2D _pixelTex;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallBadgeStyle;
        private GUIStyle _compassStyle;

        private PlayerCharacterController _player;
        private HorseController _horse;
        private BoatController[] _boats;

        private GameObject _waypointBeaconGo;
        public bool HasWaypoint { get; private set; }
        public Vector2 WaypointXZ { get; private set; }
        public string WaypointLabel { get; private set; } = string.Empty;
        public string RouteAdvisory { get; private set; } = string.Empty;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_mapTexture != null) Destroy(_mapTexture);
            if (_pixelTex != null) Destroy(_pixelTex);
        }

        public static WorldMapOverlayController EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("WorldMapOverlayController");
            return go.AddComponent<WorldMapOverlayController>();
        }

        private void Start()
        {
            CacheActors();
            BakeTopographicMapTexture();
            CreateWaypointBeacon();
        }

        private void CacheActors()
        {
            if (_player == null) _player = FindFirstObjectByType<PlayerCharacterController>();
            if (_horse == null) _horse = FindFirstObjectByType<HorseController>();
            if (_boats == null || _boats.Length == 0) _boats = FindObjectsByType<BoatController>(FindObjectsSortMode.None);
        }

        private void CreateWaypointBeacon()
        {
            if (_waypointBeaconGo != null) return;
            _waypointBeaconGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _waypointBeaconGo.name = "WorldMapWaypointBeacon";
            Destroy(_waypointBeaconGo.GetComponent<Collider>());
            _waypointBeaconGo.transform.localScale = new Vector3(0.42f, 24f, 0.42f);
            var mr = _waypointBeaconGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                var mat = new Material(sh);
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = 3100;
                var col = new Color(0.95f, 0.72f, 0.18f, 0.48f);
                mat.SetColor("_BaseColor", col);
                mat.SetColor("_Color", col);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _waypointBeaconGo.SetActive(false);
        }

        public void SetWaypoint(Vector2 xz, string label = "Custom Pin")
        {
            HasWaypoint = true;
            WaypointXZ = new Vector2(Mathf.Clamp(xz.x, -MapExtentHalf, MapExtentHalf), Mathf.Clamp(xz.y, -MapExtentHalf, MapExtentHalf));
            WaypointLabel = string.IsNullOrEmpty(label) ? "Waypoint" : label;

            if (_waypointBeaconGo == null) CreateWaypointBeacon();
            float groundY = WorldTopology.SampleHeight(WaypointXZ.x, WaypointXZ.y);
            _waypointBeaconGo.transform.position = new Vector3(WaypointXZ.x, groundY + 24f, WaypointXZ.y);
            _waypointBeaconGo.SetActive(true);
            RefreshRouteAdvisory();
        }

        public void ClearWaypoint()
        {
            HasWaypoint = false;
            WaypointLabel = string.Empty;
            RouteAdvisory = string.Empty;
            if (_waypointBeaconGo != null) _waypointBeaconGo.SetActive(false);
        }

        private void RefreshRouteAdvisory()
        {
            var hub = WorldEngineHub.Instance;
            bool lowRoadFlooded = hub?.Core != null && hub.Core.RoadFloodDepthMeters > 0.08f;
            bool bridgeDown = hub?.Core != null && hub.Core.RockfallsTriggered > 0 && Mathf.Abs(WaypointXZ.y - 22f) < 40f;

            if (lowRoadFlooded && WaypointXZ.x < -10f && WaypointXZ.y < 10f)
                RouteAdvisory = "DETOUR: Low Road Flooded — Use South Timber Bridge Bypass (Dry)";
            else if (bridgeDown)
                RouteAdvisory = "CAUTION: North Rockfall Near Pass — Check Bridge Crossing";
            else
                RouteAdvisory = "Route Clear";
        }

        private void Update()
        {
            if (HasWaypoint)
            {
                RefreshRouteAdvisory();
                if (_waypointBeaconGo != null && _player != null)
                {
                    float d = Vector2.Distance(new Vector2(_player.transform.position.x, _player.transform.position.z), WaypointXZ);
                    if (d < 4.5f)
                        ClearWaypoint();
                }
            }
        }

        private void BakeTopographicMapTexture()
        {
            _mapTexture = new Texture2D(TexRes, TexRes, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            _pixelTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _pixelTex.SetPixel(0, 0, Color.white);
            _pixelTex.Apply();

            Color[] cols = new Color[TexRes * TexRes];
            for (int y = 0; y < TexRes; y++)
            {
                float nz = y / (float)(TexRes - 1);
                float wz = Mathf.Lerp(-MapExtentHalf, MapExtentHalf, nz);
                for (int x = 0; x < TexRes; x++)
                {
                    float nx = x / (float)(TexRes - 1);
                    float wx = Mathf.Lerp(-MapExtentHalf, MapExtentHalf, nx);

                    float h = WorldTopology.SampleHeight(wx, wz);
                    float hDx = WorldTopology.SampleHeight(wx + 2.5f, wz) - h;
                    float hDz = WorldTopology.SampleHeight(wx, wz + 2.5f) - h;
                    float shade = Mathf.Clamp(0.88f - (hDx * 0.14f + hDz * 0.14f), 0.48f, 1.18f);

                    Color c;
                    if (WorldTopology.IsInRiverOrLakeWater(wx, wz, out _))
                    {
                        c = new Color(0.18f, 0.42f, 0.56f, 1f);
                    }
                    else
                    {
                        float roadDist = WorldTopology.GetRoadDistance(wx, wz);
                        if (roadDist < 3.4f)
                            c = new Color(0.62f, 0.50f, 0.34f, 1f);
                        else if (h > 42f)
                            c = new Color(0.46f, 0.44f, 0.42f, 1f);
                        else if (h > 24f)
                            c = new Color(0.32f, 0.40f, 0.25f, 1f);
                        else
                            c = new Color(0.24f, 0.36f, 0.20f, 1f);

                        // Subtle 5m topographic contour lines
                        float mod = Mathf.Repeat(h, 5.0f);
                        if (mod < 0.24f) shade *= 0.86f;
                    }

                    c.r = Mathf.Clamp01(c.r * shade);
                    c.g = Mathf.Clamp01(c.g * shade);
                    c.b = Mathf.Clamp01(c.b * shade);
                    cols[y * TexRes + x] = c;
                }
            }
            _mapTexture.SetPixels(cols);
            _mapTexture.Apply();
        }

        private void EnsureStyles()
        {
            if (_headerStyle != null) return;
            _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _headerStyle.normal.textColor = new Color(0.95f, 0.89f, 0.72f);

            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
            _labelStyle.normal.textColor = new Color(0.96f, 0.94f, 0.88f);

            _smallBadgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            _smallBadgeStyle.normal.textColor = Color.white;

            _compassStyle = new GUIStyle(GUI.skin.box) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _compassStyle.normal.textColor = new Color(0.98f, 0.86f, 0.48f);
        }

        private static Vector2 WorldToMapRect(Vector2 worldXZ, Rect mapRect)
        {
            float nx = Mathf.InverseLerp(-MapExtentHalf, MapExtentHalf, worldXZ.x);
            float ny = Mathf.InverseLerp(-MapExtentHalf, MapExtentHalf, worldXZ.y);
            return new Vector2(mapRect.x + nx * mapRect.width, mapRect.y + (1f - ny) * mapRect.height);
        }

        private static Vector2 MapRectToWorld(Vector2 guiPos, Rect mapRect)
        {
            float nx = Mathf.Clamp01((guiPos.x - mapRect.x) / mapRect.width);
            float ny = Mathf.Clamp01(1f - ((guiPos.y - mapRect.y) / mapRect.height));
            return new Vector2(Mathf.Lerp(-MapExtentHalf, MapExtentHalf, nx), Mathf.Lerp(-MapExtentHalf, MapExtentHalf, ny));
        }

        private void DrawLine(Vector2 a, Vector2 b, float width, Color col)
        {
            if (_pixelTex == null) return;
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 prevMat = GUI.matrix;
            Color prevCol = GUI.color;
            GUI.color = col;
            GUIUtility.RotateAroundPivot(ang, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), _pixelTex);
            GUI.matrix = prevMat;
            GUI.color = prevCol;
        }

        private void DrawDot(Vector2 center, float size, Color col)
        {
            if (_pixelTex == null) return;
            Color prev = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), _pixelTex);
            GUI.color = prev;
        }

        private void OnGUI()
        {
            if (_mapTexture == null) return;
            EnsureStyles();
            CacheActors();

            var mgr = ExperienceModeManager.Instance;
            bool mapOpen = mgr != null && mgr.IsMapOpen;

            // Active HUD Waypoint Compass Strip when Map is closed
            if (!mapOpen && HasWaypoint && _player != null)
            {
                Vector2 pXZ = new Vector2(_player.transform.position.x, _player.transform.position.z);
                float dist = Vector2.Distance(pXZ, WaypointXZ);
                Vector2 delta = WaypointXZ - pXZ;
                string card = GetCardinalDirection(delta);
                string txt = $"WAYPOINT: {WaypointLabel} • {dist:0}m {card}" +
                    (RouteAdvisory.StartsWith("DETOUR") ? $"   [{RouteAdvisory}]" : string.Empty);
                GUI.Box(new Rect(Screen.width * 0.5f - 260f, 44f, 520f, 28f), txt, _compassStyle);
                return;
            }

            if (!mapOpen) return;

            // Modal Dark Cartography Panel
            GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.88f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _pixelTex);
            GUI.color = Color.white;

            float panelSize = Mathf.Min(Screen.width - 300f, Screen.height - 110f);
            panelSize = Mathf.Max(420f, panelSize);
            float panelLeft = (Screen.width - panelSize - 240f) * 0.5f;
            float panelTop = (Screen.height - panelSize) * 0.5f;

            Rect mapRect = new Rect(panelLeft, panelTop, panelSize, panelSize);
            GUI.DrawTexture(mapRect, _mapTexture);

            GUI.Label(new Rect(panelLeft, panelTop - 32f, panelSize, 28f),
                "ECHOVERSE VALLEY MAP   [Click Map to Place Waypoint • M / ESC to Close]", _headerStyle);

            var hub = WorldEngineHub.Instance;
            bool floodActive = hub?.Core != null && hub.Core.RoadFloodDepthMeters > 0.08f;

            // Draw all 7 Navigation Routes
            foreach (var r in WorldRouteGraph.Routes)
            {
                if (r.WaypointsXZ == null || r.WaypointsXZ.Length < 2) continue;
                bool isFloodedRoute = floodActive && !r.BypassFloodZone;
                Color lineCol = isFloodedRoute
                    ? new Color(0.95f, 0.28f, 0.22f, 0.92f)
                    : (r.BypassFloodZone && floodActive
                        ? new Color(1.0f, 0.82f, 0.22f, 0.95f)
                        : new Color(0.92f, 0.86f, 0.68f, 0.78f));

                for (int i = 0; i < r.WaypointsXZ.Length - 1; i++)
                    DrawLine(WorldToMapRect(r.WaypointsXZ[i], mapRect), WorldToMapRect(r.WaypointsXZ[i + 1], mapRect), isFloodedRoute || (floodActive && r.BypassFloodZone) ? 3.2f : 2.0f, lineCol);
            }

            // Draw Regions & Landmarks (click to snap waypoint!)
            var regions = WorldRegionCatalog.All;
            for (int i = 0; i < regions.Length; i++)
            {
                Vector2 pt = WorldToMapRect(regions[i].CenterXZ, mapRect);
                DrawDot(pt, 7f, new Color(0.95f, 0.88f, 0.62f, 0.95f));
                GUI.Label(new Rect(pt.x - 52f, pt.y + 4f, 104f, 18f), $"{regions[i].Code}", _smallBadgeStyle);
            }

            // Draw Horse, Boats, Player
            if (_horse != null)
            {
                Vector2 hp = WorldToMapRect(new Vector2(_horse.transform.position.x, _horse.transform.position.z), mapRect);
                DrawDot(hp, 9f, new Color(0.85f, 0.55f, 0.24f, 1f));
                GUI.Label(new Rect(hp.x + 6f, hp.y - 8f, 52f, 16f), "Horse", _labelStyle);
            }
            if (_boats != null)
            {
                foreach (var b in _boats)
                {
                    if (b == null) continue;
                    Vector2 bp = WorldToMapRect(new Vector2(b.transform.position.x, b.transform.position.z), mapRect);
                    DrawDot(bp, 8f, new Color(0.32f, 0.86f, 0.98f, 1f));
                }
            }
            if (_player != null)
            {
                Vector2 pp = WorldToMapRect(new Vector2(_player.transform.position.x, _player.transform.position.z), mapRect);
                DrawDot(pp, 11f, new Color(0.25f, 0.95f, 0.45f, 1f));
                GUI.Label(new Rect(pp.x + 7f, pp.y - 9f, 64f, 18f), "Explorer", _labelStyle);
            }

            // Active Waypoint Marker
            if (HasWaypoint)
            {
                Vector2 wp = WorldToMapRect(WaypointXZ, mapRect);
                DrawDot(wp, 12f, new Color(1f, 0.78f, 0.14f, 1f));
                GUI.Label(new Rect(wp.x - 60f, wp.y - 22f, 120f, 18f), $"★ {WaypointLabel}", _smallBadgeStyle);
            }

            // Handle Left Click inside Map Rect to set custom waypoint
            Event ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && mapRect.Contains(ev.mousePosition))
            {
                Vector2 worldPick = MapRectToWorld(ev.mousePosition, mapRect);
                var nearest = WorldRegionCatalog.Get(WorldRegionCatalog.FindNearest(new Vector3(worldPick.x, 0f, worldPick.y)));
                SetWaypoint(worldPick, $"{nearest.Name}");
                ev.Use();
            }

            // Right Side Directory & Quick Pins
            float sideX = mapRect.xMax + 16f;
            float sideY = mapRect.y;
            GUI.Label(new Rect(sideX, sideY, 220f, 22f), "Quick Waypoints & Status", _labelStyle);
            sideY += 26f;
            for (int i = 0; i < regions.Length; i++)
            {
                if (GUI.Button(new Rect(sideX, sideY, 220f, 24f), $"{regions[i].Code}: {regions[i].Name}"))
                    SetWaypoint(regions[i].CenterXZ, regions[i].Name);
                sideY += 27f;
            }
            sideY += 8f;
            if (GUI.Button(new Rect(sideX, sideY, 220f, 26f), "Clear Waypoint"))
                ClearWaypoint();
            sideY += 34f;
            GUI.Label(new Rect(sideX, sideY, 220f, 44f), floodActive
                ? "FLOOD ALERT: Low Road Submerged!\nAmber = Dry South Bypass"
                : "All Valley Trails Passable\nGreen = You | Orange = Horse | Cyan = Boats", _labelStyle);
        }

        private static string GetCardinalDirection(Vector2 delta)
        {
            float ang = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
            if (ang < 0f) ang += 360f;
            if (ang < 22.5f || ang >= 337.5f) return "N";
            if (ang < 67.5f) return "NE";
            if (ang < 112.5f) return "E";
            if (ang < 157.5f) return "SE";
            if (ang < 202.5f) return "S";
            if (ang < 247.5f) return "SW";
            if (ang < 292.5f) return "W";
            return "NW";
        }
    }
}
