# ECHOVERSE — Realistic Visual Overhaul Changelog

**Branch:** `realistic-visual-overhaul`  
**Baseline Commit:** `379c5b2` (`Checkpoint: Pre-Realistic-Visual-Overhaul baseline`)

---

## Added
- `Scripts/download_realistic_assets.py` — Automated CC0 asset acquisition & botanical `1024x1024` RGBA/Normal atlas generation (`SpruceBough`, `PineBough`, `OakTwig`, `BirchTwig`, `GrassClump`), generating initial asset credit and inventory tables.
- `Assets/Echoverse/Art/External/` — 4 Poly Haven 2K PureSky EXR HDRIs, 12 ambientCG `2K-JPG` 5-map PBR sets, 19 Poly Haven 1K `.gltf` photogrammetry assets, and 2K bark/leaf foliage maps (all CC0 1.0).
- `Assets/Echoverse/Shaders/EchoverseRealisticFoliage.shader` — URP alpha-cutout instanced foliage shader with subsurface translucency, `_ValleyWindDirRad` wind sway, autumn hues, rain wetness, and winter snow cover/grass compression.
- `Assets/Echoverse/Shaders/EchoverseRealisticSurface.shader` — URP 2K PBR architecture/prop surface shader supporting dynamic wetness and world-noise top snow accumulation.
- `Assets/Echoverse/Scripts/Editor/EchoverseRealisticTreeGenerator.cs` — Procedural multi-order branching tree builder generating 5 species (`AlpineSpruce`, `ScotsPine`, `ValleyOak`, `SilverBirch`, `ForestAlder`) with 3-tier cross-faded `LODGroup`s.
- `Assets/Echoverse/Scripts/Systems/ValleyGrassInstancer.cs` — Chunked `32m x 32m` `Graphics.DrawMeshInstanced` 3D meadow grass scatterer with road/water/village/slope exclusion and quality-preset distance scaling.
- `Assets/Echoverse/Scripts/Editor/EchoverseWildlifeUpgrader.cs` — Multi-submesh skinned vertex welder, 1-ring relaxation, 1-to-4 edge subdividing upgrader, and matte velvet fur PBR calibrator.
- `Documentation/` — Completed `VISUAL_OVERHAUL_REPORT.md`, `ASSET_CREDITS.md`, `ASSET_INVENTORY.md`, `TEST_REPORT.md`, `PERFORMANCE_REPORT.md`, `VISUAL_QA_CHECKLIST.md`, and `CHANGELOG.md`.

## Changed
- `Assets/Echoverse/Shaders/EchoverseValleySky.shader` — Upgraded to sample and blend 4 PureSky 2K EXRs by solar elevation and cloud coverage alongside aurora and lightning flash compositing.
- `Assets/Echoverse/Shaders/EchoverseValleyTerrain.shader` — Added dual-scale rotated anti-tiling PBR sampling (`SamplePlanarPBR`), enhanced road gravel blending, mud, puddles, snow, and burn spots.
- `Assets/Echoverse/Shaders/EchoverseValleyWater.shader` — Lit water absorption/foam via `SampleSH`, time-of-day luminance-attenuated skybox IBL reflections, and shoreline feathering.
- `Assets/Echoverse/Scripts/World/WorldTopology.cs` — Reordered `FlattenPlateau` before creek/lake carving, shifted NE tributary west of Celebration Plaza, added organic tarn lobes (`SampleLakeOrganicFactor`) and road meanders.
- `Assets/Echoverse/Scripts/Systems/ValleyEnvironmentVisualController.cs` — Published global `_ValleyWindDirRad` uniform and tuned midday sun intensity (`1.44f`).
- `Assets/Echoverse/Scripts/Systems/StructuresAndMechanicalController.cs` — Scoped `_winMpb` window glow strictly to `"Window"` material slots (`SetPropertyBlock(_winMpb, mIdx)`).
- `Assets/Echoverse/Scripts/Systems/SpecialEventsController.cs` — Increased fireworks emission cadence and added periodic `Emit(36)` bursts.
- `Assets/Echoverse/Scripts/Systems/QualityPresetManager.cs` — Added `-soakTest [seconds]` standalone stress-testing harness; tuned `High` preset `shadowDistance = 145f` and `lodBias = 1.05f`.
- `Assets/Echoverse/UI/EchoverseWorldHUD.uss` — Enabled `white-space: normal` on `.inspector-title` to prevent long region title clipping.
- `Assets/Echoverse/Scripts/Editor/EchoverseAssetPrefabBuilder.cs`, `EchoverseValleyBuilder.cs`, `EchoverseQARunner.cs`, and `Assets/Echoverse/Scenes/Echoverse.unity` — Rebuilt all prefabs, `513x513` terrain, `2048x2048` splatmap, grounded props/boulders, glowing sky lanterns, per-detail LOD culling (`0.035`), `1920x1080` Section 21–23 QA capture queues, and 7-condition benchmark runner.
