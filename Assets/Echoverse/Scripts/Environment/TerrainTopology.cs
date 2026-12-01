using UnityEngine;

namespace Echoverse.Environment
{
    using Echoverse.Core;

    /// <summary>
    /// Shared analytical heightfield, watershed paths, and zone weight topology for Echoverse.
    /// World spans [-64, +64] so surrounding hills fill the viewport horizon seamlessly.
    /// </summary>
    public static class TerrainTopology
    {
        public const float WorldSize = 128f;
        public const float HalfWorld = WorldSize * 0.5f;

        public static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static float RiverCenterZ(float x)
        {
            return -14.8f - 1.9f * Mathf.Sin(x * 0.08f + 0.35f);
        }

        public static float RoadCenterZ(float x)
        {
            return -4.6f + 1.05f * Mathf.Sin(x * 0.068f - 0.30f);
        }

        public static float ChannelCenterX(float z)
        {
            // Runs from (-6.5, z=+6.0) through culvert (+6.5, z=-4.5) to river mouth (+10.5, z=-14.8)
            if (z >= -4.5f)
            {
                float t = Mathf.Clamp01((6.0f - z) / 10.5f);
                float st = t * t * (3f - 2f * t);
                return Mathf.Lerp(-6.5f, 6.5f, st) + Mathf.Sin(z * 0.25f) * 0.55f;
            }
            else
            {
                float t = Mathf.Clamp01((-4.5f - z) / 10.3f);
                return Mathf.Lerp(6.5f, 10.5f, t) + Mathf.Sin(z * 0.24f) * 0.45f;
            }
        }

        public static float DistanceToChannel(float x, float z)
        {
            if (z > 6.5f)
            {
                return Vector2.Distance(new Vector2(x, z), new Vector2(-6.5f, 6.0f));
            }
            float riverZ = RiverCenterZ(x);
            if (z < riverZ)
            {
                return Vector2.Distance(new Vector2(x, z), new Vector2(10.5f, RiverCenterZ(10.5f)));
            }
            return Mathf.Abs(x - ChannelCenterX(z));
        }

        public static float GetRoadMask(float x, float z)
        {
            // Organic edge wobble so the dirt road blends naturally into grass/gravel shoulders
            float edgeNoise = (Mathf.PerlinNoise(x * 0.22f + 17.3f, z * 0.22f + 5.1f) - 0.5f) * 0.52f
                            + (Mathf.PerlinNoise(x * 0.65f + 3.7f, z * 0.65f + 41.2f) - 0.5f) * 0.18f;
            float dist = Mathf.Abs(z - RoadCenterZ(x)) + edgeNoise;
            return 1f - SmoothRange(2.05f, 3.35f, dist);
        }

        public static float GetRoadShoulderMask(float x, float z)
        {
            float edgeNoise = (Mathf.PerlinNoise(x * 0.28f + 9.4f, z * 0.28f + 22.8f) - 0.5f) * 0.45f;
            float dist = Mathf.Abs(z - RoadCenterZ(x)) + edgeNoise;
            float inner = SmoothRange(1.85f, 2.55f, dist);
            float outer = 1f - SmoothRange(2.85f, 4.35f, dist);
            return Mathf.Clamp01(inner * outer);
        }

        public static float GetRoadRutFactor(float x, float z)
        {
            float wander = (Mathf.PerlinNoise(x * 0.16f + 2.1f, 4.7f) - 0.5f) * 0.24f;
            float dist = Mathf.Abs(z - (RoadCenterZ(x) + wander));
            float rut = Mathf.Exp(-Mathf.Pow((dist - 0.88f) / 0.34f, 2f));
            float breakNoise = 0.65f + 0.35f * Mathf.PerlinNoise(x * 0.35f + 11f, z * 0.35f);
            return rut * breakNoise * GetRoadMask(x, z);
        }

        public static float GetChannelMask(float x, float z)
        {
            float dist = DistanceToChannel(x, z);
            float riverZ = RiverCenterZ(x);
            if (z < riverZ + 0.8f) return 0f;
            return 1f - SmoothRange(1.35f, 2.75f, dist);
        }

        public static float GetRiverMask(float x, float z)
        {
            float dist = Mathf.Abs(z - RiverCenterZ(x));
            return 1f - SmoothRange(3.4f, 5.8f, dist);
        }

        public static float SampleHeight(float x, float z)
        {
            float roadZ = RoadCenterZ(x);
            float riverZ = RiverCenterZ(x);

            float macro = Mathf.PerlinNoise(x * 0.042f + 12.3f, z * 0.042f + 27.1f);
            float detail = Mathf.PerlinNoise(x * 0.14f + 51.7f, z * 0.14f + 8.9f);
            float micro = Mathf.PerlinNoise(x * 0.42f + 3.1f, z * 0.42f + 19.4f);
            // Ridged noise for natural hill silhouettes & geological strata
            float ridgeNoise = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.065f + 33.4f, z * 0.065f + 14.8f) * 2f - 1f);
            ridgeNoise = ridgeNoise * ridgeNoise;
            // Subtle downslope erosion gullies feeding toward the valley
            float erosion = Mathf.Abs(Mathf.PerlinNoise(x * 0.19f + 7.2f, z * 0.07f + 19.1f) * 2f - 1f);

            // North of the road rises cleanly through Forest Slope (Z02) into Upstream Hill (Z01)
            float northOfRoad = Mathf.Max(0f, z - (roadZ + 2.4f));
            float slopeProgress = Mathf.Clamp01(northOfRoad / 14.0f);
            float hillProgress = Mathf.Clamp01((z - 9.0f) / 30.0f);

            float slopeHeight = Mathf.Pow(slopeProgress, 1.12f) * 5.2f;
            float ridge = Mathf.Pow(hillProgress, 1.22f) * 11.8f;

            float peakLeft = Mathf.Exp(-Mathf.Pow((x + 17f) / 16f, 2f) - Mathf.Pow((z - 28f) / 16f, 2f)) * 5.8f;
            float peakRight = Mathf.Exp(-Mathf.Pow((x - 20f) / 18f, 2f) - Mathf.Pow((z - 26f) / 16f, 2f)) * 5.4f;
            float centralGully = Mathf.Exp(-Mathf.Pow(x / 8.0f, 2f)) * hillProgress * 2.3f;

            float valleyBase = 1.50f + slopeHeight + ridge + peakLeft + peakRight - centralGully;
            valleyBase += (macro - 0.5f) * (1.2f + hillProgress * 3.0f)
                        + (ridgeNoise - 0.35f) * (0.65f + hillProgress * 2.6f)
                        + (detail - 0.5f) * (0.46f + hillProgress * 0.90f)
                        - (1f - erosion) * slopeProgress * 0.38f
                        + (micro - 0.5f) * 0.14f;

            // Gentle southern bank past the river with natural undulating knolls (kept low for camera sightlines)
            if (z < riverZ)
            {
                float southDist = Mathf.Clamp01((riverZ - z) / 24f);
                float southTerrain = 1.58f + southDist * 2.35f + (macro - 0.5f) * 0.85f + (detail - 0.5f) * 0.32f;
                valleyBase = Mathf.Lerp(valleyBase, southTerrain, southDist);
            }

            // Graded Low Road with natural low-point basin sag around x in [-10, +8] and micro puddle hollows
            float roadMask = GetRoadMask(x, z);
            if (roadMask > 0.001f)
            {
                float sag = Mathf.Exp(-Mathf.Pow((x - 0.5f) / 10.5f, 2f)) * 0.46f;
                float microHollow = (detail - 0.5f) * 0.08f + (micro - 0.5f) * 0.03f;
                float roadTarget = 1.52f - sag + Mathf.Sin(x * 0.11f) * 0.05f + microHollow;
                float ruts = GetRoadRutFactor(x, z) * 0.065f;
                valleyBase = Mathf.Lerp(valleyBase, roadTarget - ruts, roadMask);
            }

            // Smooth parabolic Drainage Channel (Z04) so diagonal banks don't alias on the grid
            float chDist = DistanceToChannel(x, z);
            if (z <= 6.8f && z >= riverZ - 1.2f)
            {
                float chShape = 1f - SmoothRange(0.90f, 3.35f, chDist);
                if (chShape > 0.001f)
                {
                    float tDown = Mathf.Clamp01((6.0f - z) / 20.8f);
                    float chBedTarget = Mathf.Lerp(2.15f, -0.10f, tDown);
                    float roadCrossSuppression = 1f - roadMask * 0.92f;
                    valleyBase = Mathf.Lerp(valleyBase, chBedTarget, chShape * roadCrossSuppression);
                }
            }

            // Carve River Basin (Z05)
            float rivDist = Mathf.Abs(z - riverZ);
            float rivCarve = 1f - SmoothRange(2.3f, 6.5f, rivDist);
            if (rivCarve > 0.001f)
            {
                float riverBed = -0.82f + (detail - 0.5f) * 0.16f;
                valleyBase = Mathf.Lerp(valleyBase, riverBed, rivCarve);
            }

            return valleyBase;
        }

        public static void GetZoneWeights(float x, float z, out float w0, out float w1, out float w2, out float w3, out float w4)
        {
            float roadMask = GetRoadMask(x, z);
            float chMask = GetChannelMask(x, z);
            float rivMask = GetRiverMask(x, z);
            float roadZ = RoadCenterZ(x);

            float z01 = SmoothRange(8.5f, 16.5f, z);
            float z02 = SmoothRange(roadZ + 1.5f, roadZ + 6.0f, z) * (1f - z01);
            float z05 = rivMask;
            float z04 = chMask * (1f - roadMask * 0.72f) * (1f - z05);
            float z03 = Mathf.Max(roadMask, Mathf.Clamp01(1f - z01 - z02 - z04 - z05));

            w0 = Mathf.Max(0f, z01);
            w1 = Mathf.Max(0f, z02);
            w2 = Mathf.Max(0f, z03);
            w3 = Mathf.Max(0f, z04);
            w4 = Mathf.Max(0f, z05);

            float sum = w0 + w1 + w2 + w3 + w4;
            if (sum <= 0.0001f)
            {
                w2 = 1f;
                return;
            }
            w0 /= sum;
            w1 /= sum;
            w2 /= sum;
            w3 /= sum;
            w4 /= sum;
        }

        public static Vector3 GetZoneFocusCenter(ZoneId zone)
        {
            return zone switch
            {
                ZoneId.Z01_UpstreamHill => new Vector3(0f, SampleHeight(0f, 22f), 22f),
                ZoneId.Z02_ForestSlope => new Vector3(-4f, SampleHeight(-4f, 6.0f), 6.0f),
                ZoneId.Z03_LowRoad => new Vector3(0.5f, SampleHeight(0.5f, RoadCenterZ(0.5f)), RoadCenterZ(0.5f)),
                ZoneId.Z04_DrainageChannel => new Vector3(6.2f, SampleHeight(6.2f, -2.0f) + 0.5f, -2.0f),
                ZoneId.Z05_River => new Vector3(0f, 0.25f, RiverCenterZ(0f)),
                _ => Vector3.zero
            };
        }
    }
}
