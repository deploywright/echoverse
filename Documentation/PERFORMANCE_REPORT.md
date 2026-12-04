# ECHOVERSE — Performance Benchmark & Optimization Report

**Date:** `2026-12-04`  
**Unity:** `6000.3.29f1` (URP `17.3.0`)  
**Quality Preset Evaluated:** `High` (`renderScale = 1.0`, `MSAA = 4x`, `shadowDistance = 145m`, `lodBias = 1.05`)

---

## 1. Test System Hardware

- **CPU:** `13th Gen Intel(R) Core(TM) i9-13900H` (`20 cores`)
- **GPU:** `NVIDIA GeForce RTX 4070 Laptop GPU` (`7948 MB VRAM`)
- **System RAM:** `32,492 MB`

---

## 2. Editor 7-Condition Continuous Benchmark (QHD `2560x1440` GameView)

Measured via `EchoverseQARunner.Start7Condition1080pBenchmark()` (`59.5s` continuous run, `8.5s` per condition, `5,194` total frame samples in Unity Editor at `2560x1440` GameView resolution, recorded in `Temp/RealisticBenchmarkReport.txt`):

| Condition (`High` Preset) | Samples | Avg FPS | 1% Low FPS | Min FPS | Avg Frame (ms) | p95 (ms) | Avg Batches | Avg Tris |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1. Normal Daytime | 471 | 55.3 | 49.4 | 33.0 | 18.08 | 19.49 | 6,390 | 45,767,810 |
| 2. Dense Forest | 533 | 62.8 | 53.9 | 49.4 | 15.92 | 17.87 | 5,136 | 39,299,781 |
| 3. Heavy Rain | 514 | 60.4 | 54.8 | 50.9 | 16.56 | 17.63 | 5,413 | 38,778,813 |
| 4. Thunderstorm | 601 | 70.7 | 62.8 | 22.8 | 14.14 | 15.39 | 5,563 | 35,853,451 |
| 5. Night | 606 | 71.3 | 60.3 | 53.2 | 14.02 | 16.23 | 5,266 | 32,733,743 |
| 6. Waterfall | 1,143 | 134.3 | 110.4 | 74.8 | 7.44 | 8.25 | 635 | 9,431,051 |
| 7. Special Events | 1,326 | 155.9 | 116.7 | 34.4 | 6.42 | 7.00 | 284 | 6,699,125 |
| **TOTAL AGGREGATE** | **5,194** | **87.3** | **52.3** | **22.8** | **11.46** | **18.00** | — | — |

- **Peak Editor Allocated Memory (`Profiler.GetTotalAllocatedMemoryLong()`):** `1,241 MB`
- **Resolution Context:** The Editor GameView rendered at QHD (`2560x1440`, `3.69M` pixels — `1.78x` the pixel count of `1920x1080`). Six of seven conditions plus the overall aggregate (`87.3 FPS`) exceeded `60 FPS` even at `2560x1440` with Unity Editor overhead.

---

## 3. Standalone `1920x1080` Runtime Performance (`-soakTest 600`)

Measured directly on the compiled Windows player (`Builds/RealisticOverhaul/Echoverse.exe`) at `1920x1080`, `High` preset, across 600.0 continuous seconds cycling all weather presets, seasons, times of day, and regions (`Builds/RealisticOverhaul/StandaloneSoakTest.log`):

- **Windowed 30s Average FPS Range:** `134.3 FPS` (minimum 30s window) to `241.2 FPS` (maximum 30s window), clearing `60 FPS` by more than `2.2x` on every 30-second window.
- **Memory Allocation Range:** `444 MB` – `468 MB` (`466 MB` final).

---

## 4. Applied Rendering & CPU Optimizations

1. **GPU-Instanced Chunked 3D Grass (`ValleyGrassInstancer.cs`):** Spatially binned `32m x 32m` chunks (`54,000` clumps across valid valley biomes) rendered via `Graphics.DrawMeshInstanced` (`1,023` instances per batch, `ShadowCastingMode.Off`, camera frustum culling + `88m` High-preset distance fade).
2. **Multi-Order Tree LODs (`EchoverseRealisticTreeGenerator.cs`):** 3 cross-faded LOD tiers (`0.45`, `0.16`, `0.02` screen-height thresholds) reducing trunk radial segments (`9 -> 6 -> 4`) and bough cluster counts (`100% -> 56% -> 25%`), disabling foliage shadow casting on `LOD2`.
3. **Understory Culling & Shadow Exclusion (`EchoverseValleyBuilder.cs`):** Fixed region-parent `LODGroup` grouping so small flowers, ferns, shrubs, moss, nettle, and debris attach individual `LODGroup`s (`0.035` screen-height cull) with `ShadowCastingMode.Off`, dropping `Normal Daytime` Editor triangle load from `63.8M` (`8,967` batches) before optimization down to `45.7M` (`6,390` batches).
4. **High-Preset Shadow Distance & LOD Bias (`QualityPresetManager.cs`):** Tuned `High` preset from `220m / 1.35` to `145m / 1.05`, lifting `Heavy Rain` QHD Editor FPS from `55.6` to `60.4 FPS`.
5. **Single-Pass Procedural Texture Caching:** Material `enableInstancing = true` enforced across all foliage, prop, rock, and architectural renderers.
