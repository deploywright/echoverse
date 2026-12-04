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
            // Meanders cleanly west of Celebration Plaza from (+118, +155) down into river confluence (+18, +42)
            float t = Mathf.Clamp01((155f - z) / (155f - 42f));
            return Mathf.Lerp(118f, 18f, t) - Mathf.Sin(t * Mathf.PI) * 14f + Mathf.Sin(t * Mathf.PI * 3f) * 3.5f;
        }

        public static float SampleLakeOrganicFactor(float x, float z)
        {
            float baseDist = Mathf.Sqrt(
                Mathf.Pow((x - HighlandLakeCenter.x) / HighlandLakeRx, 2f) +
                Mathf.Pow((z - HighlandLakeCenter.y) / HighlandLakeRz, 2f));
            float warp = (Mathf.PerlinNoise(x * 0.028f + 5.1f, z * 0.028f + 8.3f) - 0.5f) * 0.34f
                       + (Mathf.PerlinNoise(x * 0.072f + 19.7f, z * 0.072f + 3.4f) - 0.5f) * 0.14f;
            return baseDist + warp;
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

            // Gentle deterministic multi-octave rolling valley relief & eroded foothills
            h += (Mathf.PerlinNoise(x * 0.0085f + 13.7f, z * 0.0085f + 29.3f) - 0.45f) * 8.2f;
            h += (Mathf.PerlinNoise(x * 0.026f + 71.1f, z * 0.026f + 5.9f) - 0.5f) * 2.9f;
            h += (Mathf.PerlinNoise(x * 0.068f + 112.4f, z * 0.068f + 43.2f) - 0.5f) * 0.95f;

            // 2. Northern Mountain Range & Highland Shelf (Z > +88) using ridged alpine fBM
            float mountainRamp = SmoothStep(86f, 178f, z);
            float benchShelf = SmoothStep(84f, 108f, z) * 22.5f;
            h += benchShelf;

            if (mountainRamp > 0.001f)
            {
                float r1 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.011f + 4.2f, z * 0.011f + 9.1f) * 2f - 1f);
                float r2 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.025f + 19.4f, z * 0.025f + 3.7f) * 2f - 1f);
                float r3 = Mathf.PerlinNoise(x * 0.055f + 41.2f, z * 0.055f + 17.8f);
                float ridgeComplex = (r1 * r1 * 28f + r2 * r2 * 13f + r3 * 6f);

                float peakA = Gaussian2D(x, z, -175f, 238f, 82f, 58f) * 58f * (0.72f + 0.42f * r1);
                float peakB = Gaussian2D(x, z, -5f, 265f, 94f, 62f) * 66f * (0.74f + 0.42f * r2);
                float peakC = Gaussian2D(x, z, 182f, 240f, 84f, 60f) * 60f * (0.72f + 0.42f * r1);
                float sideWest = Gaussian2D(x, z, -268f, 122f, 60f, 128f) * 40f * (0.78f + 0.35f * r2);
                float sideEast = Gaussian2D(x, z, 268f, 122f, 60f, 128f) * 38f * (0.78f + 0.35f * r1);
                float mountainHeight = (20f + ridgeComplex) * mountainRamp
                                       + peakA + peakB + peakC + sideWest + sideEast;
                h += mountainHeight;
            }

            // Side alpine rims even along southern bounds (broad gentle foothills)
            float farWestRim = SmoothStep(195f, 298f, -x) * 28f * SmoothStep(-295f, -120f, z);
            float farEastRim = SmoothStep(195f, 298f, x) * 26f * SmoothStep(-295f, -120f, z);
            h += farWestRim + farEastRim;

            // 3. Flatten Hero Settlement, Windmill Hill, Watermill, Campsite, Meadow & Celebration Plateaus BEFORE Carving Water Channels
            h = FlattenPlateau(h, x, z, SettlementCenter.x, SettlementCenter.y, 38f, 56f, 13.0f);
            h = FlattenPlateau(h, x, z, WindmillHillCenter.x, WindmillHillCenter.y, 18f, 36f, 25.0f);
            h = FlattenPlateau(h, x, z, WatermillCenter.x, WatermillCenter.y, 12f, 22f, 13.0f);
            h = FlattenPlateau(h, x, z, CampsiteCenter.x, CampsiteCenter.y, 16f, 28f, 16.5f);
            h = FlattenPlateau(h, x, z, CelebrationCenter.x, CelebrationCenter.y, 16f, 26f, 20.5f);

            // Meadow gentle roll flattening near E center
            h = FlattenPlateau(h, x, z, 115f, 25f, 24f, 55f, 15.8f, 0.50f);

            // 4. Carve Organic Glacial Highland Lake Tarn & Spillway Gorge (Region B & C)
            float lakeEllipse = SampleLakeOrganicFactor(x, z);
            if (lakeEllipse < 1.38f)
            {
                float lakeMask = 1f - SmoothStep(0.68f, 1.35f, lakeEllipse);
                h = Mathf.Lerp(h, 32.8f, lakeMask);
            }

            // Spillway notch at (0, 92) cutting cleanly across lake rim
            if (z >= 84f && z <= 104f && Mathf.Abs(x) < 12f)
            {
                float notchMask = (1f - SmoothStep(3.5f, 11.5f, Mathf.Abs(x))) *
                                  (1f - SmoothStep(4f, 10f, Mathf.Abs(z - 92f)));
                h = Mathf.Lerp(h, 38.6f, notchMask * 0.92f);
            }

            // Waterfall cliff drop & stepped gorge (Z in [56, 91], X near 0)
            if (z >= 52f && z <= 91f)
            {
                float gorgeHalfW = Mathf.Lerp(14f, 6.5f, Mathf.InverseLerp(54f, 90f, z));
                float dX = Mathf.Abs(x);
                if (dX < gorgeHalfW + 10f)
                {
                    float gMask = 1f - SmoothStep(gorgeHalfW * 0.55f, gorgeHalfW + 9f, dX);
                    float tDrop = Mathf.InverseLerp(56f, 90f, z);
                    // Stepped rocky ledge contour + concave plunge amphitheater
                    float ledge = Mathf.Sin(tDrop * Mathf.PI * 3f) * 0.65f * tDrop;
                    float chuteY = Mathf.Lerp(10.6f, 38.5f, Mathf.Pow(tDrop, 1.60f)) + ledge;
                    h = Mathf.Lerp(h, chuteY, gMask);
                }
            }

            // 5. Carve Main River Channel (Z <= 62)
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
                    float bankProfile = SmoothStep(rHalf * 0.42f, rHalf + 6f, distR);
                    float channelProfile = Mathf.Lerp(bedY, bedY + 3.6f, bankProfile);
                    h = Mathf.Lerp(h, channelProfile, bedMask);
                }
            }

            // 6. Carve NE Tributary Ravine & Creek Bed cleanly below water surface (Z in [38, 160])
            if (z >= 36f && z <= 162f)
            {
                float tx = GetTributaryCenterX(z);
                float dt = Mathf.Abs(x - tx);
                if (dt < 26f)
                {
                    float tNorm = Mathf.InverseLerp(42f, 155f, z);
                    float tribWaterY = Mathf.Lerp(13.0f, 36.8f, tNorm);
                    float bedFloor = tribWaterY - 1.35f;
                    float bedCore = 1f - SmoothStep(2.2f, 7.2f, dt);
                    float bankSlope = 1f - SmoothStep(6.0f, 24.0f, dt);
                    float zFeather = SmoothStep(36f, 44f, z) * (1f - SmoothStep(150f, 162f, z));
                    h = Mathf.Lerp(h, Mathf.Min(h, tribWaterY + 5.2f), bankSlope * 0.72f * zFeather);
                    h = Mathf.Lerp(h, bedFloor, bedCore * 0.96f * zFeather);
                }
            }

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
            // Organic winding cart-track warp so dirt paths look hand-worn rather than ruler-straight
            float rx = x + (Mathf.PerlinNoise(x * 0.032f + 3.1f, z * 0.032f + 7.4f) - 0.5f) * 3.4f;
            float rz = z + (Mathf.PerlinNoise(x * 0.032f + 19.2f, z * 0.032f + 1.8f) - 0.5f) * 3.4f;
            var p = new Vector2(rx, rz);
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
            float lakeEllipse = SampleLakeOrganicFactor(x, z);
            if (lakeEllipse < 0.96f)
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

            if (z >= 40f && z <= 156f)
            {
                float tx = GetTributaryCenterX(z);
                if (Mathf.Abs(x - tx) < 4.5f)
                {
                    float tNorm = Mathf.InverseLerp(42f, 155f, z);
                    waterSurfaceY = Mathf.Lerp(13.0f, 36.8f, tNorm);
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
