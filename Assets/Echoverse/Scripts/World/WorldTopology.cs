using System;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>
    /// Shared analytical 900m x 900m Mountain Valley topology used consistently by
    /// Editor Terrain sculpting, hydrology calculations, object grounding, water surfaces,
    /// road flood planes, playable trail & route carving, wildlife navigation, and camera clamping.
    /// Terrain World Bounds: X in [-450, +450], Z in [-450, +450], Y in [0, 145].
    /// </summary>
    public static class WorldTopology
    {
        public const float TerrainSize = 900f;
        public const float HalfSize = 450f;
        public const float MaxHeight = 145f;

        private const int DemGridSize = 513;
        private static bool _usgsAttempted;
        private static float[] _usgsHeights;

        private static float SampleUsgs3DepNorm(float x, float z)
        {
            if (!_usgsAttempted)
            {
                _usgsAttempted = true;
                var asset = Resources.Load<TextAsset>("Terrain/TetonFoothills3DEP");
                if (asset != null && asset.bytes != null && asset.bytes.Length >= DemGridSize * DemGridSize * 4)
                {
                    _usgsHeights = new float[DemGridSize * DemGridSize];
                    Buffer.BlockCopy(asset.bytes, 0, _usgsHeights, 0, DemGridSize * DemGridSize * 4);
                }
            }
            if (_usgsHeights == null)
                return Mathf.PerlinNoise(x * 0.009f + 2.1f, z * 0.009f + 6.7f);

            float fx = Mathf.Clamp01((x + HalfSize) / TerrainSize) * (DemGridSize - 1);
            float fz = Mathf.Clamp01((z + HalfSize) / TerrainSize) * (DemGridSize - 1);
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, DemGridSize - 2);
            int z0 = Mathf.Clamp(Mathf.FloorToInt(fz), 0, DemGridSize - 2);
            float tx = fx - x0;
            float tz = fz - z0;

            int row0 = z0 * DemGridSize;
            int row1 = (z0 + 1) * DemGridSize;
            float h00 = _usgsHeights[row0 + x0];
            float h10 = _usgsHeights[row0 + x0 + 1];
            float h01 = _usgsHeights[row1 + x0];
            float h11 = _usgsHeights[row1 + x0 + 1];
            float raw = Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);
            return Mathf.InverseLerp(2115.22f, 2984.63f, raw);
        }

        // Core landmark coordinates anchored consistently for simulation & automated tests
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

        // New exploration landmarks anchored onto walkable carved shores
        public static readonly Vector2 HighlandLakeTrailheadXZ = new Vector2(44f, 122f);
        public static readonly Vector2 HighlandLakeDockEntryXZ = new Vector2(38f, 122f);
        public static readonly Vector2 HighlandLakeBoatSpawnXZ = new Vector2(27.4f, 121.5f);
        public static readonly Vector2 WaterGateOverlookXZ = new Vector2(14f, 94f);
        public static readonly Vector2 RiverDockEntryXZ = new Vector2(3.5f, -38f);
        public static readonly Vector2 RiverBoatSpawnXZ = new Vector2(-6.5f, -39f);
        public static readonly Vector2 PlayerStartXZ = new Vector2(90f, -62f);
        public static readonly Vector2 HorseStartXZ = new Vector2(93.5f, -60.5f);
        public static readonly Vector2 SouthBypassBridgeCenterXZ = new Vector2(GetRiverCenterX(-122f), -122f);

        private static readonly Vector3[] EastValleyTrailWaypoints =
        {
            new Vector3(96f, 13.0f, -76f),
            new Vector3(118f, 14.6f, -46f),
            new Vector3(105f, 16.0f,  15f),
            new Vector3(92f,  18.5f,  65f),
            new Vector3(88f,  20.5f, 102f)
        };

        private static readonly Vector3[] RiverDockSpurWaypoints =
        {
            new Vector3(72f, 13.0f, -64f),
            new Vector3(45f, 12.1f, -52f),
            new Vector3(22f, 11.4f, -43f),
            new Vector3(3.5f, 10.75f, -38f)
        };

        private static readonly Vector3[] WindmillAndBypassWestWaypoints =
        {
            new Vector3(-78f,  10.8f,  -58f),
            new Vector3(-95f,  13.8f,  -79f),
            new Vector3(-111f, 17.6f, -101f),
            new Vector3(-121f, 21.8f, -116f),
            new Vector3(-117f, 25.0f, -129f)
        };

        private static readonly Vector3[] SouthBypassEastWaypoints =
        {
            new Vector3(GetRiverCenterX(-122f) + 17f, GetRiverBaseSurfaceY(-122f) + 0.95f, -122f),
            new Vector3(52f, 11.2f, -112f),
            new Vector3(84f, 12.8f,  -92f),
            new Vector3(96f, 13.0f,  -76f)
        };

        private static readonly Vector3[] SouthBypassWestWaypoints =
        {
            new Vector3(-111f, 23.6f, -131f),
            new Vector3(-68f,  16.0f, -127f),
            new Vector3(GetRiverCenterX(-122f) - 17f, GetRiverBaseSurfaceY(-122f) + 0.95f, -122f)
        };

        private static readonly Vector3[] UpperCrossEastWaypoints =
        {
            new Vector3(72f, 13.0f, -64f),
            new Vector3(44f, 13.0f,  12f),
            new Vector3(28f, 13.0f,  30f),
            new Vector3(GetRiverCenterX(22f) + 16f, GetRiverBaseSurfaceY(22f) + 1.05f, 22f)
        };

        private static readonly Vector3[] UpperCrossWestWaypoints =
        {
            new Vector3(GetRiverCenterX(22f) - 16f, GetRiverBaseSurfaceY(22f) + 1.05f, 22f),
            new Vector3(-38f, 14.8f, 26f),
            new Vector3(-75f, 16.5f, 35f)
        };

        private static readonly Vector3[] LowRoadEastBridgeWaypoints =
        {
            new Vector3(96f, 13.0f, -76f),
            new Vector3(46f, 10.6f, -75f),
            new Vector3(GetRiverCenterX(-72f) + 14.5f, GetRiverBaseSurfaceY(-72f) + 0.70f, -72f)
        };

        private static readonly Vector3[] LowRoadWestBridgeWaypoints =
        {
            new Vector3(GetRiverCenterX(-72f) - 14.5f, GetRiverBaseSurfaceY(-72f) + 0.70f, -72f),
            new Vector3(-50f, LowRoadFloodBedY, -72f),
            new Vector3(-78f, 10.8f, -58f)
        };

        // Pre-defined Mountain Lake Switchback waypoints + target trail altitudes (open alpine ridge, <= 12.5 deg, > 180m)
        public static readonly Vector3[] MountainLakeSwitchbackWaypoints =
        {
            new Vector3(88f,  20.5f, 102f), // Celebration Plaza exit
            new Vector3(136f, 24.8f, 116f), // East Switchback 1
            new Vector3(148f, 29.8f, 146f), // East Switchback 2 (wide turn above tributary)
            new Vector3(132f, 32.9f, 160f), // Round the north end of the tributary before turning west
            new Vector3(112f, 34.8f, 160f), // Upper Pine Ridge Switchback
            new Vector3(74f,  38.4f, 150f), // Highland Lake North-East Ridge Approach
            new Vector3(52f,  39.6f, 136f), // Highland Lake East Shore Rim
            new Vector3(44f,  39.6f, 122f), // Highland Lake East Shore Trailhead
            new Vector3(38f,  39.3f, 122f)  // Timber Dock Shore Step-on
        };

        public static readonly Vector3[] WaterGateSpurWaypoints =
        {
            new Vector3(44f, 39.6f, 122f), // Trailhead fork
            new Vector3(32f, 40.3f, 103f), // Lake Overlook bend
            new Vector3(14f, 40.4f,  94f)  // Water Gate Overlook & Mechanism
        };

        public static float GetRiverCenterX(float z)
        {
            float dz = z - 56f;
            return 18f * Mathf.Sin(dz * 0.0185f) + 6f * Mathf.Sin(dz * 0.044f);
        }

        public static float GetRiverHalfWidth(float z)
        {
            float poolWiden = Mathf.Exp(-Mathf.Pow((z - 56f) / 14f, 2f)) * 7f;
            float downWiden = Mathf.Clamp01((56f - z) / 380f) * 7.0f;
            return 10.5f + poolWiden + downWiden;
        }

        public static float GetRiverBedY(float z)
        {
            float tDown = Mathf.Clamp01((56f - z) / 316f);
            float baseBed = Mathf.Lerp(10.6f, 4.0f, tDown);
            if (z < -260f)
            {
                float ext = Mathf.Clamp01((-260f - z) / 190f);
                baseBed -= ext * 1.85f;
            }
            return baseBed;
        }

        public static float GetRiverBaseSurfaceY(float z)
        {
            return GetRiverBedY(z) + 2.45f;
        }

        public static float GetTributaryCenterX(float z)
        {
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


        public const float NorthLimit = HalfSize + 96f;

        // Match the original rim exactly, then open into a high pass between two ridges.
        public static float NorthernPass(float x, float z, float rim)
        {
            float d = z - HalfSize;
            float saddle = Mathf.Abs(x - 62f * Mathf.Sin(d * 0.014f));
            float mass = SmoothStep(18f, 134f, saddle);
            float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(8f + x * 0.015f, z * 0.018f) - 1f);
            float finePeak = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(41f + x * 0.032f, 17f + z * 0.026f) - 1f);
            float undulation = 14f * Mathf.Sin(x * 0.019f + 0.8f) + finePeak * 22f;
            return Mathf.Lerp(rim, 96f + undulation * SmoothStep(0, 48, d) + mass * (38f + ridge * 58f), SmoothStep(0, 96, d));
        }

        // A winding cirque replaces the old 144 m hard cap. Preserve all authored switchbacks.
        internal const float AlpineStart = 133f;

        // Carve shallow gullies and leave projecting ribs below the retaining berm.
        // The water gate, the gorge itself and both stream beds retain authored levels.
        internal static float GorgeShoulder(float x,float z,float height)
        {
            if(z<=65 || z>=92 || Mathf.Abs(x)<=13 || Mathf.Abs(x)>=75) return height;
            float mask=SmoothStep(65,73,z)*(1-SmoothStep(86,92,z))
                *SmoothStep(13,21,Mathf.Abs(x))*(1-SmoothStep(56,75,Mathf.Abs(x)))
                *SmoothStep(9,17,Mathf.Abs(x-GetTributaryCenterX(z)))
                *SmoothStep(17,25,height);
            if(mask<=0) return height;
            float bend=x+.23f*z+1.6f*Mathf.Sin(z*.34f+x*.09f);
            float rib=Mathf.PerlinNoise(37+bend*.147f,20+z*.045f);
            float seam=Mathf.Abs(Mathf.Sin(height*1.13f+.18f*x+rib*3));
            float bench=SmoothStep(.22f,.81f,seam)-.5f;
            return height+mask*((rib-.5f)*7.6f+bench*1.15f);
        }

        internal static float SculptAlpine(float x, float z, float original)
        {
            if (z <= AlpineStart || original <= 42f) return original;
            float blend = SmoothStep(165, 200, z) * SmoothStep(42, 62, original);
            float warpedX = x + 19 * Mathf.Sin(z * 0.035f) + 11 * Mathf.Sin(z * 0.083f);
            float divide = Mathf.Abs(warpedX + 24);
            float shoulder = SmoothStep(12, 124, divide);
            float crest = 1f - Mathf.Abs(2 * Mathf.PerlinNoise(warpedX * 0.009f + 12, z * 0.012f) - 1f);
            float scree = Mathf.PerlinNoise(x * 0.053f + 20, z * 0.047f) - 0.5f;
            float peaks = 72 * Gaussian2D(x,z,-158,307,73,67)
                        + 87 * Gaussian2D(x,z,126,358,76,82)
                        + 53 * Gaussian2D(x,z,-315,400,61,83);
            float rise = SmoothStep(163, 300, z + 16 * (crest - 0.5f));
            float basin = 43 + 49 * rise + shoulder * (12 + 33 * rise);
            float relief = shoulder * (peaks + crest * crest * 34 + scree * 12);
            float shaped = basin + relief + (original - 100) * 0.18f;
            float height = Mathf.Lerp(original, shaped, blend);

            // The baked basin rises almost vertically along the same latitude. Cut
            // through the rim at two saddles, keeping the lake bed and trails fixed.
            float apron = SmoothStep(AlpineStart, 161, z) * SmoothStep(42, 58, original);
            float bend = 9f * Mathf.Sin(z*.073f) + 4f * Mathf.Sin(z*.147f);
            float inlet = Gaussian2D(x+bend,z,-28,174,24,21)
                        + .78f*Gaussian2D(x-bend,z,56,179,16,25);
            float cut = Mathf.Min(29f*inlet, Mathf.Max(0,height-44)*.81f);

            // Long branching gullies, then narrow ribs and ledges on their flanks.
            // Evaluate in world space so neighbouring tiles share their seam.
            float u = x + bend + 6f*Mathf.Sin(x*.084f+z*.061f);
            float drainage = Mathf.PerlinNoise(u*.036f+18,z*.014f+9);
            float ravine = 1-SmoothStep(.015f,.19f,Mathf.Abs(drainage-.49f));
            float ribs = 1-Mathf.Abs(2*Mathf.PerlinNoise(u*.099f+33,z*.044f)-1);
            float weathering = Mathf.PerlinNoise(x*.25f+12,z*.23f+8)-.5f;
            float rock = SmoothStep(43,76,height-cut);
            float reliefDetail = (drainage-.45f)*13 - ravine*7 + (ribs*ribs-.53f)*4.1f
                               + weathering*2.4f;
            float upper = SmoothStep(190,255,z);
            float detail = Mathf.Lerp(reliefDetail, .16f*reliefDetail + 2.4f*weathering,upper);
            return height + apron*(rock*detail-cut);
        }

        public static float HamletGrade(float x,float z,float ground)
        {
            bool mill = x<0;
            float dx=Mathf.Abs(x-(mill ? -122 : 109));
            float dz=Mathf.Abs(z-(mill ? -159 : -124));
            float amount=(1-SmoothStep(17,23,dx))*(1-SmoothStep(12,19,dz));
            return Mathf.Lerp(ground,mill?23.8f:13.65f,amount);
        }

        public static float SampleHeight(float x, float z)
        {
            // The entire north mesh is cached, including the unsculpted shore and
            // switchbacks. Sampling the analytic curve there can miss triangle edges.
            if (z >= 0 && LivingValley.HasPass) return LivingValley.Ground(x,z);
            // 1. Broad valley north-to-south gradient
            float tNorth = Mathf.InverseLerp(-450f, 450f, z);
            float h = Mathf.Lerp(5.8f, 24.0f, tNorth);

            // Broad glacial valley bowl rising gently into forested foothills & distant flanking ridges
            float absX = Mathf.Abs(x);
            h += Mathf.Pow(Mathf.Clamp01((absX - 75f) / 365f), 1.9f) * 52f;

            // Eroded rolling terrain fBM + drainage gullies (replaces smooth plastic bumps)
            float nLow = Mathf.PerlinNoise(x * 0.0072f + 13.7f, z * 0.0072f + 29.3f);
            float nMid = Mathf.PerlinNoise(x * 0.024f + 71.1f, z * 0.024f + 5.9f);
            float nFine = Mathf.PerlinNoise(x * 0.068f + 112.4f, z * 0.068f + 43.2f);
            float ridgeErode = 1f - Mathf.Abs(nMid * 2f - 1f);
            h += (nLow - 0.45f) * 9.5f + ridgeErode * 2.8f + (nFine - 0.5f) * 1.05f;

            // 2. Northern Alpine Mountain Range & Highland Bench (Z > +84, naturally noise-warped outside lake spillway dam)
            float outsideLakeWeight = SmoothStep(24f, 48f, Mathf.Abs(x + 6f));
            float shelfWarp = ((nLow - 0.5f) * 38.0f + (nMid - 0.5f) * 16.0f) * outsideLakeWeight;
            float mountainRamp = SmoothStep(86f, 225f, z + shelfWarp * 0.55f);
            float benchShelf = SmoothStep(84f, 112f, z + shelfWarp) * 22.0f;
            h += benchShelf;

            if (mountainRamp > 0.001f)
            {
                float r1 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.010f + 4.2f, z * 0.010f + 9.1f) * 2f - 1f);
                float r2 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.023f + 19.4f, z * 0.023f + 3.7f) * 2f - 1f);
                float r3 = Mathf.PerlinNoise(x * 0.052f + 41.2f, z * 0.052f + 17.8f);
                float ridgeComplex = (r1 * r1 * 34f + r2 * r2 * 15f + r3 * 6.5f);

                // Dramatic Real USGS 3DEP Grand Teton alpine ridges & cirques outside the central navigable basin
                float demNorm = SampleUsgs3DepNorm(x, z);
                float demRampZ = SmoothStep(148f, 260f, z);
                float demRampX = SmoothStep(175f, 330f, absX) * (0.35f + 0.65f * SmoothStep(-260f, 160f, z));
                float demMask = Mathf.Clamp01(Mathf.Max(demRampZ, demRampX * 0.85f));
                float tetonRelief = (Mathf.Pow(demNorm, 1.06f) * 96f + ridgeComplex * 0.68f) * demMask;

                float peakWest = Gaussian2D(x, z, -245f, 305f, 118f, 92f) * 32f * (0.74f + 0.44f * r1);
                float peakCenter = Gaussian2D(x, z, -12f, 325f, 130f, 96f) * 36f * (0.76f + 0.44f * r2);
                float peakEast = Gaussian2D(x, z, 238f, 302f, 118f, 92f) * 30f * (0.74f + 0.44f * r1);
                float midPeakNW = Gaussian2D(x, z, -165f, 220f, 75f, 52f) * 20f * (0.75f + 0.35f * r2);
                float sideWest = Gaussian2D(x, z, -365f, 135f, 88f, 175f) * 26f * (0.78f + 0.36f * r2);
                float sideEast = Gaussian2D(x, z, 365f, 135f, 88f, 175f) * 24f * (0.78f + 0.36f * r1);

                h += (20f + ridgeComplex * 0.6f) * mountainRamp + tetonRelief + peakWest + peakCenter + peakEast + midPeakNW + sideWest + sideEast;
            }

            // Outer flanking valley foothills sculpted with USGS 3DEP micro-ridge variation along [-450, +450] X borders
            float farRimDem = SampleUsgs3DepNorm(x, z);
            float farWestRim = SmoothStep(220f, 448f, -x) * (26f + 42f * farRimDem) * (0.55f + 0.45f * SmoothStep(-440f, -60f, z));
            float farEastRim = SmoothStep(220f, 448f, x) * (24f + 40f * farRimDem) * (0.55f + 0.45f * SmoothStep(-440f, -60f, z));
            h += farWestRim + farEastRim;

            // 3. Landmark Plateaus flattened cleanly before waterways & switchback trails
            h = FlattenPlateau(h, x, z, SettlementCenter.x, SettlementCenter.y, 40f, 60f, 13.0f);
            h = FlattenPlateau(h, x, z, WindmillHillCenter.x, WindmillHillCenter.y, 18f, 38f, 25.0f);
            h = FlattenPlateau(h, x, z, WatermillCenter.x, WatermillCenter.y, 12f, 24f, 13.0f);
            h = FlattenPlateau(h, x, z, CampsiteCenter.x, CampsiteCenter.y, 16f, 30f, 16.5f);
            h = FlattenPlateau(h, x, z, CelebrationCenter.x, CelebrationCenter.y, 16f, 28f, 20.5f);
            h = FlattenPlateau(h, x, z, 115f, 25f, 26f, 58f, 15.8f, 0.55f);

            // 4. Carve Organic Highland Lake Tarn & Spillway Gorge (Region B & C)
            float lakeEllipse = SampleLakeOrganicFactor(x, z);
            if (lakeEllipse < 1.38f)
            {
                float lakeMask = 1f - SmoothStep(0.68f, 1.35f, lakeEllipse);
                h = Mathf.Lerp(h, 32.8f, lakeMask);
            }

            // Natural South Earthen Retaining Berm framing Highland Lake outside the central WaterGate spillway notch
            if (z >= 88f && z <= 105f && x >= -78f && x <= 36f && Mathf.Abs(x) > 5.0f)
            {
                float bermZ = 1f - SmoothStep(2.5f, 8.5f, Mathf.Abs(z - 96.5f));
                float bermX = (1f - SmoothStep(48f, 64f, Mathf.Abs(x + 18f))) * SmoothStep(5.0f, 11.5f, Mathf.Abs(x));
                float bermMask = bermZ * bermX;
                h = Mathf.Max(h, Mathf.Lerp(h, 41.6f, bermMask));
            }

            if (z >= 84f && z <= 104f && Mathf.Abs(x) < 12f)
            {
                float notchMask = (1f - SmoothStep(3.5f, 11.5f, Mathf.Abs(x))) *
                                  (1f - SmoothStep(4f, 10f, Mathf.Abs(z - 92f)));
                h = Mathf.Lerp(h, 38.6f, notchMask * 0.92f);
            }

            if (z >= 52f && z <= 91f)
            {
                float gorgeHalfW = Mathf.Lerp(14f, 6.5f, Mathf.InverseLerp(54f, 90f, z));
                float dX = Mathf.Abs(x);
                if (dX < gorgeHalfW + 10f)
                {
                    float gMask = 1f - SmoothStep(gorgeHalfW * 0.55f, gorgeHalfW + 9f, dX);
                    float tDrop = Mathf.InverseLerp(56f, 90f, z);
                    float ledge = Mathf.Sin(tDrop * Mathf.PI * 3f) * 0.65f * tDrop;
                    float chuteY = Mathf.Lerp(10.6f, 38.5f, Mathf.Pow(tDrop, 1.60f)) + ledge;
                    h = Mathf.Lerp(h, chuteY, gMask);
                }
            }

            // 5. Carve Main River Channel (all the way down to southern exit Z = -448)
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

            // 6. Carve NE Tributary Ravine & Creek Bed (Z in [36, 158])
            if (z >= 36f && z <= 158f)
            {
                float tx = GetTributaryCenterX(z);
                float dt = Mathf.Abs(x - tx);
                if (dt < 28f)
                {
                    float tNorm = Mathf.InverseLerp(42f, 155f, z);
                    float tribWaterY = Mathf.Lerp(13.0f, 36.8f, tNorm);
                    float bedFloor = tribWaterY - 1.55f;
                    float bedCore = 1f - SmoothStep(3.4f, 8.8f, dt);
                    float bankSlope = 1f - SmoothStep(7.5f, 26f, dt);
                    float zFeather = SmoothStep(36f, 44f, z) * (1f - SmoothStep(148f, 158f, z));
                    h = Mathf.Lerp(h, Mathf.Min(h, tribWaterY + 5.2f), bankSlope * 0.72f * zFeather);
                    h = Mathf.Lerp(h, bedFloor, bedCore * 0.98f * zFeather);
                }
            }

            // 7. Carve Low Flood-Prone Road Depression & Drainage Channel
            float lowRoadDist = Vector2.Distance(new Vector2(x, z), LowRoadFloodCenter);
            if (lowRoadDist < 36f)
            {
                float lrMask = 1f - SmoothStep(12f, 35f, lowRoadDist);
                h = Mathf.Lerp(h, LowRoadFloodBedY, lrMask);
            }

            float drainDist = DistanceToSegment(
                new Vector2(x, z),
                new Vector2(-68f, -52f),
                new Vector2(GetRiverCenterX(-78f) - 4f, -78f));
            if (drainDist < 8f)
            {
                float dMask = 1f - SmoothStep(2.0f, 7.8f, drainDist);
                h = Mathf.Lerp(h, Mathf.Min(h, 7.1f), dMask * 0.72f);
            }

            // 8. Carve Walkable & Rideable <= 14 deg Trails, Bridges & Switchbacks
            float hPreSwitch = h;
            h = CarvePolylineCorridor(h, x, z, MountainLakeSwitchbackWaypoints, innerWidth: 4.5f, outerWidth: 26.0f);
            if (x < 37.5f && lakeEllipse < 0.95f)
            {
                float lakeShoreProtect = SmoothStep(33.8f, 37.4f, x) * SmoothStep(0.80f, 0.95f, lakeEllipse);
                h = Mathf.Lerp(hPreSwitch, h, lakeShoreProtect);
            }
            h = CarvePolylineCorridor(h, x, z, WaterGateSpurWaypoints, innerWidth: 3.0f, outerWidth: 8.0f);
            h = CarvePolylineCorridor(h, x, z, EastValleyTrailWaypoints, innerWidth: 3.2f, outerWidth: 8.5f);
            h = CarvePolylineCorridor(h, x, z, RiverDockSpurWaypoints, innerWidth: 3.2f, outerWidth: 8.5f);
            h = CarvePolylineCorridor(h, x, z, WindmillAndBypassWestWaypoints, innerWidth: 4.0f, outerWidth: 10.5f);
            h = CarvePolylineCorridor(h, x, z, SouthBypassEastWaypoints, innerWidth: 3.2f, outerWidth: 8.5f);
            h = CarvePolylineCorridor(h, x, z, SouthBypassWestWaypoints, innerWidth: 3.2f, outerWidth: 8.5f);
            h = CarvePolylineCorridor(h, x, z, UpperCrossEastWaypoints, innerWidth: 3.0f, outerWidth: 8.0f);
            h = CarvePolylineCorridor(h, x, z, UpperCrossWestWaypoints, innerWidth: 3.0f, outerWidth: 8.0f);
            h = CarvePolylineCorridor(h, x, z, LowRoadEastBridgeWaypoints, innerWidth: 3.0f, outerWidth: 8.0f);
            h = CarvePolylineCorridor(h, x, z, LowRoadWestBridgeWaypoints, innerWidth: 3.0f, outerWidth: 8.0f);

            // Smooth Lower River Dock approach on East bank around RiverDockEntryXZ (3.5, -38) without digging a bluff crater
            float dDock = Vector2.Distance(new Vector2(x, z), RiverDockEntryXZ);
            if (dDock < 7.5f && x >= -1.0f)
            {
                float dockTargetY = GetRiverBaseSurfaceY(RiverDockEntryXZ.y) + 0.48f;
                float dockBlend = (1f - SmoothStep(2.2f, 7.5f, dDock)) * 0.72f;
                h = Mathf.Lerp(h, Mathf.Max(h - 0.8f, dockTargetY), dockBlend);
            }

            // 9. Standard valley road smoothing outside riverbeds
            float rDist = GetRoadDistance(x, z);
            if (rDist < 7.5f)
            {
                float riverX = GetRiverCenterX(z);
                if (Mathf.Abs(x - riverX) > GetRiverHalfWidth(z) + 2f)
                {
                    float roadBlend = (1f - SmoothStep(2.6f, 7.5f, rDist)) * 0.45f;
                    float smoothRef = SampleRawRoadNeighbor(x, z, h);
                    h = Mathf.Lerp(h, smoothRef, roadBlend);
                }
            }

            if(LivingValley.HasPass && z < -100 && z > -185) h=HamletGrade(x,z,h);
            return Mathf.Clamp(h, 0.5f, MaxHeight - 1f);
        }

        private static float CarvePolylineCorridor(float currentH, float x, float z, Vector3[] pts, float innerWidth, float outerWidth)
        {
            if (pts == null || pts.Length < 2) return currentH;

            float bestDist = float.MaxValue;
            float bestTargetY = currentH;

            var p = new Vector2(x, z);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                var a2 = new Vector2(pts[i].x, pts[i].z);
                var b2 = new Vector2(pts[i + 1].x, pts[i + 1].z);
                Vector2 ab = b2 - a2;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a2, ab) / lenSq) : 0f;
                float d = Vector2.Distance(p, a2 + ab * t);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestTargetY = Mathf.Lerp(pts[i].y, pts[i + 1].y, t);
                }
            }

            if (bestDist >= outerWidth) return currentH;
            float blend = 1f - SmoothStep(innerWidth, outerWidth, bestDist);
            return Mathf.Lerp(currentH, bestTargetY, blend);
        }

        private static float SampleRawRoadNeighbor(float x, float z, float centerH)
        {
            float dLow = Vector2.Distance(new Vector2(x, z), LowRoadFloodCenter);
            if (dLow < 17.5f)
            {
                float smoothMask = 1f - SmoothStep(7.5f, 17.5f, dLow);
                return Mathf.Lerp(centerH, Mathf.Min(centerH, LowRoadFloodBedY + 0.15f), smoothMask);
            }
            return centerH;
        }

        /// <summary>
        /// Distance in XZ meters to the nearest valley road or mountain trail polyline.
        /// Used for gravel/dirt splat painting, clearing tree placement, and navigation checks.
        /// </summary>
        public static float GetRoadDistance(float x, float z)
        {
            float rx = x + (Mathf.PerlinNoise(x * 0.032f + 3.1f, z * 0.032f + 7.4f) - 0.5f) * 2.4f;
            float rz = z + (Mathf.PerlinNoise(x * 0.032f + 19.2f, z * 0.032f + 1.8f) - 0.5f) * 2.4f;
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

            // Upper Cross-Valley Road (Watermill & Stone Bridge -> Campsite)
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

            // Windmill spur + South Flood Bypass bridge spur
            dMin = Mathf.Min(dMin, DistanceToSegment(p, new Vector2(-78f, -58f), new Vector2(-106f, -102f)));
            dMin = Mathf.Min(dMin, DistanceToSegment(p, new Vector2(-106f, -102f), WindmillHillCenter + new Vector2(8f, 8f)));
            dMin = Mathf.Min(dMin, DistanceToSegment(p, WindmillHillCenter + new Vector2(14f, 4f), new Vector2(GetRiverCenterX(-122f) - 18f, -122f)));
            dMin = Mathf.Min(dMin, DistanceToSegment(p, new Vector2(GetRiverCenterX(-122f) + 18f, -122f), SettlementCenter + new Vector2(-12f, -16f)));

            // River Dock spur
            dMin = Mathf.Min(dMin, DistanceToSegment(p, new Vector2(72f, -64f), RiverDockEntryXZ));

            // Exact Switchback Trail & Water Gate Spur (un-warped to match carved corridor precisely)
            var rawP = new Vector2(x, z);
            for (int i = 0; i < MountainLakeSwitchbackWaypoints.Length - 1; i++)
            {
                dMin = Mathf.Min(dMin, DistanceToSegment(rawP,
                    new Vector2(MountainLakeSwitchbackWaypoints[i].x, MountainLakeSwitchbackWaypoints[i].z),
                    new Vector2(MountainLakeSwitchbackWaypoints[i + 1].x, MountainLakeSwitchbackWaypoints[i + 1].z)));
            }
            for (int i = 0; i < WaterGateSpurWaypoints.Length - 1; i++)
            {
                dMin = Mathf.Min(dMin, DistanceToSegment(rawP,
                    new Vector2(WaterGateSpurWaypoints[i].x, WaterGateSpurWaypoints[i].z),
                    new Vector2(WaterGateSpurWaypoints[i + 1].x, WaterGateSpurWaypoints[i + 1].z)));
            }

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

            if (z >= 52f && z <= 153f)
            {
                float tx = GetTributaryCenterX(z);
                if (Mathf.Abs(x - tx) < 2.8f)
                {
                    waterSurfaceY = SampleHeight(tx, z) + 0.30f;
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
