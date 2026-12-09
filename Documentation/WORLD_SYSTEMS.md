# ECHOVERSE — World Systems Architecture (`WORLD_SYSTEMS.md`)

**Project:** Echoverse — Professional World Reconstruction  
**Engine:** Unity `6000.3.29f1` (URP `17.3.0`)  
**Canonical Scene:** `Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity`  
**Architecture:** 4-layer separation (`WorldSimulationCore` deterministic model -> `WorldEngineHub` & `WorldCapabilityRegistry` action dispatch -> runtime subsystem controllers -> presentation/UI/camera/audio).

---

## 1. The 16 Interconnected World Systems

All 16 systems are coordinated deterministically by `WorldSimulationCore` (`Assets/Echoverse/Scripts/World/WorldSimulationCore.cs`) and `WorldEngineHub` (`Assets/Echoverse/Scripts/World/WorldEngineHub.cs`) with zero AI/LLM/multiplayer/combat dependencies.

| # | System | Primary Runtime Controller(s) | Core State & Causal Coupling |
|---|---|---|---|
| 1 | **Weather & Atmospheric State** | `ValleyEnvironmentVisualController`, `WorldSimulationCore` | Presets (`Clear`, `Overcast`, `LightRain`, `HeavyRain`, `Thunderstorm`, `Snowfall`, `Hailstorm`, `DenseFog`, `Windy`), smooth gradual transitions, rain/snow/hail channels, wind strength/direction/gusts, cloud coverage, fog density, lightning flash & thunder. Drives hydrology inflow, surface wetness/mud/snow, campfire extinguishing, windmill RPM, shutters, and wildlife sheltering/startle. |
| 2 | **Day / Night Cycle & Simulation Clock** | `WorldSimulationCore`, `ValleyEnvironmentVisualController`, `EnvironmentSimulationEngine` | Continuous 24h sun/moon arc (`TimeOfDayHours`), time presets (`Dawn`, `Sunrise`, `Midday`, `Evening`, `Sunset`, `Twilight`, `Midnight`), pause/resume, and fixed-step simulation time scale (`0.25x..15x`) without altering audio playback pitch. Triggers village lights and fireflies at dusk/night. |
| 3 | **Temperature & Seasonal Transitions** | `WorldSimulationCore`, `ValleyEnvironmentVisualController`, `ValleyVegetationController` | 4 seasons (`Spring`, `Summer`, `Autumn`, `Winter`) plus manual temperature offset (`-25..+25 C`). Drives ambient temperature, autumn foliage tint & leaf scatter, snow accumulation, lake/river surface ice coverage (`SurfaceIceCoverage`), and evaporation/thaw rates. |
| 4 | **Conservative Hydrology (Lake, Gate, Waterfall, River, Flood)** | `WorldSimulationCore`, `ValleyEnvironmentVisualController`, `WaterAndWetnessFXSystem` | Mass-conserving `WaterConservationLedger` tracking `LakeVolume`, `RiverVolume`, `FloodBasinVolume`, `SoilAbsorbedVolume`, and `OutflowVolume`. Region I `WaterGateOpening` (`0..1`) controls `WaterfallFlow`, `RiverFlow`, `TributaryFlow`, impact mist/spray/foam, waterwheel RPM, and road flooding (`RoadFloodDepthMeters`) when drainage is obstructed. |
| 5 | **Terrain & Surface State** | `WorldSimulationCore`, `ExplorationSurface`, `GroundPrintTrailSystem` | Dynamic `SurfaceWetness`, `SurfaceMud`, `PuddleCoverage`, `SnowAccumulation`, and `LeafScatter`. Feeds movement speed modifiers (mud/snow drag for explorer and horse), ground footprint/hoofprint decals (`GroundPrint.shader`), and terrain shader response. |
| 6 | **Vegetation & Forest Ecosystem** | `ValleyVegetationController`, `ValleyGrassInstancer` | Multi-layer valley canopy (`Tree_ProFir_A/B`, broadleaf/shrubs, `68,000+` instanced meadow grass clumps). Responds to wind sway, seasonal tint/snow, brush fire scorching, tree toppling, and branch snapping. |
| 7 | **Fire, Smoke & Fuel** | `FireAndSmokeController`, `WorldSimulationCore` | Exposed campfire (fuel-tracked, extinguishable by heavy rain with steam burst, ignition rejected when fuel = 0), sheltered hearth, village hearth, blacksmith forge, and spreadable brush fire. Wind bends smoke plumes; fire/embers light night scenes. |
| 8 | **Physical Events & Terrain Hazards** | `PhysicalEventsController`, `WorldSimulationCore` | Mountain cliff rockfalls (capable of obstructing drainage culverts), fallable timber trees leaving persistent logs, snapped branches, floating river debris, and camera impact shake. |
| 9 | **Mechanical Systems** | `StructuresAndMechanicalController`, `WorldSimulationCore` | Wind-driven hillside windmill (`WindmillRpm`, jammable via obstruction) and river-driven watermill waterwheel (`WaterwheelRpm`, coupled to `RiverFlow` and jammable). |
| 10 | **Interactive Settlement Structures & Lighting** | `StructuresAndMechanicalController`, `ValleyInteractableRegistrar` | Openable/closable village & fence doors, wind-swaying window shutters (`ShutterSwayAngle`), dusk/night village street/window lights, celebration lighting, and power outage simulation. |
| 11 | **Wildlife Ecosystem** | `WildlifeSimulationController`, `WorldSimulationCore` | Valley fauna (deer, stag, fox, wolf, birds, fish, bees, nocturnal fireflies) with autonomous roaming, storm/hail sheltering, and startled fleeing on lightning, rockfalls, tree falls, or fireworks. |
| 12 | **Special Atmospheric & Celebration Events** | `SpecialEventsController`, `WorldSimulationCore` | Composable triggers: `Fireworks`, `LanternRelease`, `CelebrationLighting`, `FestivalAtmosphere`, `MeteorShower`, `AuroraSky`, `BellEvent`, `Rainbow`, and `LightingOutage`. |
| 13 | **Music-Reactive World (Strictly Isolated)** | `MusicReactiveController`, `WorldSimulationCore` | Local CC0 audio playback (`Calm`, `Epic`, `Mysterious`, `Celebration`, `Energetic` profiles) analyzing real-time energy/bass/mid/high/beat bands for artistic light/particle pulsing. **Strict isolation invariant:** never modifies weather, hydrology, temperature, or physical simulation state. |
| 14 | **Immersive Exploration, Equestrian & Watercraft** | `PlayerCharacterController`, `HorseController`, `HorseMountSystem`, `BoatController`, `WorldRouteGraph` | On-foot 1P/3P hiker locomotion, 5-gait rideable horse (`Idle`, `Walk`, `Trot`, `Canter`, `Gallop`) with front/hind hoof IK, slope alignment, whistle recall, and environmental startle, plus playable Highland Lake & Lower River wooden rowboats with seated oar rowing, stern wake, and frozen-lake lock. |
| 15 | **Camera, Navigation, Map & Experience Modes** | `UnifiedCameraSystem`, `ValleyCameraDirector`, `ExperienceModeManager`, `WorldMapOverlayController` | 4 persistent modes (`ImmersiveExploration`, `CreativeMode`, `WorldDirectorMode`, `CinematicMode`), collision-retracting 3P camera, 1P view, region inspection, auto event framing, and interactive world map with flood-detour waypoint routing across 7 connected valley routes. |
| 16 | **Scenario Orchestration, Quality & Diagnostics** | `WorldScenarioDirector`, `QualityPresetManager`, `DevFootageRecorder`, `WorldCapabilityRegistry` | 21 scripted world scenarios (`S01`..`S21`), runtime URP quality presets (`Low`, `Medium`, `High`, `Cinematic`), causal timeline audit log, and non-destructive devlog footage capture (`[F8]`/`[F9]`/`[F10]`). |

---

## 2. 4-Layer Architecture Separation

1. **Deterministic Simulation Layer (`Assets/Echoverse/Scripts/World/WorldSimulationCore.cs`, `WorldStateTypes.cs`, `WorldTopology.cs`, `WorldRouteGraph.cs`):** Pure C# state, conservative water ledger, and fixed-step causal rules runnable headlessly in EditMode tests.
2. **Action & Capability Dispatch Layer (`WorldEngineHub.cs`, `WorldActionSystem.cs`):** Data-driven `WorldCapabilityRegistry` exposing 36 validated `WorldActionRequest` handlers with structured `WorldActionResult` responses and JSON schema export.
3. **Runtime Subsystem & Exploration Layer (`Assets/Echoverse/Scripts/Systems/*`, `Assets/Echoverse/Scripts/Exploration/*`):** Unity scene controllers translating simulation state into physics, terrain, vegetation, hydrology VFX, wildlife, equestrian, and boat behavior.
4. **Presentation, Camera & UI Layer (`Assets/Echoverse/Scripts/UI/*`, `UnifiedCameraSystem.cs`, `ValleyCameraDirector.cs`):** HUD, World Director drawer, interactive map overlay, audio, and cinematography with input-lock isolation when drawers are open.
