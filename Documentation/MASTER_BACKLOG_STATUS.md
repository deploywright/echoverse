# Echoverse Master Backlog — Honest Implementation & Verification Status

**Active Branch:** `master-backlog-overhaul-v2` (branched from `master-backlog-overhaul` at `89af4c1`)  
**Scope:** End-to-end execution of the 18-section / 13-phase Master Backlog.

---

## Completed & Verified (Code + Tests)

| Area | Implemented | Verification |
|---|---|---|
| **Branch & Audit (Phase 1)** | Verified `codex/living-valley` (`94dd6a5`) already merged `audio-ai-service` & `npc-ai-service`. Created `master-backlog-overhaul`, committed `/learn` rules (`AGENTS.md`, `.agents/skills/echoverse-unity-ops/SKILL.md`). | `git status`, `git log`, baseline `pytest` (`AudioAI` 9/9, `NPCAI` 9/9). |
| **Deep NPC Traits & Drift (1.2)** | All 12 resident profiles in `NPCAIService/data/npcs.json` enriched with 8 numeric traits (`bravery`, `honesty`, `jealousy`, `greed`, `kindness`, `anger`, `curiosity`, `cooperation`), `beliefs`, `fears`, `interests`, `life_goal`, `gender`, `height_scale`, `build`, `home_id`. Clamped gradual drift via `apply_trait_drift()`. | `test_deep_personality_traits_and_drift` passed. |
| **Long-Term Memory & Rumors (1.3, 4.4)** | Upgraded `NPCMemoryStore` with `source_type` (`direct_observation`, `rumor`, `conversation`, `lesson`, `seed`, `outcome`), `confidence`, `importance`, `valence`, `origin_npc`, `hop_count`, forgetting decay (`prune_and_decay()`), rumor mutation (`mutate_rumor()`), and **strict separation of `pending_intentions` from factual `memories`**. | `test_forgetting_keeps_important_and_lessons`, `test_rumor_provenance_and_mutation`, `test_unexecuted_intention_never_logged_as_fact` passed. |
| **Autonomy, Anti-Repetition & Outcomes (1.1)** | Removed camera-proximity decision bias in `ValleySocial.cs`. Added multi-step goal chains (`short_term_goal`, `long_term_goal`, `plan_steps`), `abort_current`, anti-repetition filtering, stale request cancellation, dedup counters, and real `action_outcome` reporting (`ValleyAI.ReportOutcome`). | `test_perception_isolation_and_anti_repetition` + `NPCAIService` **15/15 passed**. |
| **Real Environmental Perception (1.4)** | Added `ValleyPerception.cs`: 140° FoV + `Physics.Linecast` LoS, hearing radius, visible activities, player/Echo detection, hazard/fire/storm/fight witnessing, usable resources, strict `perceived_by` event filtering. | Wired into `ValleySocial.cs` & `scheduler.py` (`test_perception_isolation_and_anti_repetition`). Unity compile/Play Mode pending task `6869`. |
| **Full Human Needs & Economy Chain (2.1, 3.x, 5.1, 5.2)** | Added `VillageEconomy.cs`: 11 human needs, expanded inventory (`wheat`, `flour`, `bread`, `fish`, `meat`, `herbs`, `wood`, `water`, `debt`), dynamic supply/demand pricing, crop weather damage, production chain (`farm -> wheat -> mill_grain -> flour -> bake -> bread -> buy`), and leisure/craft job rewards. | Wired into `VillageLife.cs` & `VillageMarket.cs`. Unity compile/Play Mode pending. |
| **Household Interiors (2.3)** | Added hinged door pivots, bed, table/stool, pantry shelf, and auto-toggling warm interior hearth lamp inside all 4 household cottages (`VillageLife.cs`). | Unity compile/visual Play Mode inspection pending. |
| **World Persistence & Sync (14)** | Added `VillagePersistence.cs`: atomic `.tmp` Save/Load, multi-slot (`slot_1`, etc.), `autosave` (180s), and synchronized Python `GET /snapshot` + `POST /snapshot/restore`. | Python API tested (`test_group_conversation_and_snapshot_api`). Unity compile/Play Mode pending. |
| **UI Bug Fix & Studio UI Suite (10.1–10.8)** | **Fixed real `[H]` hotkey collision** between `HorseMountSystem` whistle and `ValleyCameraDirector` Presentation Mode (moved Presentation toggle to `[P]`, synced `EchoverseWorldHUD.uxml`). Added `ValleyStudioUI.cs`: `[I]` NPC Inspector, `[U]` Audio AI Panel (with live EN/FA text test & sensitivity slider), `[F11]` AI Dashboard + Economy + Save/Load, `[O]` persistent Settings & Accessibility. Anti-overlap speech bubbles with name headers & clean filming toggle in `ValleySocial.cs`. | Unity compile/visual Play Mode inspection pending. |
| **Bilingual AudioAI & Semantic NLU (9.1–9.3)** | Added `AudioAIService/ears/nlu.py`: Persian (`fa`) + English (`en`) detection, indirect commands, multi-command parsing, context follow-ups (`more`, `stop it`, `بیشتر`, `بسه`), joke safety guard, negation guard, emotion/delivery (`whisper`/`shout`). Upgraded `WhisperSTT` with `transcribe_with_lang` + DC/hum cleanup. Added `GET /devices`, `POST /device`, `POST /sensitivity`, `POST /analyze_text`, `GET /metrics`. | `AudioAIService` **`13/13 passed` (5.76s)**. |
| **Little Listener / Echo Upgrade (8.1–8.3)** | Sculpted alpine scarf, brass collar bell, brow tufts, ear tips, layered plume tail, crystal pulse core, autonomous states (`Idle`, `Listening`, `Success`, `Confused`, `Scared`, `Joyful`, `Sleeping`), command-specific spin/hop/tuck animations, exposed `WorldAnchor` for perception. | Fixed `didApply` state bug. Unity compile/visual Play Mode inspection pending. |
| **Smart Director & Cinematic Camera (16.1–16.2)** | Added `SmartDirector.cs`: `[F12]` autonomous event scanner (fights, active LLM chats, jobs, aerial sweep), smooth `FollowNpc`, `Orbit`, `Dolly`, `OverShoulder`, `Aerial` modes, episode tag & shot metadata log. | Unity compile/visual Play Mode inspection pending. |
| **One-Command Launcher (15)** | Added `Start-Echoverse.ps1` (dependency check, Ollama model check + auto-start with parallel slots, AudioAI + NPCAI startup + `/health` wait, optional `-LaunchUnity`, `-CheckOnly`) and `Stop-Echoverse.ps1`. | `Start-Echoverse.ps1 -CheckOnly` **PASSED** (Python, deps, Ollama, AudioAI, NPCAI all verified live). |

---

## Verified in Live Play Mode (`Unity 6000.3.29f1`, `Echoverse_ProfessionalWorld`)

- **Pear tree horizontal trunk seam (`Orchard.cs`):** Replaced mismatched 2-cylinder join with a 7-point continuous tapered trunk + root flare. Visually verified in `Screenshots/MasterBacklog_QA/after_03_PearTree_NoSeam.png` — seam completely eliminated.
- **DF-975 / DF-976 Tool Grip & Hand Contact (`VillageLife.cs`):** Re-centered tool local origins at the palm grip center (`forearmDir * 0.068f + right * 0.018f`), angled farming hoe toward the soil bed, and added tools for `woodcut`, `carpentry`, `blacksmith`, `repair`, `fetch_water`, and `hunt`.
- **Rapid Starvation / Needs Bug (`VillageEconomy.cs`, `VillageLife.cs`):** Caught visually in `03_Panel_Inspector.png` (`Hunger 100%, Thirst 100%, Health 15%`). Balanced daily drift rates, added safe offline self-care when `NPCAIService` is disconnected, and re-verified in `after_04_Inspector_NeedsFixed.png` (`Hunger 51%, Thirst 30%, Fatigue 20%, Health 100%, Warmth 73%, Happiness 68%`).
- **English-First Audio AI & Studio UI (`ValleyStudioUI.cs`, `AudioAIService/ears/nlu.py`):** Default test prompt updated to `"Make it rain until sunset"`. Added/verified English negation (`"Don't make it rain"` → ignored) and compound multi-command (`"Let it drizzle until sunset, then clear up."`). Compacted AudioAI/Settings panels (`after_05_AudioAI_Compact.png`) and moved Studio hotkey pill to empty bottom-right corner to prevent overlapping `Controls [Tab]` / `Mode [F4]` or the bottom controls bar.
- **Household Interior Check (`after_02_HouseholdInterior_Day.png`):** Verified hinged door opening cleanly into furnished interior (table, pantry, hearth). Honest visual defect recorded: prototype hut gable wall has a small open triangle under the roof & blocky primitive garden crops (`after_01_BellSquare_Echo_Day.png`) — queued for Section 12.4 art replacement.
- **Echo Companion (`LittleListener.cs`):** Visually verified in `after_01` / `after_03` / `after_04` / `after_05` — scarf, brass collar bell, brow tufts, ear tips, and layered plume tail render cleanly with truthful `Echo offline` badge.
- **Persistence Roundtrip:** Live Play Mode `VillagePersistence.SaveSyncLocalOnly` + `LoadSyncLocalOnly` returned `saved=True,loaded=True` + automatic `autosave` confirmed in Dashboard (`after_04`/`04_Panel_Dashboard.png`).

---

## Live Connected Verification Milestone (`Ollama` + `AudioAI` + `NPCAI` Daemons Online)

- **All 3 persistent local services verified UP:** `127.0.0.1:11434` (`qwen3:4b-instruct`), `127.0.0.1:8765` (`AudioAIService`), `127.0.0.1:8766` (`NPCAIService`), leaving `5,975 MiB` VRAM free for Unity.
- **Unity WebSocket live status:** `audioOnline=True, npcOnline=True, echoState=Muted` -> live English command `"Make it rain until sunset"` -> `applied=4, lastSound=weather_rain, weather=HeavyRain, rain=0.78` with **Echo glowing cyan-green & badge updated** (`Screenshots/MasterBacklog_QA/live_01_BellSquare_Wheat_Echo.png`).
- **Real bug caught & fixed live — Negation Bypass (`AudioAIService/ears/nlu.py`, `router.py`):** `"Don't make it rain"` previously fell through to MiniLM zero-shot matching (`applied=True, actions=1`). Added `negated: bool` flag + hard stop in `router.py` + regression test. Verified live against restarted daemon: **`applied=False, label=negated_command, actions=0`**. (`AudioAIService` **`13/13 passed`**).
- **Timed English weather sequence (`ValleyAI.cs`):** Added `_scheduledClearAtHour` auto-clear execution when an utterance contains `"until sunset"` and `"clear"`. Live test `"Let it drizzle until sunset, then clear up."` parsed as `Multi-command (3): weather_rain, weather_clear, time_sunset`.
- **Household Gable Closure (`VillageLife.cs`):** Sealed open triangular sky gaps above front/back doorways with solid timber-framed pitched gable meshes. Visually verified in `Screenshots/MasterBacklog_QA/live_02_Household_GableClosed.png`.
- **Organic Raised Wheat Beds (`VillageLife.cs`):** Replaced blocky cube/sphere crops with timber-edged furrowed beds and clustered tilted golden wheat sheaves. Visually verified in `Screenshots/MasterBacklog_QA/live_01_BellSquare_Wheat_Echo.png`.
- **Live AI Inspector & Traits (`live_05_ToolContact_DF975_After.png`):** Verified live `Thomas Miller — Vendor (Bell Square), Age: 54 | male | home_bell_0`, all 6 human needs bars, all 8 numeric personality trait bars (`bravery 68%`..`cooperation 55%`), friends, and 24 live memories (`[direct_observation]`).
- **Bubble Z-Order & Eager Refresh (`ValleySocial.cs`, `ValleyStudioUI.cs`):** Suppressed overhead thinking dots (`..`) while any Studio panel is open (fixing overlap seen in `live_03_Dashboard_Online.png` / `live_04_Inspector_LiveAI.png`), and triggered initial `RefreshAllData()` in `Start()`.
- **Exact Next Action (for Codex review / next pass):**
  1. Re-verify `live_05` clear-weather farming hoe close-up (`DF-975/DF-976 after`) and record a real H.264+AAC MP4 clip into `DevelopmentFootage/` with `ffprobe` + synced CSV/MD rows.
  2. Replace remaining prototype hut wall panels & raised-bed ground props with higher-detail meshes (Section 12.4) and fix remaining floating gorge boulders / skyline cut.
  3. Add local English TTS (Section 13) + full skeletal animation/IK expansion (Section 6.2–6.3) + population scaling > 12 (Section 7.2) + long unattended soak & standalone build (Section 17).

---

## Footage Verification & External Backup Milestone (`DF-977`, `DF-978`)

- **Archive Integrity:** `ARCHIVE_VERIFIED: indexed=978, mdRows=978, mdSynced=True, uniqueFiles=978, originals=967, reproduced=11, missing=0`
- **External Timestamped Backup:** `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\DevelopmentFootage_20261222_125110` (`987/987` files, `3,450,692,189` bytes exact match).
- **`DF-977`** (`20261222_124957_BTS_ORIGINAL_ToolContactDF975After_3e01377.mp4`): `1920x1080`, `30/1 fps`, `H.264 + AAC 48000Hz 2ch`, `12.03s`, `6.65 MB`, peak audio `0.2313` (controlled side-profile verification of farming hoe). **Honest visual review of `start`/`mid`/`end` frames:** palm passes cleanly over shaft in `A_end`, but shaft stood slightly upright/forward and iron blade was clipped beneath the cobble edge. Fixed immediately in `VillageLife.cs` (tighter `0.032f` palm offset, shorter `1.02f` shaft with visible iron blade at `-0.84m` tilted forward/down).
- **`DF-978`** (`20261222_125012_BTS_ORIGINAL_SpontaneousMarketEcho_3e01377.mp4`): `1920x1080`, `30/1 fps`, `H.264 + AAC 48000Hz 2ch`, `10.43s`, `8.33 MB`, peak audio `0.2214` (clean cinematic Bell Square shot with closed gable wall & organic wheat beds). **Honest visual review:** gable and wheat beds look clean and grounded, but Echo sat near the right edge (`Viewport x=0.79`) with only ear tip visible — fixed in `LittleListener.cs` (`Viewport x=0.73`).
- **New Acoustic Layer (`ValleyAcoustics.cs`, Section 13):** Smooth indoor/outdoor `AudioLowPassFilter` (`22 kHz` ↔ `1.65 kHz` under roofs/awnings, `pitch=1.0f` preserved) + overlap-guarded English NPC speech queue (`max 1` concurrent speaker).

---

## V2 Motion Verification & External Backup (`DF-979`, `DF-980`)

- **Archive Integrity:** `ARCHIVE_VERIFIED: indexed=980, mdRows=980, mdSynced=True, uniqueFiles=980, originals=969, reproduced=11, missing=0`
- **External Timestamped Backup:** `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\DevelopmentFootage_20261222_125520` (`989/989` files, `3,462,850,327` bytes exact match).
- **`DF-979`** (`20261222_125442_BTS_ORIGINAL_ToolContactV2After_6a65c30.mp4`): `1920x1080`, `30 fps`, `H.264 + AAC 48000Hz 2ch`, `8.73s`, `4.38 MB`, peak audio `0.2227`. **Honest review:** resident had already completed the `farm` outing before `StartRecFarmV2` started; clip shows grounded idle posture + **live Echo `Sleeping` animation**. Re-triggering `farm` immediately before recording is queued as a crisp standalone check next pass.
- **`DF-980`** (`20261222_125455_BTS_ORIGINAL_EchoFramedMarketV2_6a65c30.mp4`): `1920x1080`, `30 fps`, `H.264 + AAC 48000Hz 2ch`, `9.43s`, `7.77 MB`, peak audio `0.2277`. **Honest review:** clean closed cottage gable, organic wheat beds, grounded residents, **Echo `Sleeping` state (`Echo · Sleeping`)** clearly visible inside right edge (`x=0.73` — further nudged to **`0.68f`** in `LittleListener.cs` for full title-safe plume margin!).
- **`ValleyAcoustics` Live Check:** `cutoff=22000Hz, occluded=False, activeSpeaker='', queued=0` confirmed live in Play Mode.

---

## Active Verified Milestone — Tool Swing, Two-Hand IK, Blade Fix (`773a3ab`, `DF-981..DF-983`)

- **Remote HEAD:** `773a3ab2fa1eedfd7a09b596a35bbda177ed1bd5` on `origin/master-backlog-overhaul`.
- **Root Cause Found & Fixed (`VillageLife.cs`, `VillageMarket.cs`):**
  1. `Quaternion.LookRotation(body.forward, shaftUp)` forced the hoe shaft upright because `LookRotation` prioritizes the first vector (`forward`) and orthogonalized `shaftUp` away. Fixed with `shaftFwd = Vector3.Cross(shaftUp, body.right).normalized`, yielding a clean **`~32°–62°` forward/down pitch** and **iron blade hanging downward toward the soil**.
  2. Added world-space two-hand IK (`RightArm -> RightForeArm -> RightHand`) via cached `rightElbow` on `Resident`, plus head look-down tracking and centered raised-bed `farm` positioning (`l.garden + (1.50, 0, -0.62)`).
  3. Extended `GuideRightHandTo(...)` two-hand IK to `woodcut`, `carpentry`, `blacksmith`, `repair`, `hunt`, `cook`, and `fetch_water`, and added expressive poses for `play_music`, `watch_sunset`, `sit_river`, `fear`/`flee`, `laugh`, and `sad` (in current local pass).
- **Verified Footage (`1920x1080`, `30fps`, `H.264+AAC 48kHz 2ch`):**
  - **`DF-981`** (`20261222_130048_BTS_ORIGINAL_ToolSwingFullVerified_bf70c96.mp4`): `8.3s`, peak audio `0.2066` — exposed upright shaft bug and stiff right arm honestly.
  - **`DF-982`** (`20261222_130443_BTS_ORIGINAL_ToolSwingV3Verified_bf70c96.mp4`): `12.3s`, peak audio `0.2295` — verified real swing arc & two-hand shaft grip; caught inverted blade facing up (`Cross(right, shaftUp)`).
  - **`DF-983`** (`20261222_130649_BTS_ORIGINAL_ToolSwingBladeDownVerified_bf70c96.mp4`): `9.27s`, peak audio `0.2103` — **visually verified in 4 frames (`0.5s`, `2.0s`, `3.8s`, `5.4s`)**: iron blade points DOWN toward ground, shaft pitches cleanly across swing, both hands tightly grip shaft with zero floating gap, boots grounded (`~0.00m`), Echo cleanly framed.
- **External Backups:** `DevelopmentFootage_20261222_130114` (`990/990`), `DevelopmentFootage_20261222_130747` (`992/992`).
- **Environment Grounding Pass (`LivingValley.cs`, VERIFIED `0` floaters):** `EnvProbe` detected **12 floating river boulders** in `RegionF_RiverBasin` (`gap` up to **`0.43m`** at `rock_moss_set_01_rock03` and `rock_moss_set_01_rock02`). Added final grounding clamp across `RegionF_RiverBasin` & `RegionA_MountainRange` and boosted small turf/wildflower/fern clusters around Bell Square & central trails. Re-verified live in Play Mode: **`TOTAL_FLOATERS_GT_008M: 0`**, Unity compile **`0 errors`**.

---

## Active Verified Milestone — Offline 3D Spatial English TTS, 16-NPC Diversity & Steep-Slope Fixes (`aa2f278`)

- **Remote HEAD:** `aa2f278daba244d7f4c64bfb5035d30a7a369924` on `origin/master-backlog-overhaul`.
- **Offline English NPC Voices (`NPCAIService/server.py` `POST /tts`, `ValleyAcoustics.cs`):**
  - Integrated zero-VRAM offline Windows `System.Speech.Synthesis` voices (`Microsoft David Desktop` for male, `Microsoft Zira Desktop` for female from `npcs.json` `gender`), emotion-based speaking rate, and 64-entry SHA-256 WAV cache.
  - Fixed real Unity fake-null bug in `ValleyAcoustics.cs` (`GetComponent<AudioLowPassFilter>() ?? AddComponent` skipped adding the filter and threw `MissingComponentException` every frame).
  - Verified live in Play Mode: **`TTS: enabled=True spoken=1 voice=Microsoft Zira Desktop spatial=True cutoff=22000Hz q=0`**, **`pitch = 1.0f`** preserved, **`consoleErrors: 0`**.
  - Verified live Python HTTP endpoint bypassing proxy: `bell_vendor_1` → `Microsoft David Desktop` (`94,382 bytes`), `orchard_vendor_1` → `Microsoft Zira Desktop` (`118,854 bytes`).
- **Resident Diversity & Population Scaling > 12 (`VillageMarket.cs`, `ValleyTravelers.cs`):**
  - Expanded resident wool dye palette to 12 distinct alpine tones + varied height/shoulder proportions.
  - Added `ValleyTravelers` spawning 4 patrolling peddlers/travelers with off-camera LOD ticking (`> 75m` cheap tick). Verified live in Play Mode: **`POPULATION: core=12 travelers=4 total=16`**.
- **Environment Fixes (`LivingValley.cs`, `WorldTopology.cs`):**
  - Steep-slope boulder grounding now samples the **minimum** of center + 4 corner terrain heights (verified visually in `v5_RiverBoulder_SteepSlope.png` and probe **`FLOATERS_GT_008M: 0`**).
  - Added meandering gravel-bar variation to `MillBank` and secondary alpine ridge undulation to `NorthernPass` skyline.
- **Test Suites Passed:**
  - `AudioAIService pytest`: **`13/13 passed`** (`11.88s`)
  - `NPCAIService pytest`: **`15/15 passed`** (`9.67s`)
  - Unity `EditMode`: **`24/24 passed`** (including `DevFootage_ArchiveIntegrity_NoHotkeyConflicts_AndUniqueNaming`, `Topology_12RegionsAndRiverContinuity`, `Hydrology_WaterMassConservation`, and `Art_RealPolyHavenPrefabsHaveLodGroupsAndNoUntexturedRanger`)
- **LLM JSON Truncation Fix (`NPCAIService/config.json`):** Raised `max_tokens` from `155` → `280` and `circuit_breaker_failures` from `3` → `5` after live daemon logs showed `JSONDecodeError: Unterminated string` truncating `qwen3:4b-instruct` resident intention replies at ~155 tokens.
- **Unfinished / Interrupted by System Restart (Honest Status):**
  - Unity Editor (`6000.3.29f1`) and background daemons were stopped by a server restart before async `PlayMode` test results could be read back (all 38 tests had been launched and Editor console reported `consoleErrors: 0`).
  - Standalone build (`Builds/MasterBacklog/Echoverse.exe`) was not completed after restart; `Start-Echoverse.ps1` + full `PlayMode` + long unattended soak + standalone build remain the exact next action.

---

## Remaining / Next Deep Iterations (Tracked Honestly)

1. **Unity Live Play Mode Visual Verification & Footage Archiving:** Inspect compiled scene, new cottage interiors, Echo companion, `[I]`/`[U]`/`[F11]`/`[O]`/`[F12]` panels, and anti-overlap bubbles visually in Play Mode; capture unique evidence into `DevelopmentFootage/` and verify `FOOTAGE_INDEX.{csv,md}` sync.
2. **~~Multilingual Whisper Model Download (Section 9.1)~~ — CANCELLED by owner (2026-12-22):** Persian support is NOT wanted. Product language stays **English only** (`faster-whisper base.en`/`small.en`). Do not download multilingual models. Legacy Persian handling already in `nlu.py`/`ValleyStudioUI` is dormant; it may be removed in a later cleanup but must not be extended.
3. **Full Custom Animation Clips & IK (Section 6.2–6.3):** Dedicated skeletal animations for sit/eat/drink/farm/fish/hunt/cook/trade/fight/fear/laugh/sad/door-open + full Unity Foot IK & Hand IK rigging.
4. **NPC Visual Diversity & Population Scaling > 12 (Section 7.1–7.2):** Distinct 3D face/hair/beard/gender/clothing meshes, travelers & peddlers, off-camera simulation LOD.
5. **World Environment Defects (Section 12.1–12.5):** Floating boulders right of waterfall (`BankWood_916d360`, `Profile_53585d4`), ribbon-like right stream (`Gate_53585d4`), horizontal trunk seam on pear trees (`OrchardTrail_916d360`), sparse small turf, sharp grey skyline cut behind bell tower (`Town_03d30f2`), expanded wildlife herds/birds/fish.
6. **Per-NPC TTS Voices & 3D Indoor/Outdoor Acoustics (Section 13):** Local TTS engine integration (e.g., Piper/Kokoro), lip sync, indoor low-pass acoustic filter, surface footsteps.
7. **Full Multi-Hour Soak Test, Memory-Leak Profiling & Standalone Build (Section 17).**

---

## Section 18 — Open Creative Decisions (Defaults Used; Confirm Before Final Story Lock)

| Decision | Current Working Default |
|---|---|
| Historical era | ~1800 fictional alpine mountain valley (`LIVING_VALLEY.md`) |
| History & fantasy level | Grounded semi-realistic with subtle atmospheric responsiveness (aurora, reactive weather) |
| Echo's story role & NPC visibility | Visible floating woodland spirit/companion (`LittleListener`); NPCs can see Echo within 14m |
| Can NPCs hear the user's voice? | Yes — indirectly as valley sounds/atmospheric shifts (`heard_sounds`) |
| Do NPCs know world is artificial? | No (stay strictly in-character) |
| Player role | Traveler/observer capable of riding, interacting, and influencing the valley via voice |
| Aging & cross-episode persistence | No aging yet; full world persistence supported via `VillagePersistence` multi-slot saves |

---

## Expanded Resident Activities & Verification Milestone (`2026-12-23`)

- **11 New Resident Activities (Section 6/7):** Added `VillageActivityCatalog` + `VillageActivities.cs` (`tend_garden`, `pick_fruit`, `gather_mushrooms`, `tend_animals`, `brew_tea`, `weave_basket`, `sweep_square`, `carry_supplies`, `wash_laundry`, `tell_story`, `skip_stones`) with per-activity tool/prop geometry, work-site routes, poses/IK, and economy/needs rewards. `NPCAIService/engine/{schemas,scheduler,prompt_builder}.py` exposes the same catalog to the LLM with compact JSON limits and a deterministic offline intention fallback; the invariant prompt includes all 11 IDs.
- **Test Suites Verified (this session, live editor):**
  - Unity EditMode: **28/28 passed** (`0.33s`, `consoleErrors: 0`).
  - Unity PlayMode: **39/39 passed** (`689.85s`), including new `ExpandedActivities_CreatePropsRouteAndApplyRewards`.
  - `NPCAIService pytest`: **22 passed** (`11.90s`).
  - `AudioAIService pytest`: **13 passed** (`6.53s`).
- **Fixed two real PlayMode failures (honest root causes):**
  - `Horse_Rdr2WhistleRecall_PlaysWhistleNavigatesAndArrivesBesidePlayer`: `HorseMountSystem.ComputeSafeRecallTargetNearPlayer` had only 4 facing-relative offsets plus an unvalidated fallback that landed right against the Inn wall at `(73.66, -68.93)`, stalling the horse 7.2m away. Replaced with a 16-angle × 4-radius ring search validating terrain clamp, water depth, 4-way slope, obstacle capsule clearance (`OverlapCapsuleNonAlloc`), preferring NavMesh-sampled spots, with the player's own footing as final safe fallback. Test now passes in `5.73s`.
  - `PlayableValley_WalksToLakeBoatAndReturnsToDock`: test walked to outdated waypoint `(34,122)` after commit `3ef4611` moved the lake boat berth to x=27.4, leaving boat interaction at `7.21m > 6.0m`. Updated waypoint to `(31,122)` on the pier near the boat; strict `MaxInteractDistance` and boarding assertions unchanged. Test passes in `28.15s`.
- **Service Ownership Launcher:** `Start-Echoverse.ps1` now launches AudioAI/NPCAI through `Scripts/owned_service.py` with per-launch token ownership records under `%LOCALAPPDATA%\Echoverse\Owned`; `Stop-Echoverse.ps1` performs token-validated graceful shutdown. Live verified: Start → health 200 on 8765/8766 → Stop → ports closed and records removed → Start again.
- **Still pending from `Documentation/AGENT_HANDOFF.md`:** standalone build at `Builds/MasterBacklog/` + long soak, expanded-activity live footage archive, visual checks (narrow right stream, grey skyline cut, steep-slope boulder), 3D TTS/traveler footage, conversation-queue TTS wiring, real animation clips/IK, resident visual diversity, more wildlife, optional dormant Persian cleanup, docs review.

---

## Voice Router Integration, Full 41/41 PlayMode, Standalone Build & Soak Milestone (`2026-12-23`, `f1f631d`)

- **Lane A Stabilization (`2a857da`):**
  - Fixed `NullReferenceException` in `Assets/Echoverse/Scripts/World/VillageMarket.cs:698` (`else if(directed && person.order != null)`).
  - Updated `AgentScripts/ActivityProbe.cs` with `AutoProgressTimeOfDay = false` / `finally` restore guard and `CaptureSingleActivity(...)`; removed temporary `AgentScripts/ActivityDiag.cs`.
  - Added `DevFootageEditorTools.BuildStandaloneToMasterBacklog()` archive-guarded build target.
  - Captured and visually inspected **`DF-1003`** (`DevelopmentFootage/06_BehindTheScenes/20261223_175411_BTS_ORIGINAL_Activity_brew_tea_0fb209d.png`, `snapped=True`, `hasTool=True`): `orchard_porter_1` grounded at the hearth with visible kettle prop in clear daytime lighting (honest note: a streetlamp post sits partly between the capture camera and the resident).
- **Backlog Item #3 Visual & Grounding Audit (No Speculative Terrain Edits):**
  - Read-only rock audit across `RegionF_RiverBasin` & `RegionA_MountainRange`: **`count=60`**, **`floaters_gt_0.08=0`**, **`maxGap=-0.151m`**.
  - Inspected `item3_a_RightStream.png`, `item3_b_BellTowerSkyline.png`, and `item3_c_SteepSlopeBoulder.png` (`item3_c_RiverBankClose.png`):
    - **Bell tower skyline:** Resolved — full multi-ridge snow-dusted alpine peaks and soft haze behind the bell tower with no sharp grey skyline cut.
    - **Steep-slope boulders:** All grounded cleanly into the slope and water edge.
    - **Honest cosmetic polish items remaining:** the narrow right tributary stream still reads somewhat flat/ribbon-like on the slope, and the water-gate retaining lip above the waterfall is straight/flat.
- **Backend Commit (`18ac291`) & Merge of `voice-router-unity-integration` (`a75ed2b` → merge `f1f631d`):**
  - Integrated CUDA `llama-server` (`b13656`, 6 parallel slots, `q8_0` KV, scene-bound lifecycle via `NPCAIService/engine/llama_manager.py`), in-process CPU Piper ONNX TTS (`en_US-joe-medium` CC0 + `en_GB-alba-medium` CC BY 4.0, logged in `Documentation/ASSET_CREDITS.md`), hybrid Tier-1/Tier-2 smart voice routing (`AudioAIService/ears/router.py`, `ValleyVoiceRouter.cs` + `[T]` focus lock + silent overhearing + acoustics pruning).
  - Merged expanded wildlife (`34` agents: 6 Deer, 2 Stag, 2 Fox, 2 Wolf, 10 Bird, 12 Fish), 16-character diversity (`ValleyPortrait.UsesCoif(14)`, 16 hair shades, 6 trouser shades, 6 complexions, 4 iris tints, `TravelerPack` on all 4 travelers), `ValleyStudioUI` telemetry (`Engine`, `TTS`, `Player Replies`, `KV Prewarms`, `"Test NPC Question"`, `"Unlock [T] / End Chat"`, stale `EN/FA` label removed), and updated `Start-Echoverse.ps1` / `Stop-Echoverse.ps1`.
- **Test Suites Verified (all passing on `f1f631d`):**
  - `NPCAIService pytest`: **28/28 passed** (`25.31s`, `NO_PROXY=127.0.0.1,localhost`).
  - `AudioAIService pytest`: **19/19 passed** (`11.86s`, `NO_PROXY=127.0.0.1,localhost`).
  - Unity `EditMode`: **28/28 passed** (`consoleErrors: 0`, includes `ValleyVoiceRouter.cs` hotkey-conflict check).
  - Unity `PlayMode` (async): **41/41 passed** (`735.71s`, `0` failed, `0` skipped), including both new `VoiceRouterAndWorldTests`.
- **Merged Visual Inspection (`Screenshots/MasterBacklog_QA/merged_*.png`):**
  - `WILDLIFE count=34`, `POPULATION residents=12 travelers=4`, all 4 travelers `hasPack=True`.
  - Visually inspected `merged_01_TravelersAndDiversity.png`, `merged_01b_TravelerHerbalist.png`, `merged_02_WildlifeExpanded.png`, `merged_03_VoiceRouterAndStudioUI.png` (`[F11]` Dashboard), and `merged_03b_AudioAIPanel.png` (`[U]` Audio AI panel, confirming stale `EN/FA` label is gone). Note: UI panel screenshots were captured while live services showed `OFFLINE` during initial PlayMode connect.
- **Standalone Build & 120s Soak Test (`Builds/MasterBacklog/Echoverse.exe`):**
  - `BuildStandaloneToMasterBacklog()`: **`buildResult=Succeeded`**, **`buildErrors=0`**, `beforeFiles=1012`, `afterFiles=1012`, `intact=True`.
  - `Echoverse.exe -immersiveSoakTest 120`: **`SOAK_EXIT_CODE=0`**, `duration=121.5s`, `frames=3975`, `presentedFrames=3952`, `presentedFPS=32.52`, `meanSampleFPS=63.3`, `minFPS=2.9` (unfocused background samples `focusedSamples=17/122`), `mem=991.3MB`, **`exceptions=0`**, **`errors=0`**, **`stageFailures=0`** on `NVIDIA GeForce RTX 4070 Laptop GPU` (`Direct3D12`).
  - Inspected `Screenshots/ProfessionalWorld/Standalone/Soak_01_SettlementExplorer.png` and `Soak_05_NightDirectorView.png` — explorer, horse, Echo, lighting, bridges, and storm night view render cleanly.
- **Archive Integrity & External Backup:**
  - `VerifyArchiveIntegrity()`: **`indexed=1003, mdRows=1003, mdSynced=True, uniqueFiles=1003, originals=992, reproduced=11, missing=0`**.
  - External timestamped backup: **`D:\app\deploywright\echoverse_DevelopmentFootage_Backups\DevelopmentFootage_20261223_190503`** (`1012/1012` files, `3,638,005,789` bytes exact match).
- **Honest Remaining Backlog:**
  - Section 10 unified HUD & centrally persisted `UiPreferences` redesign (baseline captured as `DF-991`).
  - Full custom skeletal animation clips (sit, eat, drink, cook, fish, hunt, fight, door) & Foot IK / full lip sync / surface footsteps.
  - Multi-hour unattended soak test & memory-leak profiling.
  - Live connected `llama-server` + Piper ONNX TTS + traveler video showcase clip archived to `DevelopmentFootage/`.
  - Optional cosmetic art polish (east tributary ribbon look, straight water-gate retaining lip, prototype hut wall panels) and optional removal of dormant Persian code in `AudioAIService/ears/nlu.py`.
