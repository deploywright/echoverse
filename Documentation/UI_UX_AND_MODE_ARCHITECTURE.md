# Echoverse — Exploration-First UI/UX & Mode Architecture

## 1. Design Philosophy: Uncluttered First-Second Immersion
Previously, Echoverse opened directly with a dense tabbed World Control workbench covering ~35% of the screen. Under this overhaul (`Assets/Echoverse/UI/EchoverseWorldHUD.uxml`, `.uss`, `Assets/Echoverse/Scripts/UI/EchoverseWorldHUDController.cs`):
- **Default Launch (`ImmersiveExploration`):** The viewport opens unobstructed (`>95%` clean 3D valley view) showing only:
  1. Compact top-left status pill (`explore-pill`): active mode/perspective (`EXPLORE 3P` / `EXPLORE 1P`), region, simulated clock, season, temperature, weather, current travel state (`On Foot`, `Mounted`, `Boating`), and live FPS.
  2. Top-right discreet quick triggers (`Controls [Tab]`, `Mode [F4]`).
  3. Bottom-center contextual prompt pill (`explore-prompt-pill`), visible **only** when near an interactable (`"Press [E] to Mount Horse"`, `"Press [E] to Board Highland Lake Boat"`, `"Press [E] to Toggle Water Gate"`, etc.).
  4. Bottom-left translucent keybind strip (`explore-hint-bar`).

---

## 2. Clean Keybindings & Input Isolation
- **`Tab` / `F1`:** Toggles the full World Control Workbench (`Sky`, `Hydro`, `Physics`, `Living`, `Events`, `World`), unlocking the cursor (`Cursor.lockState = None`) and pausing gameplay camera/WASD input (`ExperienceModeManager.IsUiBlockingGameplayInput == true`) so dragging sliders never rotates the camera or walks the explorer.
- **`F2`:** Toggles the Developer Telemetry & Capability Inspector (`dev-overlay`).
- **`F3`:** Opens the World Workbench directly onto Tab 6 (`page-world`) presenting all **21 Scenarios (`01–11` + `A–J`)** and all **12 Regions (`A–L`)**.
- **`F4`:** Cycles all 4 unified experience modes seamlessly while preserving one single persistent `WorldSimulationCore`:
  - `ImmersiveExploration` (grounded 1P/3P, equestrian mechanics, hazard reactions, ice lock)
  - `CreativeMode` (fast sprint, no startle/deep-water barriers, free atmospheric overrides)
  - `WorldDirectorMode` (external tactical camera + full HUD unlocked)
  - `CinematicMode` (smooth valley presentation orbit + live environmental events)
- **`Esc`:** Closes open drawers first, or toggles the centered `settings-modal` (Quality preset cycling `Low/Medium/High/Cinematic`, Camera FOV `45–85°`, Audio Volume `0–1`, Reset Valley).
- **`V`:** Toggles First-Person (`1P`) and Third-Person (`3P`) view in exploration modes.
