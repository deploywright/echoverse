# Echoverse — Development Footage Preservation Policy

**Status:** Mandatory Active Policy Across All Future Echoverse Stages  
**Scope:** Unity Editor work, visual QA, bug fixes, playtesting, automated test failures, standalone builds, and YouTube devlog production.

---

## 1. Core Principle
**Fix the bugs. Keep the evidence. Preserve the journey.**  
Bugs, broken animations, shader accidents, terrain anomalies, hilarious edge cases, and early prototype iterations are first-class storytelling assets. Resolving a defect must **never** delete or overwrite the evidence showing that defect in action.

---

## 2. Mandatory Capture-Before-Fix Workflow
Before modifying code, shaders, prefabs, or terrain to fix any observable runtime or visual defect:
1. **Capture & Preserve First:** Run `Echoverse > Dev Footage > Capture Bug Before Fix` (or `[F10]` / `[F9]` rolling clip save in Play Mode) to store a unique timestamped screenshot or `1920x1080` MP4 under `DevelopmentFootage/` (`01_Bloopers/`, `02_VisualBugs/`, `03_PhysicsFails/`, or `04_AnimationFails/`).
2. **Preserve Context:** Record exact Git commit/branch, timestamp, scene/scenario, expected vs. actual behavior, and root cause hypothesis.
3. **Save Failure Logs:** Copy failing console stack traces or test assertions into `DevelopmentFootage/10_Recovery/Logs/` when useful.
4. **Implement & Verify Fix:** Edit, recompile, rebuild if required, and verify automated tests pass cleanly.
5. **Capture Fixed After-State:** Capture the corrected behavior with a matching unique filename in `07_FirstSuccesses/` or `08_BeforeAfter/`.
6. **Link & Index:** Update `DevelopmentFootage/FOOTAGE_INDEX.md` and `DevelopmentFootage/FOOTAGE_INDEX.csv` linking Before (`BUG`) and After (`FIXED`) items.

*(Exception: If capturing a blocking crash or non-renderable failure is technically impossible, document the limitation in `RECOVERY_REPORT.md` / `FOOTAGE_INDEX.md` and proceed without delaying critical engineering work.)*

---

## 3. No-Overwrite & Unique Filename Rules
- **NEVER** overwrite files inside `DevelopmentFootage/` or replace older QA captures without archiving them first.
- Every preserved capture MUST follow:
  `YYYYMMDD_HHMMSS_CATEGORY_SHORT_DESCRIPTION_COMMIT.ext`
  *(Example: `20261204_190500_ANIMATION_REPRODUCED_Spine2SidewaysHorseRider_d63410c.mp4`)*
- Temporary frame dumps (e.g. `Temp/DevFootageBuffer/`, `Temp/VidFrames_*`) may only be deleted **after** encoding, `ffprobe` verification, and archival inside `DevelopmentFootage/`.

---

## 4. Archive Structure & Recording Quality Targets
- **Target Specs (when practical):** `1920x1080` or higher, `30–60 fps`, H.264 `.mp4` (`yuv420p`), preserving original game audio with several seconds of before/after context (`10–30s` clips preferred).
- **Authentic Low-Spec Preservation:** Never discard, upscale-replace, or edit-over genuine historical footage simply because its resolution/FPS was lower (e.g. `960x540 @ 6fps`). No memes, sound effects, music overlays, or editorial crops inside raw archived files.
- **Original vs. Reproduced Honesty:** Historical issues recreated after the fact in isolated environments MUST be labeled **`REPRODUCED`**, never **`ORIGINAL`**.

- **Pre/Post Context & Audio:** Rolling `[F9]` captures preserve ~15 seconds of pre-event gameplay plus a ~5-second post-event continuation tail showing the full outcome, and capture real `AudioListener` PCM game audio (`48000 Hz`, stereo AAC) whenever unmuted audio output is active.
- **Pipeline Integration:** Automated visual QA (`EchoverseQARunner`, `ImmersiveVisualQACapture`), soak testing (`ImmersiveSoakHarness`), scenario testing (`WorldScenarioDirector`), and build verification (`DevFootageEditorTools.BuildStandaloneWithArchiveVerification`) automatically archive prior QA batches before overwriting, preserve runtime exceptions/anomalies, and validate zero loss across builds and Temp cleanup.
- **External Non-Destructive Backups:** Periodic timestamped full copies of `DevelopmentFootage/` MUST be kept outside the Unity project and outside the Git working tree (`D:\app\deploywright\echoverse_DevelopmentFootage_Backups\DevelopmentFootage_YYYYMMDD_HHMMSS`). Never delete or overwrite older backups.
- **Media Validation & Dual Index Sync:** New MP4 captures must pass `ffprobe` (H.264/AAC stream, duration, resolution, FPS) and playback/frame inspection, and every entry must synchronize both `FOOTAGE_INDEX.csv` and `FOOTAGE_INDEX.md` (`Verify Archive Integrity` must report `missing=0` and `mdSynced=True`).
- **Reserved Hotkeys:** `[F8]`, `[F9]`, and `[F10]` are reserved globally for footage capture and must not conflict with gameplay, camera, or UI controls.

---

## 5. Archive Protection
- `DevelopmentFootage/` media binaries (`*.mp4`, `*.png`, `*.jpg`, `*.zip`, `*.wav`) are excluded from normal Git tracking via `.gitignore` while index/policy files (`FOOTAGE_INDEX.md`, `FOOTAGE_INDEX.csv`, `PRESERVATION_POLICY.md`, `RECOVERY_REPORT.md`) remain tracked.
- Never wipe `DevelopmentFootage/` during `EchoverseValleyBuilder` rebuilds, `EchoverseAssetPrefabBuilder` regeneration, QA re-captures, test runs, standalone builds, or Temp cleanup.
- Never upload footage externally or capture credentials, API keys, or unrelated desktop windows.
