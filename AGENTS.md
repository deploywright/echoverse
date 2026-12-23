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
6. **Protect the Archive:** Never clear `DevelopmentFootage/` during rebuilds, scene regeneration, Temp cleanup, QA recapture, standalone builds, or branch operations. Large media files stay excluded from normal Git tracking via `.gitignore`.
7. **Raw Evidence Only:** Do not bake memes, music, zoom effects, or editorial overlays onto archived footage.
8. **External Timestamped Backups:** Keep non-destructive timestamped backups of `DevelopmentFootage/` outside the Unity project and outside the Git working tree (`echoverse_DevelopmentFootage_Backups/DevelopmentFootage_YYYYMMDD_HHMMSS/` via `Echoverse > Dev Footage > Backup DevelopmentFootage Outside Repo`). Never overwrite prior backups.
9. **Reserved Conflict-Free Hotkeys:** `[F8]`, `[F9]`, and `[F10]` are permanently reserved for `DevFootageRecorder` and MUST NEVER be bound by gameplay, UI, camera, or developer controls.
10. **Pre/Post Event Context & Game Audio:** Rolling `[F9]` capture must retain ~15 seconds prior to interesting events plus a post-event tail (~5s) showing the full outcome, muxing live `AudioListener` DSP audio whenever audio playback is unmuted/available.
11. **Automated QA / Scenario / Soak / Build Integration:** Visual QA (`EchoverseQARunner`, `ImmersiveVisualQACapture`), `ImmersiveSoakHarness`, `WorldScenarioDirector`, and build verification (`BuildStandaloneWithArchiveVerification`) must automatically preserve prior QA outputs, anomalies, exceptions, and logs without overwriting `DevelopmentFootage/`. Every new video must be verified with `ffprobe` and confirmed in both `FOOTAGE_INDEX.md` and `FOOTAGE_INDEX.csv` (`Verify Archive Integrity`).

### Available Capture Tooling
- **Editor Menu:** `Echoverse > Dev Footage > Capture Bug Before Fix (Game View PNG)`, `Capture Fix After Verification (Game View PNG)`, `Toggle Continuous PlayMode Recording [F8]`, `Start Rolling 15s Buffer (PlayMode)`, `Save Last 15s Rolling Buffer Clip [F9]`, `Open DevelopmentFootage Archive`, `Verify Archive Integrity`, `Backup DevelopmentFootage Outside Repo`, `Build Standalone With Archive Guard`.
- **PlayMode Hotkeys (Opt-In):** `[F8]` Start/Stop raw video+audio capture, `[F9]` start / save rolling ~15s pre-event + ~5s post-event MP4 clip, `[F10]` instant unique bug/blooper PNG capture. Zero runtime overhead when idle.

---

## 3. Quality Acceptance, Audio Verification & Exploration Invariants
1. **Direct Inspection Over Assumptions:** Never claim a visual, animation, or audio fix is complete solely because a script compiles, a prefab exists, or a test passes. Inspect rendered Play Mode frames visually and listen directly to every newly added or replaced audio clip (`read_file` on `.wav`/`.ogg`/`.mp3`) before importing into `Assets/` to catch speech slates, hiss, synth pads, chiptune fallbacks, clicks, or mismatched sounds.
2. **Time-of-Day & Weather Audio Gating:** Gate ambient fauna loops (e.g., birds vs. night crickets) in `ValleyEnvironmentVisualController` against `TimeOfDayHours`, precipitation, and season; do not leave nocturnal loops set to `playOnAwake = true`. Keep playback `pitch = 1.0f` regardless of simulation clock speed.
3. **Standard Exploration & Grounding Invariants:**
   - Keep `CursorLockMode.Locked` (`visible = false`) during active gameplay (`ImmersiveExploration` / `CreativeMode`) so mouse look works without holding RMB, unlocking only when drawers/map/settings/`WorldDirectorMode`/`CinematicMode` are open, with a 1-frame cursor-lock delta-spike guard.
   - Maintain a single `[E]` input owner (`PlayerInteractionSystem`) with same-frame toggle guards (`_lastToggleFrame`) in `HorseMountSystem` so one press never mounts and immediately dismounts or vice versa.
   - Measure visual grounding from the lowest baked mesh vertex (boots/hooves) to terrain (`~0.00m` gap), compensate `CharacterController.skinWidth` (`0.02f`) with `minMoveDistance = 0f`, and use non-self-hitting `RaycastNonAlloc` for ground snapping.
4. **External Media Licensing & Attribution:** Verify Public Domain / CC0 / CC-BY license metadata before adding external assets, log exact source URLs, authors, and licenses in `Documentation/ASSET_CREDITS.md`, and archive replaced defective media in `DevelopmentFootage/` first.

---

## 4. Collaboration, Discussion-Only Turns & Git/LFS Hygiene
1. **Discussion-Only Respect:** When the user explicitly asks to discuss, brainstorm, or inspect without implementing changes, do not edit files, trigger builds, or launch heavy autonomous workflows — reply directly in chat text.
2. **Large Archives & LFS:** Keep bulky bundles (`Screenshots/*.zip`, `Screenshots/*.7z`, `Documentation.zip`) and `DevelopmentFootage/` binary media excluded in `.gitignore` while keeping `FOOTAGE_INDEX.{csv,md}` tracked. Expect `git push` on `realistic-living-world` to transfer large LFS objects (`~1.8 GB`); monitor async pushes to completion instead of canceling prematurely.
3. **Verify Active Branch Before Pushing:** Never push a hardcoded branch name from memory. Run `git rev-parse --abbrev-ref HEAD` before `git push` and confirm the pushed SHA with `git ls-remote origin refs/heads/<branch>`.
