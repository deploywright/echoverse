# Echoverse — Development Footage Recovery & Historical Incident Report

**Audit Date:** `2026-12-04`  
**Active Repository Commit Preserved Unchanged:** `d63410c` (`immersive-realistic-world`)  
**Total Archived Items Indexed:** `69` items in [FOOTAGE_INDEX.md](FOOTAGE_INDEX.md) and [FOOTAGE_INDEX.csv](FOOTAGE_INDEX.csv) (`65 ORIGINAL`, `4 REPRODUCED`)

---

## 1. Recovery Audit Summary (Sources Checked)
1. **Conversation Media Log Cache (`.system_generated/logs/media/`):** **HIGH-VALUE RECOVERY.** Recovered `21` original stage screenshots that had been overwritten during iterative QA passes — including the first-pass and second-pass Gate 6 blooper captures (`SoldierLocomotion` jumping-jack pose, `85°` sideways `spine_2` horse rider, `+1.061m` hovering rider boots, elevated `modular_wooden_pier` dock trap, multi-masted `ship_pinnace`, narrow switchback trench walls, floating lake polygon, silvery `Shrub_Searsia`, plus earlier Day-1 primitive sphere trees, floating trees in fog, unfinished `House_3` box tower, and polka-dot backface grass).
2. **Git History & Cached Git LFS Objects (`.git/lfs/objects/` @ `7a2edf7`):** **RECOVERED.** All `9` historical Stage 2 gameplay MP4 clips (`01_WeatherTransitions.mp4` – `09_NightCelebration.mp4`, `960x540 @ 6fps`, `3.0s`) and `Gallery.zip` (`57.2 MB`) pruned in `d63410c` were recovered byte-for-byte into `DevelopmentFootage/10_Recovery/GitLFS_7a2edf7_Videos/`.
3. **Preserved Project Screenshot & Video Trees (`Screenshots/`):** **INTACT.** Audited `Screenshots/`, `Baseline/`, `BeforeAfter/`, `BeforeOverhaul/` (`32`), `Gallery/` (`32`), `Overhaul/` (`57`), `RealisticOverhaul/` (`38` + `12 BeforeAfter` + `10 Standalone` + `9 Videos`), `Videos/` (`16` MP4s), and `ImmersiveRealisticWorld/` (`Baseline` + `16` + `5 Standalone` + `3 Videos`). Key milestones & before/after sets copied cleanly into `DevelopmentFootage/07_FirstSuccesses/`, `08_BeforeAfter/`, and `09_RawGameplay/`.
4. **Windows Recycle Bin (`D:\$RECYCLE.BIN`):** Inspected all 5 archived `.zip` files (`Gallery.zip`, `Overhaul.zip`, `Standalone.zip`, `RealisticOverhaul.zip`, `Documentation.zip`). Byte-count comparison confirmed every internal file matches the intact `Screenshots/` / `Documentation/` directories on disk (`0` missing files).
5. **Preserved Standalone Builds (`Builds/`):** Confirmed intact: `Builds/Echoverse.exe`, `Builds/RealisticOverhaul/Echoverse.exe`, `Builds/ImmersiveRealisticWorld/Echoverse.exe`.

---

## 2. Permanently Unavailable Original Footage (Honest Disclosure)
- **`Temp/VidFrames_Immersive/` & Earlier `Temp/` Frame Dumps:** Raw uncompressed frame folders cleaned after MP4 encoding; the encoded MP4 outputs remain intact.
- **Uncompressed Original `.png` Masters of Gate 6 Pass 1 & Pass 2 Bugs:** Overwritten in `Screenshots/ImmersiveRealisticWorld/` on subsequent re-captures prior to archival; preserved instead as genuine original `.jpg` captures recovered from `.system_generated/logs/media/` (`DF-016`–`DF-025`).
- **`SoldierLocomotion.fbx` Cross-Rig Jumping-Jack Motion MP4:** `SoldierLocomotion.fbx` was permanently deleted from `Assets/Echoverse/Art/Immersive/Characters/` before commit `d63410c` and omitted from Git LFS; therefore the **ORIGINAL** recovered screenshot (`DF-016`) exists, while live jumping-jack **MP4 motion** cannot be faithfully re-recorded from repository assets without recreating third-party input files.

---

## 3. Historical Incident Inventory & Evidence Classification

### A. Incidents Supported by RECOVERED ORIGINAL Footage
| Incident | Era / Commit | Archived Evidence | Status |
|---|---|---|---|
| Primitive Unity sphere trees & unlit flat blue flood quad | Stage 0 (`22a93eb_pre`) | `DF-005`, `DF-006` (`05_FailedExperiments/`) | Resolved (Evolved) |
| Pitch-black ground horizon on early preview playtest | Stage 1 (`22a93eb`) | `DF-007` (`01_Bloopers/`) | Resolved |
| Stylized cyan oval gizmo floating over blocky toy bridge | Stage 1 (`22a93eb`) | `DF-008` (`05_FailedExperiments/`) | Resolved |
| Dozens of low-poly white/green trees floating high in fog | Stage 2 (`02ebdf6`) | `DF-009` (`01_Bloopers/`) | Resolved |
| Unfinished crate-tower `House_3.glb` in asset validation grid | Stage 3 (`379c5b2`) | `DF-010` (`06_BehindTheScenes/`) | Resolved (`House_1` used) |
| Artificial straight mountain walls isolating upper lake (`0` trails) | Stage 3 (`379c5b2`) | `DF-011` (`05_FailedExperiments/`), `DF-038` | Resolved (Switchback carved) |
| Artificial procedural cylinder tree trunks & bough cards | Stage 3 (`7a2edf7`) | `DF-012`, `DF-038`, `DF-039` | Resolved (Poly Haven GLBs) |
| Subdivided low-poly Quaternius deer beside floating cyan creek strip | Stage 3 (`7a2edf7`) | `DF-013`, `DF-040` | Visuals documented (Deer limitation noted) |
| Polka-dot dark backface-inverted meadow grass clumps | Stage 3 (`7a2edf7_pre`) | `DF-013`, `DF-015` | Resolved |
| `SoldierLocomotion.fbx` Humanoid retarget jumping-jack limb twist | Stage 4 (`d63410c_pre`) | `DF-016` (`04_AnimationFails/`) | Resolved (Blender Generic clips) |
| `85°` sideways `spine_2` horse rider hanging off neck | Stage 4 (`d63410c_pre`) | `DF-017` (`04_AnimationFails/`) | Resolved |
| Elevated `modular_wooden_pier` (`y=4.17m`) trapping Explorer underneath | Stage 4 (`d63410c_pre`) | `DF-018` (`01_Bloopers/`) | Resolved (Low-profile pier) |
| Oversized multi-masted `ship_pinnace` frigate at Highland Lake dock | Stage 4 (`d63410c_pre`) | `DF-019` (`01_Bloopers/`) | Resolved (`Boat.glb` rowboat) |
| Sheer vertical Switchback canyon trench walls (`outerWidth=9m`) | Stage 4 (`d63410c_pre`) | `DF-020`, `DF-022` | Resolved (`outerWidth=26m`) |
| Flat Highland Lake water disc protruding through south hillside | Stage 4 (`d63410c_pre`) | `DF-014`, `DF-016` | Resolved (South Earthen Berm) |
| Silvery-white glTF-specular `Shrub_Searsia` bushes (`BLEND` w/o alpha) | Stage 4 (`d63410c_pre` / `pre2`) | `DF-021`, `DF-025` | Resolved (RGBA cutout URP/Lit) |
| Hovering `+1.061m` pelvis offset boots floating above horse saddle | Stage 4 (`d63410c_pre2`) | `DF-023`, `DF-024` (`03_PhysicsFails/`) | Resolved (`RiderSeat.y=0.44f`) |

### B. Incidents Reproduced at `1920x1080 @ 30fps` in Isolated Runtime Environment (`REPRODUCED`)
Recorded transiently in PlayMode RAM against `d63410c` with zero edits to tracked repository assets/prefabs:
- `DF-001` (`20261204_190500_ANIMATION_REPRODUCED_Spine2SidewaysHorseRider_d63410c.mp4` — `10.0s`, `1920x1080 @ 30fps`)
- `DF-002` (`20261204_190510_PHYSICS_REPRODUCED_HoveringPelvisRider_d63410c.mp4` — `10.0s`, `1920x1080 @ 30fps`)
- `DF-003` (`20261204_190520_VISUAL_REPRODUCED_ShipPinnaceAndElevatedPierTrap_d63410c.mp4` — `10.0s`, `1920x1080 @ 30fps`)
- `DF-004` (`20261204_190530_VISUAL_REPRODUCED_SilveryFoliageAndProtrudingLake_d63410c.mp4` — `10.0s`, `1920x1080 @ 30fps`)

### C. Incidents Supported Only by Written Reports / Code Logs
- **Midnight Whole-Cottage Window Glow Bug** (`VISUAL_OVERHAUL_REPORT.md` §3.1 — resolved before final `RealisticOverhaul` captures via submesh-scoped `SetPropertyBlock`).
- **Switchback `outerWidth=26f` Over-Carving Boat Spawn Basin Depth** (`EditModeWorldTests.Navigation_All7Routes` caught `surfY = 39.2` vs `38.68 + 2 = 40.68` on `2026-12-04`; fixed by lake-basin protection mask in `WorldTopology.cs`).
- **Horse Recall & Deceleration / Camera Framing Jumps** (resolved iteratively in `HorseController.cs` & `UnifiedCameraSystem.cs` during Stage 4 unit/PlayMode testing without separate blooper video).
- **Early Stale `UnityEditor` Scene Rebuild Hang & `AnimationEvent` Audio Pitch Edge Cases** (`TEST_REPORT.md` / `PlayModeWorldTests.MusicReactive`).

---

## 4. Hardened Recording, Audio Tap, Backup & Pipeline Integration
1. **[DevFootageRecorder.cs](file:///d:/app/deploywright/echoverse/echoverse/Assets/Echoverse/Scripts/Tools/DevFootageRecorder.cs):** Lightweight opt-in runtime capture (`[F8]` continuous video+audio MP4 to `DevelopmentFootage/06_BehindTheScenes/`, `[F9]` 15s pre-event rolling buffer + 5s post-event outcome MP4 to `DevelopmentFootage/01_Bloopers/`, `[F10]` instant unique PNG to `DevelopmentFootage/01_Bloopers/`). Uses background TGA frame writes + wall-clock `ffconcat` timing so PlayMode stays fluid and both `FOOTAGE_INDEX.csv` & `FOOTAGE_INDEX.md` stay synchronized (`DF-065`–`DF-069` verified).
2. **[DevFootageAudioTap.cs](file:///d:/app/deploywright/echoverse/echoverse/Assets/Echoverse/Scripts/Tools/DevFootageAudioTap.cs):** Dynamically attaches to `AudioListener` during capture/buffering and captures real `48000 Hz` stereo PCM audio via `OnAudioFilterRead` (`[F8]` mean `-19.6 dB` / max `-4.5 dB`; `[F9]` mean `-19.5 dB` / max `-1.9 dB`). Falls back cleanly to video-only (`SilentOrUnavailable`) in headless `-batchmode` or muted audio environments.
3. **[DevFootageEditorTools.cs](file:///d:/app/deploywright/echoverse/echoverse/Assets/Echoverse/Scripts/Editor/DevFootageEditorTools.cs):** Provides `Echoverse > Dev Footage` menu commands, dual CSV/Markdown integrity verification (`VerifyArchiveIntegrity()`), non-destructive external backups (`D:\app\deploywright\echoverse_DevelopmentFootage_Backups\`), QA pre-overwrite guards (`ArchiveExistingDirectoryBeforeOverwrite`), and `BuildStandaloneWithArchiveVerification()`.
4. **Pipeline Integrations:** Wired into [ImmersiveVisualQACapture.cs](file:///d:/app/deploywright/echoverse/echoverse/Assets/Echoverse/Scripts/Editor/ImmersiveVisualQACapture.cs), [EchoverseQARunner.cs](file:///d:/app/deploywright/echoverse/echoverse/Assets/Echoverse/Scripts/Editor/EchoverseQARunner.cs), [WorldScenarioDirector.cs](file:///d:/app/deploywright/echoverse/echoverse/Assets/Echoverse/Scripts/Systems/WorldScenarioDirector.cs), and [ImmersiveSoakHarness.cs](file:///d:/app/deploywright/echoverse/echoverse/Assets/Echoverse/Scripts/Exploration/ImmersiveSoakHarness.cs). Legacy `[F9]` conflict in [EchoverseHUDController.cs](file:///d:/app/deploywright/echoverse/echoverse/Assets/Echoverse/Scripts/UI/EchoverseHUDController.cs) moved cleanly to `[F6]`.
