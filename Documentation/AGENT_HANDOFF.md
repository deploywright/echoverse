# Echoverse — Agent Handoff

Written 2026-12-23. Read this file first, then `AGENTS.md`, `Documentation/MASTER_BACKLOG_STATUS.md`, and `.agents/skills/echoverse-unity-ops/SKILL.md`.

## Project
- Unity 6000.3.29f1, URP, Windows. Path: `D:\app\deploywright\echoverse\echoverse`. Remote: `https://github.com/deploywright/echoverse.git`.
- Canonical scene: `Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity`.
- Product language: **English only** (voice, commands, dialogue, TTS, UI, docs). Persian support is explicitly cancelled by the owner. Do not download multilingual models.
- Series: "Synthetic Worlds", S01E01 "I Built a World That Listens". Video planning folder: `E:\youtube.deploywright\Video_06_I_Built_a_World_That_Listens`.

## Git state
- Branch `master-backlog-overhaul-v2`, last pushed commit `f73b37b`. Older branch `master-backlog-overhaul` is at `89af4c1`.
- Always run `git rev-parse --abbrev-ref HEAD` before pushing, then confirm with `git ls-remote origin refs/heads/<branch>`.
- **Uncommitted changes exist and are NOT all mine.** Review each with `git diff` before committing:
  - Mine: `AGENTS.md`, `.agents/skills/echoverse-unity-ops/SKILL.md`, `Documentation/MASTER_BACKLOG_STATUS.md`, `DevelopmentFootage/FOOTAGE_INDEX.{csv,md}`.
  - From another session (unreviewed): `VillageEconomy.cs`, `VillageLife.cs`, new `VillageActivities.cs`, `EditModeWorldTests.cs`, `LivingValleyTests.cs`, `NPCAIService/engine/{prompt_builder,scheduler,schemas}.py`, `NPCAIService/tests/test_core.py`, `Stop-Echoverse.ps1`, `Scripts/owned_service.py`, `AgentScripts/SocialProbe.cs`, `ValleySkyProcedural.mat`.
  - `Assets/_Recovery/0 (1).unity` looks like an editor recovery file. Do not commit it without asking.
- Never touch `D:\app\deploywright\EchoverseReview_81cd337`.

## Done and verified
- Hoe swing: shaft tilt, blade-down, two-hand IK (`VillageLife.cs`, `VillageMarket.cs`). Footage DF-981..DF-983, frames inspected.
- 12 floating river boulders grounded (probe: 0 floaters over 0.08 m). Steep-slope sampling uses min of centre + 4 corners (`LivingValley.cs`).
- Offline English NPC TTS: `POST /tts` in `NPCAIService/server.py` (Windows David/Zira voices), played 3D-spatially by `ValleyAcoustics.cs`. Live check: spoken=1, spatial=True, pitch 1.0.
- Fixed Unity fake-null bug (`GetComponent ?? AddComponent`) in `ValleyAcoustics.cs`.
- 12 dye colours + height variety; 4 `ValleyTravelers` (population 16).
- `NPCAIService/config.json` `max_tokens` 280 (155 truncated JSON).
- Tests: AudioAIService pytest 13/13, NPCAIService pytest 15/15, Unity EditMode 24/24 (before the uncommitted changes above).

## Not done or not verified
1. **PlayMode tests (38) never finished.** A server restart interrupted them. Re-run with `test run --mode playmode --async-tests`.
2. **No standalone build** at `Builds/MasterBacklog/`. No long soak test.
3. Not visually confirmed: the narrow right river stream, the grey skyline cut behind the bell tower, and one mid-slope boulder that still looked slightly proud in `Screenshots/MasterBacklog_QA/v5_RiverBoulder_SteepSlope.png`.
4. No video footage of 3D TTS or travelers (only probes and screenshots). Archive per `AGENTS.md`.
5. TTS is not wired into the live NPC conversation queue; only manual `EnqueueNpcLine` was tested.
6. Real animation clips (sit, eat, cook, fish, hunt, fight, door), foot IK, lip sync, footsteps: not done. Only simple IK poses exist.
7. Residents differ only by clothing colour and height. No face/hair/beard variety. Travelers reuse the main character mesh.
8. More wildlife (herds, birds, fish).
9. Optional cleanup: dormant Persian code in `AudioAIService/ears/nlu.py` and the "EN/FA" label in the Audio AI panel. Re-run tests after removing.
10. Docs: `ASSET_CREDITS.md`, `MASTER_DECISION_REGISTER.md` review.

## Starting services
- Ollama `127.0.0.1:11434` (model `qwen3:4b-instruct`, 3 parallel slots), AudioAIService `:8765`, NPCAIService `:8766`. Use `Start-Echoverse.ps1` from an interactive PowerShell. Inside non-interactive agent shells, child processes die when the shell exits, so run them as daemons.
- In this environment, direct HTTP to `127.0.0.1` can return "Direct IP access is not allowed"; bypass the proxy (Python `ProxyHandler({})`).
- Unity commands: `unity command ... --project-path "D:\app\deploywright\echoverse\echoverse"`. Write C# helpers to a scratch folder and run with `script run --file <path> --entry Type.Method`. Details in the SKILL.md.

## Hard rules (from AGENTS.md)
- Never delete or overwrite `DevelopmentFootage/`, `Assets/Scenes/SampleScene.unity`, `Assets/AntigravityConnectionTest/`, existing `Builds/` and baseline `Screenshots/`.
- Capture a bug on video before fixing it. Unique timestamped filenames. Keep `FOOTAGE_INDEX.csv` and `.md` in sync. Verify each video with `ffprobe`. Back up the archive outside the repo.
- `[F8] [F9] [F10]` are reserved for the recorder. Keep the cursor locked in gameplay. Audio `pitch = 1.0f`.
- Never claim a visual fix works without looking at rendered frames. Report defects honestly.
- Update `Documentation/MASTER_BACKLOG_STATUS.md` after each milestone with real results.
