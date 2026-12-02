# Echoverse World Engine — System Architecture

## Overview
Echoverse has been expanded from a five-zone prototype into a cohesive ~600m × 600m (`X ∈ [-300, +300]`, `Z ∈ [-300, +300]`, `Y ∈ [0, 120]`) mountain valley simulation engine built on Unity `6000.3.29f1` and URP `17.3.0`.

All external 3D models, PBR texture maps, HDRIs, and CC0 audio tracks are normalized into grounded meter-scale prefabs (`Assets/Echoverse/Prefabs/`) and documented in [`ASSET_MANIFEST.md`](ASSET_MANIFEST.md).

---

## Core Architectural Layers

### 1. Deterministic Simulation & World State (`Assets/Echoverse/Scripts/World/`)
- **`WorldTopology`**: Single analytical mathematical field defining mountain ridges, Highland Lake basin, waterfall cliff gorge, meandering main river centerline and width, northeast tributary stream, flattened settlement/windmill/watermill/campsite/celebration plateaus, low flood-prone road depression, and drainage channel.
- **`WorldRegionCatalog`**: Defines the **12 World Regions (A–L)** mapped spatially onto the terrain (`A Mountain Range`, `B Highland Lake`, `C Waterfall & Streams`, `D Forest`, `E Meadow`, `F River Basin`, `G Roads & Bridges`, `H Windmill Hill`, `I Watermill & Gate`, `J Rural Settlement`, `K Campsite`, `L Celebration Area`) plus legacy `ZoneId` Z01..Z05 mapping.
- **`WorldSimulationCore`**: Pure C#, frame-rate-independent fixed-step simulation model bridging `EnvironmentSimulationEngine` alongside all 16 world systems and maintaining an explicit mass-conserving hydrological ledger (`WaterBalance`: `InitialTotalVolume + TotalRainAndMeltInput == LakeStorageVolume + RiverStorageVolume + FloodBasinVolume + SoilAbsorbedVolume + OutflowVolume`).
- **`WorldCapabilityRegistry` & `WorldActionRequest`**: Data-driven schema registry discovering and validating every simulation mutation across all 16 systems with structured success/failure diagnostics (`UNKNOWN_CAPABILITY`, `INVALID_OPTION`, `INVALID_TARGET`, `INVALID_FIRE_TARGET`, etc.).
- **`WorldEngineHub` (`[DefaultExecutionOrder(-100)]`)**: Central coordinator stepping `WorldSimulationCore`, tracking object/region selection, dispatching events to subsystem MonoBehaviours, and exposing full snapshots + causal timeline records.
- **`InteractableWorldObject` & `ValleyInteractableRegistrar`**: Clickable 3D object tagging and live state inspection for hero mechanical assemblies, structures, trees, fires, watercraft, and wildlife.

### 2. Custom URP Shaders (`Assets/Echoverse/Shaders/`)
- **`EchoverseValleyTerrain.shader`**: Samples a baked 512×512 RGBA splat control map (`Grass004`, `Ground037`, `Gravel023`, `Rock058`), `Ground106` mud, `Snow006` snow, and `Asphalt033` charred burn ground, driven dynamically via global shader parameters (`_ValleyWetness`, `_ValleyMud`, `_ValleyPuddles`, `_ValleySnow`, `_ValleySnowLineY`, `_ValleyFrost`, `_ValleyDust`, `_ValleyAutumnLeaves`, `_ValleyBurnSpots[4]`).
- **`EchoverseValleyWater.shader`**: Flowing normal-rippled lake/river/waterfall surface shader blending wave motion, waterfall whitewater foam, musical accent highlights, and `Ice003` sub-zero surface ice freeze/thaw transitions.
- **`EchoverseValleySky.shader`**: Procedural sun/moon sky dome with dynamic horizon/zenith/storm blending, volumetric-look FBM drifting clouds, nocturnal starfield, lightning sky flashes, and Aurora Borealis curtains.

### 3. Modular 16-System Runtime Controllers (`Assets/Echoverse/Scripts/Systems/`)
| Systems | Controller | Responsibility |
|---|---|---|
| Weather, Hydrology, Terrain Mats, Temp/Seasons, Day/Night, Atmosphere | `ValleyEnvironmentVisualController` | Global terrain/water shader sync, lake/river/flood elevations, sun/moon lighting, sky gradients, fog, rain/snow/hail/mist/dust particles & ambience audio |
| Vegetation | `ValleyVegetationController` | Per-slot foliage material seasonal tinting (preserving bark), winter snow-variant mesh swaps, wind sway, autumn falling leaves, selectable fallable trees & breakable branches |
| Fire & Smoke | `FireAndSmokeController` | Exposed vs sheltered campfires, chimney hearths, brush spread, wind-bent smoke plumes, flickering lights, persistent ground burn rings |
| Wildlife | `WildlifeSimulationController` | Ground quadrupeds (Deer, Stag, Fox, Wolf), Stork/Parrot flocks, Fish schools, Meadow Bees, Night Fireflies with `Idle/Roam/Fly/Swim/Flee/SeekShelter/Return/Rest` state machine |
| Physical Events | `PhysicalEventsController` | Dynamic cliff & drainage rockfall Rigidbodies, dust bursts, persistent boulder debris & clear action |
| Structures, Mechanical & Objects | `StructuresAndMechanicalController` | Windmill rotor vs wind speed, Waterwheel vs river flow & ice, vertical sliding Water Gate sluice, Bell Tower swing + SFX, village doors/shutters, street lanterns & windows vs night/outage, local-water buoyant boats/rafts/logs, wind flags & wind chimes |
| Music Reactive | `MusicReactiveController` | Plays local CC0 audio at `1.0x`, computes real 256-bin FFT Bass/Mid/High/Energy & spectral-flux beat detection across 5 artistic profiles (`Calm`, `Epic`, `Mysterious`, `Celebration`, `Energetic`) isolated from weather/water |
| Special Events | `SpecialEventsController` | Composable Fireworks + flash/SFX, rising glowing Sky Lanterns, Festival banners & lights, Meteor Shower, Rainbow arc |
| Intelligent Camera | `ValleyCameraDirector` | 6 camera modes (`WorldOverview`, `FreeFly`, `RegionInspection`, `GroundExploration`, `EventCinematography` with priority cooldown & override, `PresentationOrbit`), terrain floor clamp, 3D raycast picking |
| Scenarios | `WorldScenarioDirector` | Reproducible execution & verification of all 11 scenarios via `WorldCapabilityRegistry` |

### 4. UI Toolkit Interface (`Assets/Echoverse/UI/`)
- `EchoverseWorldHUD.uxml`, `EchoverseWorldHUD.uss`, `EchoverseWorldHUDController.cs` providing top clock/mode controls, 6-tab 16-system control drawer, 12 Regions A–L selector, 11 Scenarios launcher, Right Contextual Inspector, Developer Telemetry & Capability Explorer, bottom Causal Timeline strip, and Presentation Mode (`H`).
