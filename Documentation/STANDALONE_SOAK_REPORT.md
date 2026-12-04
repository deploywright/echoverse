# Echoverse — Standalone Build & 600-Second Active Soak Report

## 1. Windows64 Standalone Build Summary
- **Executable Path:** `Builds/ImmersiveRealisticWorld/Echoverse.exe`
- **Scene Included:** `Assets/Echoverse/Scenes/Echoverse.unity`
- **Build Target:** `StandaloneWindows64`
- **Build Result:** **`Succeeded`** (`0` errors, `703,355,261` bytes / `~670.8 MB`, build duration `34.7s`)
- **Preserved Earlier Builds:** `Builds/Echoverse.exe` and `Builds/RealisticOverhaul/Echoverse.exe` left completely intact.

---

## 2. Continuous 600-Second Active Soak Execution (`-immersiveSoakTest 600`)
Launched directly from the compiled Windows64 player at `1920x1080` windowed (`-screen-width 1920 -screen-height 1080 -screen-fullscreen 0`), exercising continuous live gameplay cycles (foot walking, mounted horseback climb along Mountain Lake Switchback Trail, Highland Lake rowing, winter freeze transitions, storm/lightning hydrology, Night Celebration Aurora, and HUD/mode transitions).

### Telemetry Output (`Temp/StandaloneSoakLog.txt`)
- **Start Time (UTC):** `2026-12-04T14:46:29.1273393Z`
- **Total Duration:** **`604.4 seconds`** (2 full continuous gameplay circuits completed)
- **Total Frames Rendered:** **`154,021` frames**
- **Mid-Run Check (`t = 341.3s`):** `avgFPS = 279.1 FPS`, `mem = 435.6 MB`, `err = 0`
- **Completion Check (`t = 604.4s`):** `avgFPS = 281.8 FPS`, `mem = 437.7 MB` (`+2.1 MB` delta over 10 minutes — zero memory leak), `exceptions = 0`
- **Process Exit Code:** **`EXIT_CODE=0`**

---

## 3. Standalone Runtime Screenshots Verified (`Screenshots/ImmersiveRealisticWorld/Standalone/`)
All 5 standalone soak captures were visually inspected via `read_file`:
- `Soak_01_SettlementExplorer.png` (`103 FPS`) — Clear Spring Exploration 3P (`0%` weather, crisp foliage & streetlamp)
- `Soak_02_SwitchbackClimb.png` (`325 FPS`) — Upright Explorer seated astride `Horse_Rideable` climbing open Switchback Trail
- `Soak_03_HighlandLakeBoat.png` (`180 FPS`) — Playable `Boat_PlayableLake` navigating across Highland Lake shore
- `Soak_04_WinterFrozenLake.png` (`183 FPS`) — Winter `-16.6 C` frozen Highland Lake ice shader & snow cover
- `Soak_05_NightDirectorView.png` (`73 FPS`) — World Director Mode `23:35` Night HUD & `AuroraSky triggered` timeline event
