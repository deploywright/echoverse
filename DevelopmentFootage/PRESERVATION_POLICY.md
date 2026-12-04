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

---

## 5. Archive Protection
- `DevelopmentFootage/` media binaries (`*.mp4`, `*.png`, `*.jpg`, `*.zip`, `*.wav`) are excluded from normal Git tracking via `.gitignore` while index/policy files (`FOOTAGE_INDEX.md`, `FOOTAGE_INDEX.csv`, `PRESERVATION_POLICY.md`, `RECOVERY_REPORT.md`) remain tracked.
- Never wipe `DevelopmentFootage/` during `EchoverseValleyBuilder` rebuilds, `EchoverseAssetPrefabBuilder` regeneration, QA re-captures, test runs, standalone builds, or Temp cleanup.
- Never upload footage externally or capture credentials, API keys, or unrelated desktop windows.
