# Echoverse — Visual & Motion QA Report

## 1. Visual Fixes Identified & Verified by Real Screenshot Inspection
During Gate 6 inspection of the first captured `1920x1080` renders, five real-world rendering defects were identified directly from inspecting the PNGs and resolved before final capture:

1. **Ranger Locomotion & Mounted Pose:** Replaced mismatched Humanoid retargeting (`SoldierLocomotion.fbx`) with 5 Blender-authored clips (`Idle`, `Walk`, `Run`, `Mount_Idle`, `Mount_Ride`) baked directly onto `EchoverseRanger.fbx` under `ModelImporterAnimationType.Generic`. Zeroed `pelvis.location` bone-local offset and anchored `RiderSeat` at `(0, 0.44, -0.02)` directly under `Horse_Rideable` (eliminating `spine_2`'s `85°` pitch rotation). Verified seated upright rider posture (`03_HorseMounted_Settlement.png`, `04_HorseRide_SwitchbackTrail.png`).
2. **Playable Open Rowboat & Grounded Low-Profile Timber Piers:** Replaced multi-masted `ship_pinnace.gltf` on `Boat_PlayableLake` and `Boat_PlayableRiver` with scaled `Boat.glb` (`0.48f`, open wooden rowboat) with `HelmSeatAnchor` at `(0, -0.26, -0.15)`, and replaced elevated `modular_wooden_pier.gltf` with grounded low-profile PBR timber piers (`Dock_Pier.prefab`, `Dock_Small.prefab`, deck flush at local `y = 0`). Verified in `05_HighlandLake_DockAndBoat.png`, `06_HighlandLake_Boating.png`, and `12_Winter_SnowFrozenLake.png`.
3. **Highland Lake South Earthen Retaining Berm:** Added a natural earthen berm (`z` in `[88, 105]`, outside `|x| > 5`) in `WorldTopology.cs` and constrained `HighlandLakeWater` radii so the `39.2m` lake plane never protrudes through the mountainside left of the WaterGate dam (`01_DefaultExplore3P.png`, `08_PolyHavenForest_CloseUp.png`, `15_WorldDirector_Overview.png`).
4. **Open Alpine Switchback Trail:** Widened `Mountain_Lake_Switchback_Trail` corridor (`innerWidth: 4.5f, outerWidth: 26.0f`) along the gentler east ridge while preserving mooring basin depth at `HighlandLakeBoatSpawnXZ` (`04_HorseRide_SwitchbackTrail.png`).
5. **Opaque/Cutout URP Foliage Conversion:** Generated 4-pixel-dilated RGBA cutout PNG textures (`island_tree_01_leaves_rgba.png`, `island_tree_02_leaves_rgba.png`, `fir_sapling_medium_twigs_rgba.png`, `wild_rooibos_bush_rgba.png`, `searsia_lucida_rgba.png`) and upgraded all Poly Haven `TreesLOD` + `Shrub_Searsia` materials to double-sided opaque/cutout `Universal Render Pipeline/Lit` (`_AlphaClip = 1, _Cutoff = 0.15f, _Smoothness = 0.14f`), eliminating silvery-white glTF-specular bushes (`01`, `08`, `09`, `15`).

---

## 2. Final Verified `1920x1080` Screenshot Inventory (`Screenshots/ImmersiveRealisticWorld/`)
- `01_DefaultExplore3P.png` — Settlement exploration start (standing Ranger Idle, green `Shrub_Searsia`, contained Highland dam/waterfall)
- `02_Explore1P.png` — First-person exploration perspective (`V` toggle)
- `03_HorseMounted_Settlement.png` — Upright Ranger seated squarely in saddle on `Horse_Rideable`
- `04_HorseRide_SwitchbackTrail.png` — Open alpine switchback ridge trail descending toward Highland Lake Dock
- `05_HighlandLake_DockAndBoat.png` — Grounded low-profile `Dock_Pier` and moored open wooden `Boat_PlayableLake`
- `06_HighlandLake_Boating.png` — Seated boatman steering `Boat_PlayableLake` on highland tarn
- `07_River_DockAndBoat.png` — Lower River basin pier and moored river rowboat
- `08_PolyHavenForest_CloseUp.png` — Forest campsite hearth, lush green shrubs/ferns, clean south lake berm
- `09_PolyHavenTrees_Trail.png` — Explorer and animated Deer beside valley meadow trail
- `10_Waterfall_AndWater.png` — Highland WaterGate cascade and plunge pool shoreline foam
- `11_Storm_RainMud.png` — Thunderstorm rainfall, wet ground & flooded terrain response
- `12_Winter_SnowFrozenLake.png` — Frozen Highland Lake ice texture, snow-dusted pier, snowfall
- `13_Night_Celebration.png` — Midnight settlement/plaza warm lighting & Aurora sky
- `14_HUD_TabControlOpen.png` — Exploration HUD with `[Tab]` Sandbox Environmental Control drawer expanded
- `15_WorldDirector_Overview.png` — Elevated World Director Mode valley-wide overview (dam, bridges, switchbacks, settlement)
- `16_CreativeMode.png` — Sunset Creative Mode ridge perspective

---

## 3. Verified Motion Video Captures (`Screenshots/ImmersiveRealisticWorld/Videos/`)
All three continuous `180`-frame (`6.000000s` @ `30fps`, `1280x720`, H.264 `yuv420p`) MP4 videos were recorded live in Play Mode, encoded via `ffmpeg`, and verified via `ffprobe`:
- `01_HorseRide_MountainLakeTrail.mp4` (`1280x720`, `30fps`, `180` frames, `6.0s`, `~10.3 Mbps`)
- `02_HighlandLake_Boating.mp4` (`1280x720`, `30fps`, `180` frames, `6.0s`, `~5.9 Mbps`)
- `03_Storm_And_ModeSwitch.mp4` (`1280x720`, `30fps`, `180` frames, `6.0s`, `~7.7 Mbps`)
