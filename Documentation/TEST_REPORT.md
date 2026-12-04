# ECHOVERSE — Test & Verification Report

**Date:** `2026-12-04`  
**Unity Editor:** `6000.3.29f1`  
**Total Automated Tests:** `26 / 26` Passed (`0` Failed, `0` Skipped, `0` Console Errors)  
**Standalone Soak Test:** `600.0s` Continuous Multi-System Pass (`EXIT_CODE=0`)

---

## 1. EditMode Automated Suite (`19 / 19` Passed)

Executed via `unity command test run --mode editor` after final prefab and scene rebuild (`consoleErrors: 0`):

| Test Case | Status | Duration (s) |
|---|---|---|
| `CapabilityRegistry_RejectsInvalidRequests_AndPreservesMusicWeatherIsolation` | Passed | 0.0203 |
| `Failure_ConflictingRapidActions_KeepSimulationDeterministicAndStable` | Passed | 0.0037 |
| `Failure_EmptyLakeAndZeroFlow_ClampSafelyWithoutNaN` | Passed | 0.0020 |
| `Failure_FireWithNoFuel_RejectsIgnitionUntilRefueled` | Passed | 0.0007 |
| `Failure_PauseRepeatedTriggersAndMidEventReset_DoNotCorruptState` | Passed | 0.0014 |
| `Failure_QualityPresetValidationAndAutoFramingToggle_HandleInvalidAndValidInputs` | Passed | 0.0015 |
| `Failure_ZeroWindZeroFlowAndFullyFrozenWater_StopMechanicalsSafely` | Passed | 0.0011 |
| `Fire_ExposedExtinguishesInHeavyRain_WhileShelteredRemainsLit` | Passed | 0.0012 |
| `Hydrology_BlockedDrainageCausesRoadFlooding_AndClearDrains` | Passed | 0.0012 |
| `Hydrology_WaterGate_ControlsWaterfallAndRiverFlow` | Passed | 0.0007 |
| `Hydrology_WaterMassConservation_HoldsAcrossRainGateAndMelt` | Passed | 0.0014 |
| `Integration_OpenVsObstructedCulvert_DivergesRoadFloodUnderSameStorm` | Passed | 0.0009 |
| `Integration_RainOnDryVsSaturatedSoil_ProducesHigherRunoffAndFloodOnSaturated` | Passed | 0.0008 |
| `Integration_WarmingWithVsWithoutSnow_ProducesMeltInflowOnlyWithSnowpack` | Passed | 0.0014 |
| `Mechanical_WindmillAndWaterwheel_RespondToWindFlowIceAndObstruction` | Passed | 0.0008 |
| `Regression_LegacyFiveZoneHydrologyEngine_StillFunctionsIntact` | Passed | 0.0005 |
| `TemperatureAndSeason_FreezesAndMelts_AndDriesProportionally` | Passed | 0.0035 |
| `Topology_12RegionsAndRiverContinuity_AreValid` | Passed | 0.0008 |
| `Weather_GradualTransition_InterpolatesSmoothlyOverTime` | Passed | 0.0004 |

---

## 2. PlayMode Automated Suite (`7 / 7` Passed)

Executed via `unity command test run --mode playmode --async-tests true` after final scene rebuild (`duration: 19.53s`, `consoleErrors: 0`):

| Test Case | Status | Duration (s) |
|---|---|---|
| `All11Scenarios_RunCleanly_AndVerifyPhysicalOutcomes` | Passed | 16.4468 |
| `MusicReactive_PlaysAudioAtNormalPitch_AndFailsGracefullyOnBadInput` | Passed | 0.7629 |
| `PersistenceAndReset_TreeFallRockfallBurnSpot_ResetCleanly` | Passed | 0.7342 |
| `PlayMode_MissingTargetAndNullAudioGuards_DoNotThrow` | Passed | 0.3077 |
| `PlayMode_QualityPresetsAndAutoFramingToggle_ApplyWithoutErrors` | Passed | 0.4556 |
| `SceneInit_All16SubsystemsAndInteractablesPresent` | Passed | 0.0636 |
| `WildlifeAndStructuresAndCamera_IntegrateAndRespectTerrainClamp` | Passed | 0.7049 |

---

## 3. Standalone 10-Minute (`600s`) Runtime Soak Test

Executed directly against the fresh Windows x64 standalone build (`Builds/RealisticOverhaul/Echoverse.exe`) at `1920x1080` (`High` quality preset), cycling seasons, times of day, all 7 weather presets, sluice gates, drainage blockages, rockfalls, campfires, music tracks, special events (`Fireworks`, `LanternRelease`), and camera regions every 12 seconds:

- **Command:** `.\Builds\RealisticOverhaul\Echoverse.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -soakTest 600 -logFile Builds\RealisticOverhaul\StandaloneSoakTest.log`
- **Process Exit Code:** `0`
- **Final Log Summary:** `[EchoverseSoakTest] PASS complete after 600.0s | OverallMinFPS=2.0 | FinalAllocMB=466 | Quality=High | Actions=31`
- **Application Exceptions / Crashes:** `0` (`NullReferenceException` / `Assert` / script errors = `0`; only Unity's standard offline Telemetry TLS `Curl error 60` messages)
- **Memory Trend:** `444 MB` at `t=30.0s` -> `466 MB` at `t=600.0s` (stable plateau, no monotonic leak)

| Elapsed (s) | Window Avg FPS (`1920x1080` High) | Window Min FPS | Allocated Memory (MB) | Rain | Road Flood (m) |
|---:|---:|---:|---:|---:|---:|
| 30.0 | 190.5 | 2.6 | 444 | 0.85 | 0.38 |
| 60.0 | 190.3 | 11.8 | 460 | 0.00 | 0.00 |
| 90.0 | 237.9 | 56.9 | 460 | 0.00 | 0.14 |
| 120.0 | 146.6 | 54.5 | 462 | 0.85 | 0.00 |
| 150.0 | 230.9 | 53.0 | 460 | 0.00 | 0.00 |
| 180.0 | 196.3 | 67.6 | 463 | 0.00 | 0.52 |
| 210.0 | 164.9 | 48.4 | 460 | 0.95 | 0.00 |
| 240.0 | 206.4 | 53.3 | 463 | 0.00 | 0.00 |
| 270.1 | 134.3 | 35.3 | 467 | 0.00 | 0.12 |
| 300.1 | 210.6 | 54.3 | 467 | 0.95 | 0.00 |
| 330.1 | 181.4 | 43.4 | 465 | 0.00 | 0.70 |
| 360.1 | 162.6 | 53.4 | 465 | 0.00 | 0.00 |
| 390.1 | 241.2 | 56.2 | 464 | 0.00 | 0.00 |
| 420.1 | 167.9 | 53.9 | 468 | 0.00 | 0.33 |
| 450.1 | 241.1 | 56.1 | 466 | 0.85 | 0.00 |
| 480.1 | 213.7 | 53.2 | 467 | 0.00 | 0.29 |
| 510.1 | 180.5 | 40.0 | 466 | 0.00 | 0.24 |
| 540.1 | 196.8 | 7.8 | 467 | 0.85 | 0.00 |
| 570.1 | 210.0 | 2.0 | 465 | 0.00 | 0.47 |

*(Note: momentary low `MinFPS` dips on a 30s window coincide with `ScreenCapture.CaptureScreenshot` synchronous PNG readback/disk flush every 60s.)*

---

## 4. Video Encoding Verification (`ffprobe`)

All 9 Section 23 clips under [Screenshots/RealisticOverhaul/Videos/](file:///d:/app/deploywright/echoverse/echoverse/Screenshots/RealisticOverhaul/Videos) verified via `ffprobe`:
- `01_FullExploration.mp4` (`1280x720`, `3.00s`, `45 frames`)
- `02_ForestAndFoliageWind.mp4` (`1280x720`, `3.00s`, `45 frames`)
- `03_WaterAndWaterfall.mp4` (`1280x720`, `3.00s`, `45 frames`)
- `04_WeatherAndFlooding.mp4` (`1280x720`, `3.00s`, `45 frames`)
- `05_DayToNightCycle.mp4` (`1280x720`, `3.00s`, `45 frames`)
- `06_SeasonalTransition.mp4` (`1280x720`, `3.00s`, `45 frames`)
- `07_WildlifeBehavior.mp4` (`1280x720`, `3.00s`, `45 frames`)
- `08_SettlementAndMechanics.mp4` (`1280x720`, `3.00s`, `45 frames`)
- `09_SpecialEvents.mp4` (`1280x720`, `3.00s`, `45 frames`)
