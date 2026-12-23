---
name: echoverse-unity-ops
description: >-
  Echoverse-specific Unity 6000.3.29f1 Pipeline CLI, PowerShell, rig, audio
  auditing/replacement, and DevFootage archive verification workflow. Activate
  when running commands, scripts, Play Mode checks, tests, or replacing audio
  in d:\app\deploywright\echoverse\echoverse.
---

# Echoverse Unity Ops Runbook

## 1. Unity Pipeline CLI (`6000.3.29f1`) on Windows PowerShell
- Always pass `--project-path "D:\app\deploywright\echoverse\echoverse"`.
- **Play Mode group:** Use `editor.playmode start --run-in-background true`, `editor.playmode pause`, and `editor.playmode stop` (NOT `playmode stop`; there is no `editor.playmode status` command).
- **Status & console commands:** Use `editor status` (NOT `editor ping`), `script recompile_status` (underscore, NOT hyphen), `console get --level error --tail <N>` (NOT `--limit`), and `test run --mode EditMode` / `test status` (NOT `tests list`).
- **C# execution:** Write `.cs` helpers outside `Assets/` (conversation `scratch/` or `AgentScripts/`) and run `script run --file <path> --entry Namespace.Type.Method` or `script eval --file <path>`. Never pass multi-line or double-quoted C# via PowerShell inline `--code`, and never pass `--code` and `--file` together.
- **After `script recompile`:** Poll `console status` until `compiling: false` and `compilationFailed: false` before invoking `script run` / `script eval` to avoid domain-reload disconnects.
- **Tests:**
  - EditMode: `test run --mode EditMode` (or `editor`)
  - PlayMode: always pass `--async-tests` (sync HTTP drops on domain reload), then poll `test status --detail full`. `--filter` is plain case-insensitive substring matching (pipe regex `A|B` is not supported).
  - **Offline UPM noise caveat:** Periodic `[Error] Request [GET https://packages.unity.com/-/api/search] failed because it lacks valid authentication credentials` fires from `EditorApplication:Internal_CallUpdateFunctions()`. Always inspect the failure `message`/`stackTrace` before blaming gameplay code, and never bypass auth/credentials.

## 2. Echoverse Code & Rig Gotchas
- **`NavMeshPath`:** Never initialize `new NavMeshPath()` in a field initializer or MonoBehaviour constructor (`UnityException`). Allocate in `Awake()` with `??=` lazy guard.
- **`Player_Explorer` Generic rig:** `animator.avatar` is `null`; `animator.GetBoneTransform(...)` throws `InvalidOperationException`. Resolve `RightArm`, `RightForeArm`, `RightHand`, and `Head` via child Transform name search.
- **`Cursor` namespace collision:** Avoid bare `using UnityEngine.UIElements;` in files referencing `UnityEngine.Cursor`; qualify `UnityEngine.UIElements.*` explicitly.
- **Simulation clock:** `WorldSimulationCore.TimeOfDayHours` is read-only externally; use `WorldEngineHub.Instance.Core.SetTimeOfDay(hours)`.
- **Unity fake-null with `??`:** Never write `GetComponent<T>() ?? gameObject.AddComponent<T>()` — C# `??` bypasses Unity's overloaded `==` operator and can return a fake-null component (e.g. broke `ValleyAcoustics.cs` with `MissingComponentException` every frame). Use `var c = go.GetComponent<T>(); if (!c) c = go.AddComponent<T>();`.
- **Pitched tools & `LookRotation`:** `Quaternion.LookRotation(forward, upwards)` preserves `forward` and orthogonalizes `upwards` away. For angled props/tools (e.g. farming hoe in `VillageLife.cs`), compute `forward = Vector3.Cross(up, right).normalized` first.
- **Localhost proxy bypass (`127.0.0.1`):** In this shell environment, direct HTTP calls can fail with `400 Direct IP access is not allowed`. Bypass proxies with `urllib.request.build_opener(urllib.request.ProxyHandler({}))` in Python or `--noproxy "*"` in `curl`.
- **`NPCAIService` structured JSON budget:** Keep `llm.max_tokens >= 280` in `NPCAIService/config.json` for `qwen3:4b-instruct` resident intention replies (`155` caused `JSONDecodeError: Unterminated string`).

## 3. Audio Audit & Clean Replacement Workflow
1. Enumerate durations/sample rates/channels with `ffprobe` and inspect every looping/active clip via `read_file` (listening directly for speech, hiss, synth pads, chiptune fallbacks, or clicks).
2. Archive defective original clips under `DevelopmentFootage/01_Bloopers/` with unique timestamped names (`YYYYMMDD_HHMMSS_BLOOPER_ORIGINAL_<Desc>_<Commit>.wav`) and append synced rows to both `FOOTAGE_INDEX.csv` and `FOOTAGE_INDEX.md` before replacing.
3. When downloading from Wikimedia Commons (`https://commons.wikimedia.org/w/api.php`), send a descriptive `User-Agent` header and verify `extmetadata.LicenseShortName` (`Public domain`, `CC0`, `CC BY`).
4. Trim past intro slates, crossfade loop edges (`1.5s` equal-power), normalize cleanly (`44100 Hz` 16-bit PCM WAV), verify with `ffprobe`, and **listen to every final WAV via `read_file`** before copying into `Assets/`.
5. Update `Documentation/ASSET_CREDITS.md` and call `AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate)` while NOT in Play Mode.
6. Verify daytime vs. nighttime fading live in Play Mode (e.g., `10:30` birds on / crickets off; `22:00` crickets on / birds off).

## 4. Archive Integrity Check
- Call `Echoverse.EditorTools.DevFootageEditorTools.VerifyArchiveIntegrity()` (NOT `DevFootageArchiveTools`).
- Confirm `missing=0` and `mdSynced=True`, and keep the `Total Indexed Items` header in `DevelopmentFootage/FOOTAGE_INDEX.md` synchronized with `FOOTAGE_INDEX.csv`.
