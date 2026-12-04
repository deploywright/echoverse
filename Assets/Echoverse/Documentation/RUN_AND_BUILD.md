# ECHOVERSE — Run, Rebuild & Verification Guide

## 1. Environment Requirements
- **Unity Editor:** `6000.3.29f1`
- **Render Pipeline:** Universal Render Pipeline (`URP 17.3.0`)
- **Primary Scene:** `Assets/Echoverse/Scenes/Echoverse.unity`
- **Preserved Non-Overhaul Scenes:** `Assets/Scenes/SampleScene.unity`, `Assets/AntigravityConnectionTest/` *(kept untouched)*
- **Main Code & Assets Root:** `Assets/Echoverse/`

---

## 2. Running in Unity Editor
1. Open project `d:\app\deploywright\echoverse\echoverse` in Unity `6000.3.29f1`.
2. Open `Assets/Echoverse/Scenes/Echoverse.unity` and press **Play**.
3. **Interactive Camera & UI Controls:**
   - **Orbit / Free Fly:** Hold **Right Mouse Button** + move mouse to look; **WASD / Q / E** to move (`Shift` boost); **Mouse Wheel** zooms.
   - **HUD Top Bar:** Switch **Sandbox / Scenarios (11) / Dev / Present (H)** modes, cycle graphics quality via **`Q: High`** (`Low`, `Medium`, `High`, `Cinematic`), toggle **`Auto-Cam`**, adjust time speed (`0.25x..15x`), **Pause**, or **Reset**.
   - **Left Drawer (`286px`):** Type into the quick search bar (`Filter regions & scenarios...`) to filter the 12 Valley Regions (`A–L`) or 11 verified Scenarios, collapse with `Hide`, or adjust Sky/Hydro/Physics/Living/Events sliders.
   - **Bottom Bar:** Toggle **`Timeline ▾`** to expand structured timestamped causal logs (`Time | Source -> Target | Region | Explanation`).
   - **Presentation Mode:** Press `H` or click **`Present (H)`** to hide main drawers; toggle captions or hide all UI via bottom-right pills.

---

## 3. Rebuilding Prefabs & Valley Scene (Editor Pipeline)
When modifying procedural meshes, materials, prefabs, or world layout under `Assets/Echoverse/Scripts/Editor/`:
1. Ensure Unity Editor is NOT in Play Mode.
2. Invoke `Echoverse.EditorTools.EchoverseAssetPrefabBuilder.BuildAll()` (from code or Unity menu if wired) to regenerate `84` prefabs, `9` animators, and `15` PBR materials.
3. Invoke `Echoverse.EditorTools.EchoverseValleyBuilder.BuildValleyScene()` to rebuild `Assets/Echoverse/Scenes/Echoverse.unity`.

---

## 4. Running Automated Tests
Run via Unity Test Runner UI (`Window > General > Test Runner`) or `unity command` CLI:
```powershell
unity command test run --mode editor
unity command test run --mode playmode --async-tests true
```
- **EditMode (`Assets/Echoverse/Tests/EditMode/EditModeWorldTests.cs`):** 19 unit, integration, regression, and failure tests.
- **PlayMode (`Assets/Echoverse/Tests/PlayMode/PlayModeWorldTests.cs`):** 7 full-scene runtime tests covering all 16 subsystems, 11 scenarios, reset persistence, quality presets, camera clamping, and null guards.

---

## 5. Building & Smoke-Testing Standalone Windows64 Binary
- **Build Target:** `StandaloneWindows64` (`Builds/Echoverse.exe`, scene `Assets/Echoverse/Scenes/Echoverse.unity`):
```powershell
unity command build run --target StandaloneWindows64 --output-path Builds/Echoverse.exe --confirm true
```
- **Run Automated Standalone `-smokeTest` CLI Verification:**
```powershell
.\Builds\Echoverse.exe -smokeTest -logFile Builds\StandaloneSmokeTest.log
```
  The `-smokeTest` harness boots the standalone player, cycles through Clear Day (`High`), Heavy Rain + Obstructed Flood (`Medium`), and Night Celebration + Presentation (`Cinematic`), writes screenshots into `Screenshots/Standalone/`, logs summary telemetry (`Rain`, `Flood`, `Fireworks`, `Lanterns`, `Actions=31`), and exits cleanly with exit code `0`.
