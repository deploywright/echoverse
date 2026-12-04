# Echoverse — World Design, Topology & Connected Navigation Architecture

## 1. Expanded `900m x 900m` Natural Valley Reconstruction
`Assets/Echoverse/Scripts/World/WorldTopology.cs` expands the analytical valley bounds from `600m x 600m` to **`900m x 900m` (`X, Z in [-450, +450]`, `MaxHeight = 145m`)** with multi-octave eroded alpine ridges, cirques, undulating meadows, forested flanks extending to `±440m`, and continuous southern river drainage down to `Z = -438m`.

All 12 core landmarks (`WorldRegionCatalog.All`) retain stable regional identities and physical heights:
- **Region A (`Mountain Range`):** High northern peaks (`115–140m`) with glacial rockfall chutes and Poly Haven `Rock_AlpineCliff_A` formations.
- **Region B (`Highland Lake`):** Glacial tarn (`(-15, 128)`, resting water `Y = 39.2m`, bed `32.8m`) previously isolated behind steep cliffs, now directly connected via a walkable/rideable switchback corridor (`HighlandLakeTrailheadXZ (44, 122)`, `HighlandLakeDockEntryXZ (38, 122)`), walkable East Shore Timber Dock, and moored `Boat_PlayableLake (29, 121.5)`.
- **Region C–L:** Cascade Waterfall (`(0, 90)` -> `(0, 56)`), Forest (`Tree_ConiferTall`, `Tree_FirMid`, `Tree_PineYoung`, `Tree_Broadleaf`, `Shrub_Valley`), Meadow, River Basin (`Boat_PlayableRiver` at `(12, -39)` off Dock `(21, -38)`), Flood-Prone Low Road (`(-48, -72)`), Windmill Hill (`(-125, -135)`), Watermill & Gate (`(0, 92)` / `(20, 40)`), Rural Settlement (`(96, -76)`), Campsite (`(-75, 35)`), and Celebration Plaza (`(88, 102)`).

---

## 2. Connected Trail Network (`WorldRouteGraph.cs`)
Every landmark is connected across `7` verified traversable routes audited continuously at `2.0m` step intervals:

| Route ID | From -> To | Measured Length | Measured Max Slope (`AuditGate2Routes`) | Purpose |
|---|---|---|---|---|
| `Settlement_To_Meadow_And_Celebration` | Rural Settlement -> Celebration Plaza | `188.5 m` | `7.07 deg` | Main eastern valley artery |
| `Mountain_Lake_Switchback_Trail` | Celebration Plaza -> Highland Lake Dock | `223.3 m` | `12.51 deg` | Resolves Highland Lake isolation (`<= 16 deg` spec) |
| `Highland_Lake_Shore_To_WaterGate` | Lake Trailhead -> Water Gate Overlook | `42.6 m` | `1.78 deg` | Direct upper access to Lake Sluice Gate |
| `Settlement_To_Watermill_And_Campsite` | Settlement -> Stone Bridge -> Campsite | `211.6 m` | `11.81 deg` | Upper cross-river flood-safe corridor |
| `Settlement_To_LowRoad_And_Windmill` | Settlement -> Timber Bridge -> Low Road -> Windmill | `256.9 m` | `23.16 deg` | Main western road traversing Low Road basin |
| `Alternate_Flood_Bypass_South` | Windmill Hill -> South Timber Bridge -> Settlement | `222.5 m` | `9.98 deg` | All-weather bypass around flooded Low Road |
| `Settlement_To_River_Dock` | Rural Settlement -> Lower River Dock | `57.3 m` | `3.65 deg` | Direct explorer path to River Boat |

**Key Engineering Design Decision:**
- Vegetation placement in `EchoverseValleyBuilder.BuildRegionD_Forest` enforces `WorldTopology.GetRoadDistance(x, z) >= 7.5f`, keeping tree trunks (`CapsuleCollider` only, non-colliding foliage) completely outside walkable & horse-riding corridors.
- Both `Mountain_Lake_Switchback_Trail` and `WaterGateSpurWaypoints` are carved directly into `WorldTopology.SampleHeight(x, z)` via `CarvePolylineCorridor(...)`, ensuring physical terrain elevation slopes smoothly without cliff steps.
