namespace Echoverse.Core
{
    public enum ZoneId
    {
        Z01_UpstreamHill = 0,
        Z02_ForestSlope = 1,
        Z03_LowRoad = 2,
        Z04_DrainageChannel = 3,
        Z05_River = 4
    }

    public enum ObstructionCause
    {
        None = 0,
        Manual = 1,
        DebrisImpact = 2,
        WindAndRunoff = 3
    }

    public static class ZoneMetadata
    {
        public const int ZoneCount = 5;

        public static string GetCode(ZoneId id) => id switch
        {
            ZoneId.Z01_UpstreamHill => "Z01",
            ZoneId.Z02_ForestSlope => "Z02",
            ZoneId.Z03_LowRoad => "Z03",
            ZoneId.Z04_DrainageChannel => "Z04",
            ZoneId.Z05_River => "Z05",
            _ => "Z00"
        };

        public static string GetDisplayName(ZoneId id) => id switch
        {
            ZoneId.Z01_UpstreamHill => "Z01 — Upstream Hill",
            ZoneId.Z02_ForestSlope => "Z02 — Forest Slope",
            ZoneId.Z03_LowRoad => "Z03 — Low Road",
            ZoneId.Z04_DrainageChannel => "Z04 — Drainage Channel",
            ZoneId.Z05_River => "Z05 — River",
            _ => id.ToString()
        };

        public static string GetShortName(ZoneId id) => id switch
        {
            ZoneId.Z01_UpstreamHill => "Upstream Hill",
            ZoneId.Z02_ForestSlope => "Forest Slope",
            ZoneId.Z03_LowRoad => "Low Road",
            ZoneId.Z04_DrainageChannel => "Drainage Channel",
            ZoneId.Z05_River => "River",
            _ => id.ToString()
        };

        public static string GetPurpose(ZoneId id) => id switch
        {
            ZoneId.Z01_UpstreamHill => "Elevated terrain and primary rainfall collection",
            ZoneId.Z02_ForestSlope => "Vegetation canopy, soil retention and hillslope runoff",
            ZoneId.Z03_LowRoad => "Low-elevation dirt road, susceptible to mud and flooding",
            ZoneId.Z04_DrainageChannel => "Stormwater transport culvert and drainage bottleneck",
            ZoneId.Z05_River => "Downstream water collection and external valley outflow",
            _ => string.Empty
        };
    }
}
