# Echoverse

**A World That Listens, Understands, Reasons and Evolves.**

Echoverse is a semi-realistic, interactive 3D mountain-valley world engine built in **Unity `6000.3.29f1` (URP `17.3.0`)**. It provides 16 interconnected, deterministic environmental and gameplay systems, embodied first-person and third-person exploration, 5-gait horse riding with whistle recall, playable rowboats, dynamic hydrology, and structured world-action interfaces designed to be driven either manually or by a future external intelligence layer.

> **Scope Note:** This repository implements the complete Unity-side world engine, simulation, exploration, UI, audio/DSP music reactivity, and automated QA. External LLM/speech/AI inference is intentionally decoupled and out of scope.

---

## Quick Start

- **Unity Version:** `6000.3.29f1` (URP `17.3.0`, Direct3D 12 on Windows x64)
- **Canonical Scene:** [`Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity`](Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity)
- **Standalone Build:** `Builds/ProfessionalWorld/Echoverse.exe` (excluded from Git via `.gitignore`; see [Build & Run Guide](Documentation/RUN_AND_BUILD.md))

### Controls

| Input | Action |
|---|---|
| `W A S D` | Move (on foot, horse, or boat throttle/rudder) |
| `Mouse` | Free camera look (cursor locks automatically in gameplay; click viewport to re-lock) |
| `Shift` / `Ctrl` | Sprint / Horse gait up & down (`Idle` → `Walk` → `Trot` → `Canter` → `Gallop`) |
| `Space` | Jump / Rear |
| `C` | Crouch |
| `V` | Toggle `1P` ↔ `3P` perspective |
| `E` | Contextual interact (mount/dismount horse, board/exit boat, water gate, campfires, doors, bell, culvert) |
| `H` | Whistle horse recall (short tap calls horse to your side; hold `0.4s` for Follow-Me mode) |
| `Tab` | Open/close World Director control drawer |
| `M` | Toggle interactive World Map & waypoint routing |
| `F3` / `F4` | Cycle scenarios / Experience modes (`ImmersiveExploration`, `CreativeMode`, `WorldDirectorMode`, `CinematicMode`) |
| `F8` / `F9` / `F10` | Reserved `DevFootageRecorder` hotkeys (Continuous recording / 15s rolling clip / Instant PNG) |

---

## 16 Interconnected World Systems

All systems are coordinated by `WorldSimulationCore` and `WorldEngineHub` with a 4-layer separation (`WorldSimulationCore` → `WorldEngineHub` & `WorldCapabilityRegistry` → Runtime Controllers → Presentation/UI/Audio):

| # | System | Primary Controllers | Highlights |
|---|---|---|---|
| 1 | **Dynamic Weather** | `ValleyEnvironmentVisualController` | Smooth transitions across `Clear`, `Overcast`, `Rain`, `Thunderstorm`, `Snowfall`, `Hailstorm`, `DenseFog`, `Windy` |
| 2 | **Day & Night Cycle** | `WorldSimulationCore`, `ValleyEnvironmentVisualController` | Continuous 24h sun/moon arc, time presets, sim speed (`0.25x–15x`) without distorting audio pitch |
| 3 | **Temperature & Seasons** | `WorldSimulationCore`, `ValleyVegetationController` | 4 seasons, temperature offset (`-25..+25 °C`), snowline, frost, and lake/river ice coverage |
| 4 | **Conservative Hydrology** | `WorldSimulationCore`, `WaterAndWetnessFXSystem` | Mass-conserving water ledger across Highland Lake, Water Gate, Waterfall, Plunge Pool, Tributary, River, and Road Flood |
| 5 | **Terrain & Surface State** | `ExplorationSurface`, `GroundPrintTrailSystem` | Dynamic wetness, mud, puddles, snow, autumn leaves, movement drag, and footprint/hoofprint decals |
| 6 | **Dynamic Vegetation** | `ValleyVegetationController`, `ValleyGrassInstancer` | Multi-layer conifers, broadleafs, shrubs, `68,000+` instanced grass clumps, wind sway, tree fall, and burn marks |
| 7 | **Fire & Smoke** | `FireAndSmokeController` | Fuel-tracked campfires (extinguished by heavy rain), hearths, forge, and spreadable brush fire |
| 8 | **Physical Events** | `PhysicalEventsController` | Cliff rockfalls (capable of blocking culverts), toppling timber, river debris, and camera shake |
| 9 | **Mechanical Systems** | `StructuresAndMechanicalController` | Wind-coupled hillside windmill and flow-coupled waterwheel with jam/obstruction states |
| 10 | **Interactive Structures** | `StructuresAndMechanicalController`, `ValleyInteractableRegistrar` | Openable doors/gates, wind-swaying shutters, dusk/night settlement lights, and outage simulation |
| 11 | **Wildlife Ecosystem** | `WildlifeSimulationController` | Deer, stag, fox, wolf, birds, fish, bees, and nocturnal fireflies with sheltering and startle fleeing |
| 12 | **Special World Events** | `SpecialEventsController` | `Fireworks`, `LanternRelease`, `CelebrationLighting`, `MeteorShower`, `AuroraSky`, `BellEvent`, `Rainbow`, `LightingOutage` |
| 13 | **Music-Reactive World** | `MusicReactiveController` | Local CC0 playback + FFT energy/bass/mid/high/beat reactivity; strictly isolated from physics/weather |
| 14 | **Exploration, Horse & Boats** | `PlayerCharacterController`, `HorseController`, `HorseMountSystem`, `BoatController` | Grounded 1P/3P explorer, 5-gait horse with hoof IK & `[H]` whistle recall, lake/river rowboats with ice lock |
| 15 | **Camera, Map & Modes** | `UnifiedCameraSystem`, `ValleyCameraDirector`, `ExperienceModeManager` | 4 persistent modes, collision-safe 3P camera, deterministic event framing, and 7-route map navigation |
| 16 | **Scenarios, Quality & QA** | `WorldScenarioDirector`, `QualityPresetManager`, `DevFootageRecorder` | 21 scripted scenarios, URP quality presets (`Low`–`Cinematic`), and non-destructive devlog capture |

---

## Project Structure

```text
Assets/Echoverse/
  Art/                  # External CC0/PD PBR assets, Blender LODs, character/horse/boat rigs, and verified SFX
  Materials/            # URP terrain, water, sky, foliage, and character materials
  Prefabs/              # Player_Explorer, Horse_Rideable, Boat_PlayableLake/River, structures, nature
  Scenes/
    ProfessionalWorld/  # Canonical scene: Echoverse_ProfessionalWorld.unity
  Scripts/
    Audio/              # DSP & soundscape services
    Editor/             # World builders, asset/prefab builders, QA & footage archive tools
    Exploration/        # Player, horse, boat, interaction, camera, and mode managers
    Systems/            # Runtime environmental, mechanical, wildlife, fire, and music controllers
    UI/                 # UI Toolkit HUD, World Director drawer, and map overlay
    World/              # Deterministic core state, topology, route graph, and action registry
  Tests/
    EditMode/           # Pure simulation, hydrology, topology, and archive integrity tests
    PlayMode/           # Runtime exploration, horse whistle/mount, waterfall, and UI isolation tests
DevelopmentFootage/     # Preserved historical/devlog media archive + synchronized CSV/MD indexes
Documentation/          # Architecture specs, QA reports, asset credits, and run/build guides
```

---

## Build & Testing

### Automated Tests (Unity CLI)
```powershell
# EditMode Suite
& "C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe" -batchmode -projectPath "D:\app\deploywright\echoverse\echoverse" -runTests -testPlatform EditMode -testResults "D:\app\deploywright\echoverse\echoverse\Logs\EditModeResults.xml"

# PlayMode Suite
& "C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe" -batchmode -projectPath "D:\app\deploywright\echoverse\echoverse" -runTests -testPlatform PlayMode -testResults "D:\app\deploywright\echoverse\echoverse\Logs\PlayModeResults.xml"
```

### Standalone Release Build
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe" `
  -batchmode -quit `
  -projectPath "D:\app\deploywright\echoverse\echoverse" `
  -executeMethod "Echoverse.EditorTools.EchoverseProfessionalWorldBuilder.BuildProfessionalWorldRelease" `
  -logFile "D:\app\deploywright\echoverse\echoverse\Logs\BuildProWorld.log"
```

---

## Documentation & Policies

- [World Systems Architecture](Documentation/WORLD_SYSTEMS.md)
- [Exploration, Horse Riding & Boating](Documentation/EXPLORATION_AND_RIDING_SYSTEMS.md)
- [Run & Build Guide](Documentation/RUN_AND_BUILD.md)
- [World Actions Reference](Documentation/WORLD_ACTIONS.md)
- [Asset Credits (CC0 / Public Domain / CC-BY)](Documentation/ASSET_CREDITS.md)
- [Development Footage Preservation Policy](DevelopmentFootage/PRESERVATION_POLICY.md) & [Footage Index](DevelopmentFootage/FOOTAGE_INDEX.md)
- [Agent Guidelines (`AGENTS.md`)](AGENTS.md)
