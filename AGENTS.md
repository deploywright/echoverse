# ECHOVERSE — Project Agent Instructions (`AGENTS.md`)

All AI coding agents, technical artists, and automated assistants working inside `d:\app\deploywright\echoverse\echoverse` MUST obey these project-level instructions.

---

## 1. Preserved Project Assets & Baseline Guards
Never delete, overwrite, or corrupt the following preserved baseline deliverables:
- [Assets/Scenes/SampleScene.unity](Assets/Scenes/SampleScene.unity)
- `Assets/AntigravityConnectionTest/`
- `Builds/Echoverse.exe` and `Builds/RealisticOverhaul/Echoverse.exe`
- `Screenshots/BeforeOverhaul/` and `Screenshots/RealisticOverhaul/`
- All `DevelopmentFootage/` contents

---

## 2. Mandatory Development Footage Preservation Policy (Permanent)
Echoverse development is documented for YouTube devlog storytelling (`DevelopmentFootage/`). Fixing a bug must **never** silently destroy evidence of the bug. Full rules live in [DevelopmentFootage/PRESERVATION_POLICY.md](DevelopmentFootage/PRESERVATION_POLICY.md).

Every agent MUST:
1. **Capture Before Fixing:** Before editing code, prefabs, shaders, or terrain to resolve a visible visual, animation, physics, or UI defect, capture and archive the defective behavior in `DevelopmentFootage/` (`01_Bloopers/`, `02_VisualBugs/`, `03_PhysicsFails/`, or `04_AnimationFails/`) alongside commit hash, log context, and expected vs. actual behavior.
2. **Never Overwrite Historical Footage:** Every file in `DevelopmentFootage/` MUST use a unique filename (`YYYYMMDD_HHMMSS_CATEGORY_SHORT_DESCRIPTION_COMMIT.ext`). Never delete or replace earlier QA captures during recapture runs without archiving previous evidence first.
3. **Archive Intermediate Visual Results:** Preserve surprising failed experiments, broken animations, bizarre camera angles, shader glitches, and first successes — not just polished end results.
4. **Maintain Dual Metadata Indexes:** Keep both [DevelopmentFootage/FOOTAGE_INDEX.md](DevelopmentFootage/FOOTAGE_INDEX.md) and [DevelopmentFootage/FOOTAGE_INDEX.csv](DevelopmentFootage/FOOTAGE_INDEX.csv) synchronized whenever new captures are archived.
5. **Honest Classification (`ORIGINAL` vs. `REPRODUCED`):** Distinguish authentic historical captures (`ORIGINAL`) from bug recreations recorded later in isolated environments (`REPRODUCED`). Never fabricate bug history.
6. **Protect the Archive:** Never clear `DevelopmentFootage/` during rebuilds, scene regeneration, Temp cleanup, test execution, or branch operations. Large media files stay excluded from normal Git tracking via `.gitignore`.
7. **Raw Evidence Only:** Do not bake memes, music, zoom effects, or editorial overlays onto archived footage.

### Available Capture Tooling
- **Editor Menu:** `Echoverse > Dev Footage > Capture Bug Before Fix (Game View PNG)`, `Capture Fix After Verification (Game View PNG)`, `Toggle Continuous PlayMode Recording [F8]`, `Start Rolling 15s Buffer (PlayMode)`, `Save Last 15s Rolling Buffer Clip [F9]`, `Open DevelopmentFootage Archive`, `Verify Archive Integrity`.
- **PlayMode Hotkeys (Opt-In):** `[F8]` Start/Stop raw capture, `[F9]` start / flush rolling 15-second pre-event buffer to `DevelopmentFootage/`, `[F10]` instant bug/blooper PNG capture. Zero runtime overhead when idle.
