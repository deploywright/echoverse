# Echoverse — Automated Testing Report

All tests executed inside Unity `6000.3.29f1` (`Echoverse.EditModeTests` & `Echoverse.PlayModeTests`) after final source edits (`0` console errors, `0` warnings in modified code).

---

## 1. EditMode Suite Summary (`22 / 22 PASSED`, `0 Failed`)
| Test Case | Status | Duration (s) | Coverage |
|---|---|---|---|
| `Art_RealPolyHavenPrefabsHaveLodGroupsAndNoUntexturedRanger` | **Passed** | `0.048` | Verifies `Tree_ConiferTall_A`, `Tree_Broadleaf_A`, `Rock_AlpineCliff_A` expose >=3 LOD levels; zero untextured slots on `Player_Explorer`; `Horse_Rideable` exposes `RiderSeat` |
| `CapabilityRegistry_RejectsInvalidRequests_AndPreservesMusicWeatherIsolation` | **Passed** | `0.030` | Rejects unknown capabilities/options & verifies music reactivity never mutates weather/hydrology |
| `Exploration_WorldActions_ValidateInputsAndStates` | **Passed** | `0.013` | Validates 21 scenarios count, rejects invalid modes/landmarks/gaits, accepts valid `navigation.get_routes` & `player.move_to_landmark` |
| `Navigation_All7Routes_HaveValidWalkableSlopesAndHighlandAccess` | **Passed** | `0.004` | Verifies 7 routes, Switchback Trail `> 180m` & `<= 16 deg`, WaterGate spur `<= 16 deg`, South Bypass `<= 16 deg`, dry Highland Lake Dock/Trailhead & wet Boat Spawn |
| Preserved 18 Core Simulation, Hydrology, Fire, Temperature, Mechanical, Topology & Failure Tests | **Passed** | `<0.005` each | `Hydrology_WaterMassConservation`, `Hydrology_WaterGate`, `Hydrology_BlockedDrainage`, `TemperatureAndSeason`, `Fire_ExposedVsSheltered`, `Mechanical_WindmillAndWaterwheel`, `Regression_LegacyFiveZoneHydrologyEngine`, `Topology_12RegionsAndRiverContinuity`, `Weather_GradualTransition`, and 9 failure/edge-case guards |

---

## 2. PlayMode Suite Summary (`11 / 11 PASSED`, `78.38s Total`, `0 Failed`)
| Test Case | Status | Duration (s) | Coverage |
|---|---|---|---|
| `SceneInit_All16SubsystemsAndInteractablesPresent` | **Passed** | `0.066` | Live scene load of 900m `Echoverse.unity`, verifying all 16 subsystems + >=12 interactables + >=12 wildlife agents |
| `All11Scenarios_RunCleanly_AndVerifyPhysicalOutcomes` *(Covers Scenarios 01–11 + A–J)* | **Passed** | `27.371` | Executes every `WorldScenarioId` (`S01..S11` + `S12_A..S21_J`) sequentially and asserts physical/mode outcomes |
| `Traversal_PhysicalHorseAndFoot_ReachesHighlandLakeDockBoardsBoatAndReturns` | **Passed** | `33.808` | **NO TELEPORT:** Mounts `Horse_Rideable`, rides physically frame-by-frame up `Mountain_Lake_Switchback_Trail`, verifies max frame jump `< 2.5m` & arrival within `6.5m` of Highland Lake Dock, dismounts safely onto dry shore, boards `Boat_PlayableLake`, tests `z >= 98.4f` waterfall crest safety clamp, exits cleanly |
| `Horse_MountDismountSafety_StartleAndCreativeBypass_AndRecall` | **Passed** | `10.869` | Verifies Thunderstorm lightning startle, `CreativeMode` startle bypass, safe dismount, on-foot walk away & `[H]` Whistle Recall convergence |
| `Boat_WinterIceLock_AndFloodBypassPassability` | **Passed** | `2.983` | Freezes Highland Lake (`SurfaceIceCoverage > 0.65`), verifies boat speed locks at `0` & `IsFrozenInIce == true`; verifies dry South Timber Bridge deck above flood bed |
| `UI_InputIsolation_AndPersistentStateAcrossModeSwitches` | **Passed** | `0.412` | Verifies `Tab` drawer locks gameplay input (`IsUiBlockingGameplayInput == true`, `Cursor.lockState == None`), and rain/state persists seamlessly across all 4 `ExperienceMode` values |
| Preserved 5 PlayMode World/Wildlife/Music/Quality/Failure Tests | **Passed** | `0.28–0.77` each | `PersistenceAndReset`, `WildlifeAndStructuresAndCamera`, `MusicReactive`, `PlayMode_QualityPresetsAndAutoFramingToggle`, `PlayMode_MissingTargetAndNullAudioGuards` |

**Total Automated Suite Result:** **`33 / 33 PASSED (100%)`** — Zero failures, zero skipped assertions.
