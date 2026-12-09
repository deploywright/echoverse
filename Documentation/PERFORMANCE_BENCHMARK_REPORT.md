# Echoverse Professional World — Performance Benchmark & Soak Report

**Date:** 2026-12-09 (Final Polish Verification)  
**Final Executable:** `Builds/ProfessionalWorld/Echoverse.exe` (`854,996,574` bytes total build, `enableFrameTimingStats=true`, Windows x64, `0` build errors)  
**Hardware / API:** `NVIDIA GeForce RTX 4070 Laptop GPU` / `Direct3D 12`  
**Display Mode:** Foreground windowed `1920x1080`, Quality Preset `High`

## 1. Final-Polish 10-Minute Foreground Standalone Soak (`606.9s`, Hardware GPU Timing Enabled)
- **Command:** `Builds\ProfessionalWorld\Echoverse.exe -immersiveSoakTest 605 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -force-d3d12 -logFile Logs\StandaloneSoakPlayer_FinalPolish605s.log`
- **Artifacts:** `Logs/StandaloneSoakLog_ProfessionalWorld_FinalPolish605s.txt`, `Logs/StandaloneSoakFrameTiming_ProfessionalWorld_FinalPolish605s.csv`
- **Exit Code:** `0` (`606.9s` active soak duration across all settlement, switchback climb/descent, Highland Lake rowing, winter ice lock, thunderstorm/rockfall, midnight celebration/aurora, and Lower River stages)
- **Foreground Focus:** `607/607` 1-second samples focused (`100%`)
- **Throughput:** `64,321` total frames, `64,222` presented frames (**`105.83` presented FPS**, `197.9` mean sample FPS, `0.9` min FPS on heavy transition tick)
- **Hardware GPU Frame Time (`gpu_ms`, `n=487` active GPU frames via `FrameTimingManager`):** `mean=9.463 ms`, `p50=9.435 ms`, `p95=20.566 ms`, `p99=22.439 ms`
- **Hardware CPU Frame Time (`cpu_ms`, `n=607`):** `mean=12.472 ms`, `p50=5.473 ms`, `p95=31.158 ms`, `p99=33.129 ms`
- **Memory:** `593.2 MB` allocated at completion (no leak growth across `>10` minutes)
- **Stability:** `exceptions=0`, `errors=0`, `stageFailures=0`, and zero runtime errors/exceptions in `Logs/StandaloneSoakPlayer_FinalPolish605s.log`
- **Standalone Captures:** All 5 `Screenshots/ProfessionalWorld/Standalone/Soak_01..05.png` verified with distinct SHA-256 hashes.

## 2. Showcase Gameplay Video Capture (`79.1s`, Round 2)
- **Command:** `Builds\ProfessionalWorld\Echoverse.exe -immersiveSoakTest 75 -recordShowcaseClip -screen-width 1920 -screen-height 1080 -screen-fullscreen 0`
- **Throughput:** `149.34` presented FPS with active 1080p30 + 48kHz stereo recording (`exceptions=0`, `errors=0`, `stageFailures=0`).
- **Deliverable:** `DF-156` (`DevelopmentFootage/09_RawGameplay/20261209_135645_GAMEPLAY_ORIGINAL_ProWorldPostFixGameplay_7b77a40.mp4`, `1920x1080` H.264 `30 fps`, AAC `48000 Hz` stereo, `79.125s`, `179.3 MB`, `mean_volume=-30.5 dB`, `max_volume=-11.3 dB`).

## 3. Historical Pre-Polish Runs (Archived for Comparison)
- Round 1 final `609.9s` foreground soak (`BuildOptions.None` without `enableFrameTimingStats`): `56,402` presented frames, `92.48` presented FPS, `587.8 MB`, `0` errors/exceptions (`Logs/StandaloneSoakLog_ProfessionalWorld_Final609s.txt`).
- Pre-material-fix `609.2s` soak: `65.67` presented FPS, `592.2 MB`, `0` errors/exceptions.
