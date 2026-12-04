# ECHOVERSE — 60-Second Performance & Benchmark Report

## 1. Benchmark Hardware & Runtime Environment

| Parameter | Measured Value |
|---|---|
| **CPU** | `13th Gen Intel(R) Core(TM) i9-13900H` (20 logical processors) |
| **GPU** | `NVIDIA GeForce RTX 4070 Laptop GPU` (7,948 MB VRAM) |
| **System RAM** | `32,492 MB` |
| **Resolution / Viewport** | `2560 × 1440` (Full QHD Editor Play View) |
| **Unity / URP** | `Unity 6000.3.29f1` / `URP 17.3.0` (`Direct3D 12`) |
| **Methodology** | Continuous automated 60.0-second Play Mode sweep (`EchoverseQARunner.Start60sBenchmark()`), sampling every rendered frame across 8 distinct workload conditions (`7.5s` per phase, `8,914` total frame samples). Source data saved in `Temp/PerfBenchmarkReport.txt`. |

---

## 2. 8-Condition Benchmark Results

| # | Workload Condition (Window) | Active Preset | Samples | Avg FPS | Min FPS | p95 Frame (ms) | Avg Batches | Avg Triangles |
|---:|---|---|---:|---:|---:|---:|---:|---:|
| 1 | **Clear Daytime Valley Overview** (0–7.5s) | `High` | 851 | **112.6** | 15.7* | 9.99 ms | 3,040 | 15,324,234 |
| 2 | **Dense Multi-Species Forest** (7.5–15s) | `High` | 1,022 | **136.3** | 101.5 | 8.29 ms | 2,200 | 11,968,237 |
| 3 | **Waterfall & Gorge Close-Up** (15–22.5s) | `High` | 1,456 | **193.9** | 104.5 | 5.58 ms | 345 | 3,528,860 |
| 4 | **Heavy Storm + Flood Chain Reaction** (22.5–30s) | `High` | 902 | **120.3** | 60.7 | 8.92 ms | 2,871 | 11,950,622 |
| 5 | **Winter Snowfall & Snowpack** (30–37.5s) | `High` | 860 | **114.7** | 79.3 | 9.22 ms | 2,850 | 14,420,063 |
| 6 | **Physics-Heavy (Rockfall + Tree Topple + Branch Snap)** (37.5–45s) | `High` | 1,774 | **236.4** | 53.3 | 4.85 ms | 96 | 2,175,382 |
| 7 | **Night Celebration (Fireworks + Lanterns + Aurora)** (45–52.5s) | `High` | 1,373 | **183.0** | 130.4 | 6.04 ms | 286 | 3,641,320 |
| 8 | **Cinematic Preset (Golden Hour Valley Overview)** (52.5–60s) | `Cinematic` | 676 | **90.2** | 22.3* | 14.22 ms | 4,363 | 21,155,425 |
| — | **TOTAL 60-SECOND AGGREGATE** | `High` / `Cinematic` | **8,914** | **148.4** | **15.7*** | **9.72 ms** | — | — |

\* *Single-frame minimum FPS spikes (`15.7` at phase 1 entry and `22.3` at `Cinematic` transition) correspond to one-frame URP shadow/render-scale reallocation (`1.0x -> 1.15x`, `LOD Bias 2.0`, `280m` shadows) and `world.reset` state transition, while p95 frame time across the entire 60s run remained **9.72 ms** and peak allocated Unity memory was **1,021 MB**.*

---

## 3. Quality Presets Configuration (`QualityPresetManager.cs`)

| Preset | URP Render Scale | Shadow Distance | MSAA | LOD Bias | Particle Budget Multiplier | Target Use Case |
|---|---:|---:|---:|---:|---:|---|
| **Low** | `0.78x` | `95 m` | `1x` | `0.70` | `0.45x` | Integrated / entry GPUs prioritizing battery or high frame rate |
| **Medium** | `0.90x` | `155 m` | `2x` | `1.00` | `0.75x` | Balanced laptop / 1080p performance (`92 FPS` observed in standalone Heavy Rain test) |
| **High** *(Default)* | `1.00x` | `220 m` | `4x` | `1.35` | `1.00x` | Primary semi-realistic presentation & everyday interaction (`112–236 FPS` at `2560×1440`) |
| **Cinematic** | `1.15x` | `280 m` | `4x` | `2.00` | `1.30x` | Showcase renders, super-sampled foliage & long-range shadows (`90.2 FPS` avg at `2560×1440`) |

---

## 4. Key Optimizations Applied & Bottleneck Analysis

1. **Eliminated Multi-Million-Triangle Poly Haven Raw Scans:** Rejected raw `fir_tree_01.gltf` (`6.98M` tris) and `tree_small_02.gltf` (`2.06M` tris) before runtime scene integration in favor of `riverfjs/stylized-tree` branching trunks (~3,000 tris LOD0 / ~800 tris LOD1) paired with crossed cutout leaf cards + `LODGroup` + GPU instancing (`enableInstancing = true`). Without this filtering step, 320 trees would have exceeded 1 billion raw triangles.
2. **Removed Per-Frame `ReflectionProbe` Render Calls:** Eliminated URP 17 `ReflectionProbe.RenderProbe()` stalls and `NullReferenceException` allocation spikes by using Skybox `DynamicGI.UpdateEnvironment()`.
3. **Particle Count & Stretch Calibration:** Consolidated particle rendering onto 8 small targeted textures (`RainStreak`, `SoftMistNoise`, `FireFlame`, etc.) with `QualityPresetManager` density scaling so heavy storm performance stayed **120.3 FPS average (`60.7 FPS` min)** at `2560×1440`.
4. **Remaining GPU Bottleneck:** Full-valley overviews at `Cinematic` preset (`280m` shadow distance, `LOD Bias 2.0`, `1.15x` render scale) draw **~21.1M triangles / 4,363 batches** due to distant tree shadow cascades; further batch reduction would come from GPU-instanced indirect vegetation rendering or billboarding beyond `180m`.
