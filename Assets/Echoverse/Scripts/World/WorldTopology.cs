using System;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>
    /// Shared analytical 600m x 600m Mountain Valley topology used consistently by
    /// Editor Terrain sculpting, hydrology calculations, object grounding, water surfaces,
    /// road flood planes, wildlife navigation, and camera collision clamping.
    /// Terrain World Bounds: X in [-300, +300], Z in [-300, +300], Y in [0, 120].
    /// </summary>
    public static class WorldTopology
    {
        public const float TerrainSize = 600f;
        public const float HalfSize = 300f;
        public const float MaxHeight = 120f;

        public static readonly Vector2 HighlandLakeCenter = new Vector2(-15f, 128f);
        public const float HighlandLakeRx = 58f;
        public const float HighlandLakeRz = 36f;
        public const float HighlandLakeBaseSurfaceY = 39.2f;

        public static readonly Vector2 WaterfallTop = new Vector2(0f, 90f);
        public static readonly Vector2 PlungePoolCenter = new Vector2(0f, 56f);
        public const float PlungePoolBaseSurfaceY = 13.6f;

        public static readonly Vector2 WaterGatePosXZ = new Vector2(0f, 92f);
        public static readonly Vector2 LowRoadFloodCenter = new Vector2(-48f, -72f);
        public const float LowRoadFloodBedY = 7.75f;

        public static readonly Vector2 WindmillHillCenter = new Vector2(-125f, -135f);
        public static readonly Vector2 SettlementCenter = new Vector2(96f, -76f);
        public static readonly Vector2 WatermillCenter = new Vector2(20f, 40f);
        public static readonly Vector2 CampsiteCenter = new Vector2(-75f, 35f);
        public static readonly Vector2 CelebrationCenter = new Vector2(88f, 102f);

        public static float GetRiverCenterX(float z)
        {
            float dz = z - 56f;
            return 18f * Mathf.Sin(dz * 0.0185f) + 6f * Mathf.Sin(dz * 0.044f);
        }

        public static float GetRiverHalfWidth(float z)
        {
            // Slightly wider downstream and at plunge pool
            float poolWiden = Mathf.Exp(-Mathf.Pow((z - 56f) / 14f, 2f)) * 7f;
            float downWiden = Mathf.Clamp01((56f - z) / 280f) * 5.5f;
            return 10.5f + poolWiden + downWiden;
        }

        public static float GetRiverBedY(float z)
        {
            float tDown = Mathf.Clamp01((56f - z) / 316f);
            return Mathf.Lerp(10.6f, 4.0f, tDown);
        }

        public static float GetRiverBaseSurfaceY(float z)
        {
            return GetRiverBedY(z) + 2.45f;
        }

        public static float GetTributaryCenterX(float z)
        {
            // Runs from (+135, +155) down to confluence (+18, +42)
            float t = Mathf.Clamp01((155f - z) / (155f - 42f));
            return Mathf.Lerp(135f, 18f, t) + Mathf.Sin(t * Mathf.PI * 2f) * 7f;
        }

        /// <summary>
        /// Evaluates the exact terrain surface height (meters) at world coordinate (x, z).
        /// </summary>
        public static float SampleHeight(float x, float z)
        {
            // 1. Base valley slope from north (+Z) down to south (-Z)
            float tNorth = Mathf.InverseLerp(-300f, 300f, z);
            float h = Mathf.Lerp(7.8f, 19.5f, tNorth);

            // Broad valley bowl rising toward east & west edges
            float absX = Mathf.Abs(x);
            h += Mathf.Pow(Mathf.Clamp01((absX - 65f) / 230f), 1.85f) * 32f;

            // Gentle deterministic multi-octave rolling relief in valley floor
            h += (Mathf.PerlinNoise(x * 0.0085f + 13.7f, z * 0.0085f + 29.3f) - 0.45f) * 7.5f;
            h += (Mathf.PerlinNoise(x * 0.024f + 71.1f, z * 0.024f + 5.9f) - 0.5f) * 2.4f;

            // 2. Northern Mountain Range & Highland Shelf (Z > +88)
            float mountainRamp = SmoothStep(86f, 175f, z);
            float benchShelf = SmoothStep(84f, 108f, z) * 22.5f;
            h += benchShelf;

            if (mountainRamp > 0.001f)
            {
                float ridgeNoise = Mathf.PerlinNoise(x * 0.011f + 4.2f, z * 0.011f + 9.1f);
                float detailPeak = Mathf.PerlinNoise(x * 0.032f + 19.4f, z * 0.032f + 3.7f);
                float peakA = Gaussian2D(x, z, -175f, 238f, 75f, 55f) * 64f;
                float peakB = Gaussian2D(x, z, -5f, 265f, 88f, 58f) * 72f;
                float peakC = Gaussian2D(x, z, 182f, 240f, 78f, 56f) * 66f;
                float sideWest = Gaussian2D(x, z, -265f, 120f, 55f, 125f) * 44f;
                float sideEast = Gaussian2D(x, z, 265f, 120f, 55f, 125f) * 42f;
                float mountainHeight = (24f + ridgeNoise * 26f + detailPeak * 10f) * mountainRamp
                                       + peakA + peakB + peakC + sideWest + sideEast;
                h += mountainHeight;
            }

            // Side alpine rims even along southern bounds (broad gentle foothills)
            float farWestRim = SmoothStep(195f, 298f, -x) * 28f * SmoothStep(-295f, -120f, z);
            float farEastRim = SmoothStep(195f, 298f, x) * 26f * SmoothStep(-295f, -120f, z);
            h += farWestRim + farEastRim;

            // 3. Carve Highland Lake Basin & Spillway Gorge (Region B & C)
            float lakeEllipse = Mathf.Sqrt(
                Mathf.Pow((x - HighlandLakeCenter.x) / HighlandLakeRx, 2f) +
                Mathf.Pow((z - HighlandLakeCenter.y) / HighlandLakeRz, 2f));
            if (lakeEllipse < 1.38f)
            {
                float lakeMask = 1f - SmoothStep(0.70f, 1.35f, lakeEllipse);
                h = Mathf.Lerp(h, 33.0f, lakeMask);
            }

            // Spillway notch at (0, 92) cutting cleanly across lake rim
            if (z >= 84f && z <= 104f && Mathf.Abs(x) < 12f)
            {
                float notchMask = (1f - SmoothStep(3.5f, 11.5f, Mathf.Abs(x))) *
                                  (1f - SmoothStep(4f, 10f, Mathf.Abs(z - 92f)));
                h = Mathf.Lerp(h, 38.6f, notchMask * 0.92f);
            }

            // Waterfall cliff drop & gorge (Z in [56, 91], X near 0)
            if (z >= 52f && z <= 91f)
            {
                float gorgeHalfW = Mathf.Lerp(14f, 6.5f, Mathf.InverseLerp(54f, 90f, z));
                float dX = Mathf.Abs(x);
                if (dX < gorgeHalfW + 10f)
                {
                    float gMask = 1f - SmoothStep(gorgeHalfW * 0.55f, gorgeHalfW + 9f, dX);
                    float tDrop = Mathf.InverseLerp(56f, 90f, z);
                    // Concave bedrock chute
                    float chuteY = Mathf.Lerp(10.6f, 38.5f, Mathf.Pow(tDrop, 1.65f));
                    h = Mathf.Lerp(h, chuteY, gMask);
                }
            }

            // 4. Carve Main River Channel (Z <= 62)
            if (z <= 64f)
            {
                float rCenter = GetRiverCenterX(z);
                float rHalf = GetRiverHalfWidth(z);
                float distR = Mathf.Abs(x - rCenter);
                if (distR < rHalf + 18f)
                {
                    float zFade = z > 54f ? (1f - SmoothStep(54f, 64f, z)) : 1f;
                    float bedMask = (1f - SmoothStep(rHalf * 0.45f, rHalf + 16f, distR)) * zFade;
                    float bedY = GetRiverBedY(z);
                    // Bank shelf near river edges (~bedY + 3.4) transitioning to channel center (bedY)
                    float bankProfile = SmoothStep(rHalf * 0.42f, rHalf + 6f, distR);
                    float channelProfile = Mathf.Lerp(bedY, bedY + 3.6f, bankProfile);
                    h = Mathf.Lerp(h, channelProfile, bedMask);
                }
            }

            // 5. Carve NE Tributary Stream (Z in [42, 155]) smoothly
            if (z >= 40f && z <= 158f)
            {
                float tx = GetTributaryCenterX(z);
                float dt = Mathf.Abs(x - tx);
                if (dt < 18f)
                {
                    float tNorm = Mathf.InverseLerp(42f, 155f, z);
                    float tribBed = Mathf.Lerp(11.4f, 38.5f, tNorm);
                    float tMask = 1f - SmoothStep(4.0f, 17.5f, dt);
                    h = Mathf.Lerp(h, tribBed, tMask * 0.74f);
                }
            }

            // 6. Flatten Hero Settlement, Windmill Hill, Watermill, Campsite, Meadow & Celebration Plateaus
            h = FlattenPlateau(h, x, z, SettlementCenter.x, SettlementCenter.y, 38f, 56f, 13.0f);
            h = FlattenPlateau(h, x, z, WindmillHillCenter.x, WindmillHillCenter.y, 18f, 36f, 25.0f);
            h = FlattenPlateau(h, x, z, WatermillCenter.x, WatermillCenter.y, 12f, 22f, 13.0f);
            h = FlattenPlateau(h, x, z, CampsiteCenter.x, CampsiteCenter.y, 16f, 28f, 16.5f);
            h = FlattenPlateau(h, x, z, CelebrationCenter.x, CelebrationCenter.y, 20f, 34f, 20.5f);

            // Meadow gentle roll flattening near E center
            h = FlattenPlateau(h, x, z, 115f, 25f, 24f, 55f, 15.8f, 0.55f);

            // 7. Carve Low Flood-Prone Road Depression & Drainage Channel (Region G)
            float lowRoadDist = Vector2.Distance(new Vector2(x, z), LowRoadFloodCenter);
            if (lowRoadDist < 36f)
            {
                float lrMask = 1f - SmoothStep(12f, 35f, lowRoadDist);
                h = Mathf.Lerp(h, LowRoadFloodBedY, lrMask);
            }

            // Carve subtle drainage ditch from (-66, -54) -> (-48, -72) -> river at (-14, -78)
            float drainDist = DistanceToSegment(
                new Vector2(x, z),
                new Vector2(-68f, -52f),
                new Vector2(GetRiverCenterX(-78f) - 4f, -78f));
            if (drainDist < 8f)
            {
                float dMask = 1f - SmoothStep(2.0f, 7.8f, drainDist);
                h = Mathf.Lerp(h, Mathf.Min(h, 7.1f), dMask * 0.72f);
            }

            // 8. Main Valley Road flattening where not in river
            float rDist = GetRoadDistance(x, z);
            if (rDist < 7.5f)
            {
                float riverX = GetRiverCenterX(z);
                if (Mathf.Abs(x - riverX) > GetRiverHalfWidth(z) + 2f)
                {
                    float roadBlend = (1f - SmoothStep(2.6f, 7.5f, rDist)) * 0.45f;
                    // Smooth out micro-bumps on road surface
                    float smoothRef = (SampleRawRoadNeighbor(x, z, h));
                    h = Mathf.Lerp(h, smoothRef, roadBlend);
                }
            }

            return Mathf.Clamp(h, 0.5f, MaxHeight - 1f);
        }

        private static float SampleRawRoadNeighbor(float x, float z, float centerH)
        {
            // Mild smoothing around roadbed while preserving the Low Road depression
            float dLow = Vector2.Distance(new Vector2(x, z), LowRoadFloodCenter);
            if (dLow < 22f) return Mathf.Min(centerH, LowRoadFloodBedY + 0.15f);
            return centerH;
        }

        /// <summary>
        /// Distance in XZ meters to the nearest valley road polyline. Used for gravel splat painting and traffic/debris rules.
        /// </summary>
        public static float GetRoadDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            float dMin = float.MaxValue;

            // Main West-to-East Road
            Vector2[] mainRoad =
            {
                new Vector2(-175f, -12f),
                new Vector2(-120f, -40f),
                new Vector2(-78f, -58f),
                LowRoadFloodCenter,
                new Vector2(GetRiverCenterX(-72f), -72f),
                new Vector2(46f, -75f),
                SettlementCenter,
                new Vector2(118f, -46f),
                new Vector2(105f, 15f),
                new Vector2(92f, 65f),
                CelebrationCenter
            };
            for (int i = 0; i < mainRoad.Length - 1; i++)
                dMin = Mathf.Min(dMin, DistanceToSegment(p, mainRoad[i], mainRoad[i + 1]));

            // Upper Cross-Valley Road (Watermill & Stone Bridge -> Campsite -> Windmill spur)
            Vector2[] upperRoad =
            {
                new Vector2(72f, -64f),
                new Vector2(44f, 12f),
                WatermillCenter + new Vector2(8f, -10f),
                new Vector2(GetRiverCenterX(22f), 22f),
                new Vector2(-38f, 26f),
                CampsiteCenter
            };
            for (int i = 0; i < upperRoad.Length - 1; i++)
                dMin = Mathf.Min(dMin, DistanceToSegment(p, upperRoad[i], upperRoad[i + 1]));

            // Windmill spur from (-78, -58) up to Windmill Hill
            dMin = Mathf.Min(dMin, DistanceToSegment(p, new Vector2(-78f, -58f), new Vector2(-106f, -102f)));
            dMin = Mathf.Min(dMin, DistanceToSegment(p, new Vector2(-106f, -102f), WindmillHillCenter + new Vector2(8f, 8f)));

            return dMin;
        }

        public static bool IsInRiverOrLakeWater(float x, float z, out float waterSurfaceY)
        {
            float lakeEllipse = Mathf.Sqrt(
                Mathf.Pow((x - HighlandLakeCenter.x) / (HighlandLakeRx * 0.94f), 2f) +
                Mathf.Pow((z - HighlandLakeCenter.y) / (HighlandLakeRz * 0.94f), 2f));
            if (lakeEllipse < 1f)
            {
                waterSurfaceY = HighlandLakeBaseSurfaceY;
                return true;
            }

            if (z <= 62f)
            {
                float rCenter = GetRiverCenterX(z);
                float rHalf = GetRiverHalfWidth(z);
                if (Mathf.Abs(x - rCenter) < rHalf)
                {
                    waterSurfaceY = GetRiverBaseSurfaceY(z);
                    return true;
                }
            }

            waterSurfaceY = 0f;
            return false;
        }

        private static float FlattenPlateau(float h, float x, float z, float cx, float cz, float innerR, float outerR, float targetY, float weight = 1f)
        {
            float d = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz));
            if (d >= outerR) return h;
            float m = (1f - SmoothStep(innerR, outerR, d)) * weight;
            return Mathf.Lerp(h, targetY, m);
        }

        private static float Gaussian2D(float x, float z, float cx, float cz, float sx, float sz)
        {
            float dx = (x - cx) / sx;
            float dz = (z - cz) / sz;
            return Mathf.Exp(-(dx * dx + dz * dz));
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
            return t * t * (3f - 2f * t);
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
