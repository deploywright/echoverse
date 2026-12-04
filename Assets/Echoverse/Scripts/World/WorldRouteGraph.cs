using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    [Serializable]
    public sealed class WorldRouteDefinition
    {
        public string RouteId;
        public string DisplayName;
        public string FromLandmark;
        public string ToLandmark;
        public bool IsHorsePassable = true;
        public bool BypassFloodZone;
        public Vector2[] WaypointsXZ;
    }

    /// <summary>
    /// Connected valley trail & road navigation graph linking all settlements, bridges,
    /// docks, overlook trails, and the walkable/rideable Mountain Lake Switchback Trail.
    /// Provides slope auditing, runtime navigation queries, and vegetation exclusion helpers.
    /// </summary>
    public static class WorldRouteGraph
    {
        public static readonly WorldRouteDefinition[] Routes =
        {
            new WorldRouteDefinition
            {
                RouteId = "Settlement_To_Meadow_And_Celebration",
                DisplayName = "East Valley Trail (Settlement -> Meadow -> Celebration)",
                FromLandmark = "Rural Settlement",
                ToLandmark = "Celebration Plaza",
                IsHorsePassable = true,
                BypassFloodZone = true,
                WaypointsXZ = new[]
                {
                    WorldTopology.SettlementCenter,
                    new Vector2(118f, -46f),
                    new Vector2(105f, 15f),
                    new Vector2(92f, 65f),
                    WorldTopology.CelebrationCenter
                }
            },
            new WorldRouteDefinition
            {
                RouteId = "Mountain_Lake_Switchback_Trail",
                DisplayName = "Mountain Lake Switchback Trail (Celebration -> Highland Lake Dock)",
                FromLandmark = "Celebration Plaza",
                ToLandmark = "Highland Lake Dock",
                IsHorsePassable = true,
                BypassFloodZone = true,
                WaypointsXZ = ExtractXZ(WorldTopology.MountainLakeSwitchbackWaypoints)
            },
            new WorldRouteDefinition
            {
                RouteId = "Highland_Lake_Shore_To_WaterGate",
                DisplayName = "Highland Lake Shore -> Water Gate Overlook Spur",
                FromLandmark = "Highland Lake Trailhead",
                ToLandmark = "Water Gate Overlook",
                IsHorsePassable = true,
                BypassFloodZone = true,
                WaypointsXZ = ExtractXZ(WorldTopology.WaterGateSpurWaypoints)
            },
            new WorldRouteDefinition
            {
                RouteId = "Settlement_To_Watermill_And_Campsite",
                DisplayName = "Upper Cross-Valley Road (Settlement -> Watermill -> Stone Bridge -> Campsite)",
                FromLandmark = "Rural Settlement",
                ToLandmark = "Forest Campsite",
                IsHorsePassable = true,
                BypassFloodZone = true,
                WaypointsXZ = new[]
                {
                    new Vector2(72f, -64f),
                    new Vector2(44f, 12f),
                    WorldTopology.WatermillCenter + new Vector2(8f, -10f),
                    new Vector2(WorldTopology.GetRiverCenterX(22f) + 16f, 22f),
                    new Vector2(WorldTopology.GetRiverCenterX(22f) - 16f, 22f),
                    new Vector2(-38f, 26f),
                    WorldTopology.CampsiteCenter
                }
            },
            new WorldRouteDefinition
            {
                RouteId = "Settlement_To_LowRoad_And_Windmill",
                DisplayName = "Low Valley Road (Settlement -> Timber Bridge -> Low Road -> Windmill Hill)",
                FromLandmark = "Rural Settlement",
                ToLandmark = "Windmill Hill",
                IsHorsePassable = true,
                BypassFloodZone = false,
                WaypointsXZ = new[]
                {
                    WorldTopology.SettlementCenter,
                    new Vector2(46f, -75f),
                    new Vector2(WorldTopology.GetRiverCenterX(-72f) + 14.5f, -72f),
                    new Vector2(WorldTopology.GetRiverCenterX(-72f) - 14.5f, -72f),
                    new Vector2(-50f, -72f),
                    new Vector2(-78f, -58f),
                    new Vector2(-95f, -79f),
                    new Vector2(-111f, -101f),
                    new Vector2(-121f, -116f),
                    WorldTopology.WindmillHillCenter + new Vector2(8f, 6f)
                }
            },
            new WorldRouteDefinition
            {
                RouteId = "Alternate_Flood_Bypass_South",
                DisplayName = "South Timber Bridge Bypass (Windmill Hill -> South Bridge -> Settlement)",
                FromLandmark = "Windmill Hill",
                ToLandmark = "Rural Settlement",
                IsHorsePassable = true,
                BypassFloodZone = true,
                WaypointsXZ = new[]
                {
                    WorldTopology.WindmillHillCenter + new Vector2(14f, 4f),
                    new Vector2(-68f, -127f),
                    new Vector2(WorldTopology.GetRiverCenterX(-122f) - 17f, -122f),
                    new Vector2(WorldTopology.GetRiverCenterX(-122f) + 17f, -122f),
                    new Vector2(52f, -112f),
                    new Vector2(84f, -92f),
                    WorldTopology.SettlementCenter
                }
            },
            new WorldRouteDefinition
            {
                RouteId = "Settlement_To_River_Dock",
                DisplayName = "River Pier Trail (Settlement -> Lower River Dock)",
                FromLandmark = "Rural Settlement",
                ToLandmark = "Lower River Dock",
                IsHorsePassable = true,
                BypassFloodZone = true,
                WaypointsXZ = new[]
                {
                    new Vector2(72f, -64f),
                    new Vector2(45f, -52f),
                    new Vector2(22f, -43f),
                    WorldTopology.RiverDockEntryXZ
                }
            }
        };

        private static Vector2[] ExtractXZ(Vector3[] pts)
        {
            var r = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) r[i] = new Vector2(pts[i].x, pts[i].z);
            return r;
        }

        public static WorldRouteDefinition GetRoute(string routeId)
        {
            for (int i = 0; i < Routes.Length; i++)
                if (string.Equals(Routes[i].RouteId, routeId, StringComparison.OrdinalIgnoreCase))
                    return Routes[i];
            return null;
        }

        public static Vector3 GetGroundedWaypoint(Vector2 xz)
        {
            // Bridge deck surfaces span cleanly over the carved river channel at Z=22, Z=-72, and Z=-122
            if (Mathf.Abs(xz.y - 22f) < 5.0f && Mathf.Abs(xz.x - WorldTopology.GetRiverCenterX(22f)) <= 16.5f)
                return new Vector3(xz.x, WorldTopology.GetRiverBaseSurfaceY(22f) + 1.05f, xz.y);
            if (Mathf.Abs(xz.y + 72f) < 5.0f)
            {
                float distBridge = Mathf.Abs(xz.x - WorldTopology.GetRiverCenterX(-72f));
                float bridgeY = WorldTopology.GetRiverBaseSurfaceY(-72f) + 0.70f;
                if (distBridge <= 14.5f)
                    return new Vector3(xz.x, bridgeY, xz.y);
                if (distBridge < 20.5f)
                {
                    float t = Mathf.SmoothStep(0f, 1f, (distBridge - 14.5f) / 6.0f);
                    return new Vector3(xz.x, Mathf.Lerp(bridgeY, WorldTopology.SampleHeight(xz.x, xz.y), t), xz.y);
                }
            }
            if (Mathf.Abs(xz.y + 122f) < 5.0f && Mathf.Abs(xz.x - WorldTopology.GetRiverCenterX(-122f)) <= 17.5f)
                return new Vector3(xz.x, WorldTopology.GetRiverBaseSurfaceY(-122f) + 0.95f, xz.y);

            return new Vector3(xz.x, WorldTopology.SampleHeight(xz.x, xz.y), xz.y);
        }

        public static float ComputeRouteMaxSlopeDegrees(WorldRouteDefinition route, float sampleStepMeters = 2.0f)
        {
            if (route == null || route.WaypointsXZ == null || route.WaypointsXZ.Length < 2) return 0f;

            float maxDeg = 0f;
            for (int i = 0; i < route.WaypointsXZ.Length - 1; i++)
            {
                Vector2 a = route.WaypointsXZ[i];
                Vector2 b = route.WaypointsXZ[i + 1];
                float dist = Vector2.Distance(a, b);
                if (dist < 0.05f) continue;

                int steps = Mathf.Max(2, Mathf.CeilToInt(dist / Mathf.Max(0.5f, sampleStepMeters)));
                Vector3 prev = GetGroundedWaypoint(a);
                for (int s = 1; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    Vector3 cur = GetGroundedWaypoint(Vector2.Lerp(a, b, t));
                    float horiz = Vector2.Distance(new Vector2(prev.x, prev.z), new Vector2(cur.x, cur.z));
                    if (horiz > 0.05f)
                    {
                        float deg = Mathf.Atan2(Mathf.Abs(cur.y - prev.y), horiz) * Mathf.Rad2Deg;
                        if (deg > maxDeg) maxDeg = deg;
                    }
                    prev = cur;
                }
            }
            return maxDeg;
        }

        public static float ComputeRouteLengthMeters(WorldRouteDefinition route)
        {
            if (route == null || route.WaypointsXZ == null || route.WaypointsXZ.Length < 2) return 0f;
            float total = 0f;
            for (int i = 0; i < route.WaypointsXZ.Length - 1; i++)
                total += Vector2.Distance(route.WaypointsXZ[i], route.WaypointsXZ[i + 1]);
            return total;
        }

        /// <summary>
        /// Builds the combined grounded world-space waypoint chain from Settlement Trailhead
        /// all the way up the Mountain Lake Switchback Trail to the Highland Lake Dock.
        /// </summary>
        public static List<Vector3> GetSettlementToHighlandDockWaypoints()
        {
            var list = new List<Vector3>();
            AppendRouteWaypoints(list, GetRoute("Settlement_To_Meadow_And_Celebration"));
            AppendRouteWaypoints(list, GetRoute("Mountain_Lake_Switchback_Trail"));
            return list;
        }

        private static void AppendRouteWaypoints(List<Vector3> dest, WorldRouteDefinition route)
        {
            if (route?.WaypointsXZ == null) return;
            for (int i = 0; i < route.WaypointsXZ.Length; i++)
            {
                Vector3 p = GetGroundedWaypoint(route.WaypointsXZ[i]);
                if (dest.Count > 0 && Vector2.Distance(new Vector2(dest[dest.Count - 1].x, dest[dest.Count - 1].z), new Vector2(p.x, p.z)) < 1.0f)
                    continue;
                dest.Add(p);
            }
        }
    }
}
