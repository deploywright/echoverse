using System;
using UnityEngine;

namespace Echoverse.World
{
    public enum WorldRegionId
    {
        A_MountainRange = 0,
        B_HighlandLake = 1,
        C_WaterfallAndStreams = 2,
        D_Forest = 3,
        E_Meadow = 4,
        F_RiverBasin = 5,
        G_RoadsAndBridges = 6,
        H_WindmillHill = 7,
        I_WatermillAndGate = 8,
        J_RuralSettlement = 9,
        K_Campsite = 10,
        L_CelebrationArea = 11
    }

    [Serializable]
    public sealed class WorldRegionInfo
    {
        public WorldRegionId Id;
        public string Code;
        public string Name;
        public string Description;
        public Vector2 CenterXZ;
        public float Radius;
        public Echoverse.Core.ZoneId MappedLegacyZone;
    }

    public static class WorldRegionCatalog
    {
        public const int RegionCount = 12;

        private static readonly WorldRegionInfo[] Regions =
        {
            new WorldRegionInfo
            {
                Id = WorldRegionId.A_MountainRange, Code = "Region A", Name = "Mountain Range",
                Description = "Highland alpine peaks, snow line ridges, rocky escarpments, and loose rockfall chutes.",
                CenterXZ = new Vector2(-10f, 215f), Radius = 110f, MappedLegacyZone = Echoverse.Core.ZoneId.Z01_UpstreamHill
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.B_HighlandLake, Code = "Region B", Name = "Highland Lake",
                Description = "Upper mountain reservoir storing snowmelt and rainfall behind a gated rocky outlet.",
                CenterXZ = new Vector2(-15f, 128f), Radius = 65f, MappedLegacyZone = Echoverse.Core.ZoneId.Z01_UpstreamHill
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.C_WaterfallAndStreams, Code = "Region C", Name = "Waterfall & Streams",
                Description = "Main plunging waterfall, rocky plunge pool, mist gorge, and northeast alpine tributary stream.",
                CenterXZ = new Vector2(0f, 70f), Radius = 45f, MappedLegacyZone = Echoverse.Core.ZoneId.Z05_River
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.D_Forest, Code = "Region D", Name = "Forest",
                Description = "Multi-species Pine, Birch, and Oak woodland with ferns, breakable branches, fallable trees, and wildlife cover.",
                CenterXZ = new Vector2(-115f, 25f), Radius = 80f, MappedLegacyZone = Echoverse.Core.ZoneId.Z02_ForestSlope
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.E_Meadow, Code = "Region E", Name = "Meadow",
                Description = "Rolling east-central wildflower grassland with grass tufts, bees/butterflies, and grazing deer.",
                CenterXZ = new Vector2(115f, 25f), Radius = 65f, MappedLegacyZone = Echoverse.Core.ZoneId.Z02_ForestSlope
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.F_RiverBasin, Code = "Region F", Name = "River Basin",
                Description = "Broad meandering valley river with wooden pier docks, floating rowboats/rafts, fish schools, and bank reeds.",
                CenterXZ = new Vector2(-6f, -32f), Radius = 60f, MappedLegacyZone = Echoverse.Core.ZoneId.Z05_River
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.G_RoadsAndBridges, Code = "Region G", Name = "Roads & Bridges",
                Description = "Dirt valley roads, timber and stone bridges, and flood-prone low road depression with drainage culvert.",
                CenterXZ = new Vector2(-42f, -72f), Radius = 55f, MappedLegacyZone = Echoverse.Core.ZoneId.Z03_LowRoad
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.H_WindmillHill, Code = "Region H", Name = "Windmill Hill",
                Description = "Elevated southwest windy ridge crowned by a rotating timber windmill, flag, and wind chimes.",
                CenterXZ = new Vector2(-125f, -135f), Radius = 45f, MappedLegacyZone = Echoverse.Core.ZoneId.Z01_UpstreamHill
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.I_WatermillAndGate, Code = "Region I", Name = "Watermill & Gate",
                Description = "Swift millrace driving the waterwheel alongside the upstream lake sluice gate controlling valley flow.",
                CenterXZ = new Vector2(16f, 40f), Radius = 42f, MappedLegacyZone = Echoverse.Core.ZoneId.Z04_DrainageChannel
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.J_RuralSettlement, Code = "Region J", Name = "Rural Settlement",
                Description = "Valley village with cottages, inn, blacksmith, bell tower, well, shutters, chimney smoke, and street lanterns.",
                CenterXZ = new Vector2(96f, -76f), Radius = 62f, MappedLegacyZone = Echoverse.Core.ZoneId.Z03_LowRoad
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.K_Campsite, Code = "Region K", Name = "Campsite",
                Description = "Lakeside clearing featuring tents, an exposed stone fire pit, a sheltered gazebo hearth, and firewood piles.",
                CenterXZ = new Vector2(-75f, 35f), Radius = 36f, MappedLegacyZone = Echoverse.Core.ZoneId.Z02_ForestSlope
            },
            new WorldRegionInfo
            {
                Id = WorldRegionId.L_CelebrationArea, Code = "Region L", Name = "Event & Celebration Area",
                Description = "Scenic amphitheater plaza overlooking the lake and waterfall for fireworks, lanterns, music reactivity, and aurora.",
                CenterXZ = new Vector2(88f, 102f), Radius = 48f, MappedLegacyZone = Echoverse.Core.ZoneId.Z05_River
            }
        };

        public static WorldRegionInfo Get(WorldRegionId id) => Regions[(int)id];
        public static WorldRegionInfo[] All => Regions;

        public static WorldRegionId FindNearest(Vector3 worldPos)
        {
            var xz = new Vector2(worldPos.x, worldPos.z);
            WorldRegionId best = WorldRegionId.F_RiverBasin;
            float bestScore = float.MaxValue;
            for (int i = 0; i < Regions.Length; i++)
            {
                float d = Vector2.Distance(xz, Regions[i].CenterXZ) / Mathf.Max(1f, Regions[i].Radius);
                if (d < bestScore)
                {
                    bestScore = d;
                    best = Regions[i].Id;
                }
            }
            return best;
        }
    }
}
