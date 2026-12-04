# Echoverse — 60-Second High-Preset Performance Benchmark Report

Measured directly inside live Unity Play Mode (`ImmersiveVisualQACapture.StartImmersive60sBenchmark`) across all 7 gameplay and weather phases on **High** quality preset (`Temp/ImmersiveBenchmarkReport.txt`).

---

## Hardware & Environment
- **CPU:** 13th Gen Intel(R) Core(TM) i9-13900H (20 cores)
- **GPU:** NVIDIA GeForce RTX 4070 Laptop GPU (7948 MB VRAM)
- **RAM:** 32492 MB
- **Viewport Resolution:** `2560x1440` (Editor Game View active High Quality)
- **Unity Version:** `6000.3.29f1` (URP `17.3.0`)

---

## Per-Phase Frame Timing & Scene Complexity Breakdown
| Phase | Samples | Avg FPS | 1% Low FPS | Min FPS | Avg Frame (ms) | Avg Batches | Avg Triangles |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1. Exploration 3P (Settlement) | `744` | `87.4` | `72.8` | `31.7` | `11.45` | `4437` | `30,340,927` |
| 2. Mounted Horse (Switchback Trail) | `303` | `35.7` | `31.1` | `30.6` | `28.03` | `9281` | `97,900,807` |
| 3. Dense Real Poly Haven Forest | `927` | `109.0` | `72.0` | `35.1` | `9.18` | `1324` | `18,091,349` |
| 4. Highland Lake Boating | `929` | `109.3` | `89.1` | `84.2` | `9.15` | `1426` | `20,175,061` |
| 5. Thunderstorm & Wet Mud | `623` | `73.4` | `55.4` | `26.1` | `13.62` | `3523` | `43,310,756` |
| 6. Waterfall Cascade Release | `348` | `40.9` | `38.0` | `37.9` | `24.45` | `6474` | `84,928,723` |
| 7. Night Celebration & Aurora | `1567` | `173.9` | `117.4` | `38.9` | `5.75` | `234` | `5,168,952` |

---

## Aggregate 60-Second Summary
- **Total Frames Sampled:** `5,441`
- **Aggregate Avg FPS:** **`90.6 FPS`** (Target floor `>= 30 FPS`, High target `>= 45 FPS`)
- **Aggregate 1% Low FPS:** `35.3 FPS`
- **Aggregate Avg Frame Time:** `11.03 ms`
- **Peak Allocated Memory:** `1,430 MB`
