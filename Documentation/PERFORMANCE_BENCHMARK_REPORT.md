# Echoverse — Post-Overhaul High-Preset Performance & Standalone Soak Report

Measured directly inside live Unity Play Mode (`AgentScripts/RecaptureAndBenchmark.cs`, 60-second 7-phase `1920x1080` High benchmark after all Blender multi-LOD decimation and final visual polish) and verified across a `610.8`-second standalone release runtime soak test (`Builds/RealisticLivingWorld/Echoverse.exe`).

---

## Hardware & Environment
- **CPU:** 13th Gen Intel(R) Core(TM) i9-13900H
- **GPU:** NVIDIA GeForce RTX 4070 Laptop GPU
- **Resolution:** `1920x1080` (`High` Quality Preset)
- **Unity Version:** `6000.3.29f1` (URP `17.3.0`)

---

## 60-Second PlayMode Per-Phase Breakdown (`1920x1080` High)
| Phase | Avg FPS | 1% Low FPS | Avg Batches | Avg Triangles |
|---|---:|---:|---:|---:|
| 1. Settlement Exploration | `104.1` | `72.6` | `4,716` | `10,035,587` |
| 2. Mounted Horse (Switchback Trail) | `81.5` | `64.3` | `8,200` | `16,406,905` |
| 3. Dense Mature Forest | `94.1` | `74.7` | `2,384` | `17,723,780` |
| 4. Highland Lake Boating | `108.8` | `86.1` | `2,950` | `13,732,786` |
| 5. Storm & Wet Mud | `99.6` | `79.0` | `4,718` | `14,350,400` |
| 6. Waterfall Cascade Release | `78.2` | `59.1` | `6,251` | `20,863,944` |
| 7. Night Celebration & Aurora | `144.0` | `93.0` | `296` | `5,468,722` |

### Aggregate 60-Second PlayMode Summary
- **Aggregate Avg FPS:** **`101.9 FPS`** (`9.82 ms` avg frame time)
- **Aggregate 1% Low FPS:** **`67.5 FPS`** (compared to `35.3 FPS` before Blender multi-LOD decimation)
- **Peak Allocated Memory:** `1,267 MB`
- **Triangle Reduction from Blender LODs (`Scripts/build_living_world_lods.py`):** Peak scene triangle load dropped from `~97.9M` on the Switchback phase (`35.7 FPS`) down to `16.4M` (`81.5 FPS`).

---

## Standalone Runtime Soak Telemetry (`Builds/RealisticLivingWorld/Echoverse.exe`)
- **Command:** `Echoverse.exe -immersiveSoakTest 605 -screen-width 1920 -screen-height 1080`
- **Duration:** `610.8 s` (`63,832` rendered frames)
- **Mean FPS:** **`177.3 FPS`** (`t=334.0s: 123.8 FPS`, `t=610.8s: 177.3 FPS`)
- **Allocated Memory:** `445.3 MB -> 446.5 MB` (stable memory footprint across two full multi-season gameplay circuits)
- **Uncaught Exceptions / Shader Errors:** `0` (`SOAK_EXIT_CODE=0`)
