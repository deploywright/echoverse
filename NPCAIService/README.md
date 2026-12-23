# Echoverse `NPCAIService`

Standalone, MLOps-grade backend for **12 living alpine villagers** across Echoverse's three settlements (`Bell Square`, `Orchard End`, `Mill Hill`) — completely decoupled from Unity.

## Architecture

- **Single Shared LLM Engine + 6 Parallel Slots (scene-bound CUDA `llama-server`):**
  - Default: **`llama-server`** (`llama.cpp` CUDA 12.4 `b13656` in `bin/llama/llama-server.exe`) reusing the existing local `qwen3:4b-instruct` GGUF blob (`~2.50 GB`, resolved automatically from `C:\Users\mmnst\.ollama\models` before `OLLAMA_MODELS`).
  - Configured with `-np 6`, `-c 12288` (`2048/slot`), `-ngl 99`, `-fa on`, `-ctk q8_0 -ctv q8_0`, `-cb` (continuous batching), `--cache-prompt`, `--slots`, and `--reasoning-budget 0`.
  - **Scene-Bound Lifecycle (`engine/llama_manager.py`):** Starts & warms up on WebSocket connect, stays resident in VRAM during active play, and stops after `idle_shutdown_sec` (`20s`) once all clients disconnect. Still supports `provider: "ollama"` via `config.json`.
- **In-Process CPU-Only Piper ONNX TTS (`engine/tts_engine.py`, `0 MB VRAM`):**
  - Replaces `powershell.exe` `System.Speech` subprocess spawning with resident CPU models (`en_US-joe-medium` CC0 male, `en_GB-alba-medium` CC BY 4.0 female), emotion-scaled pace, and LRU caching (128 entries).
- **Prefix-Cached Prompt Ordering (`engine/prompt_builder.py`):** Invariant world rules & JSON schema come first so KV-cache prefixes are shared across all 12 NPCs.
- **Zero-VRAM Per-NPC Persistent Memory (`engine/memory_store.py`):** Separate JSON memory file per resident under `memory/` with `mood_score`, peer `trust`, seed memories, `player_dialogue`/`overheard` tracking, and CPU-only `all-MiniLM-L6-v2` quantized ONNX (`~22 MB`, `0 MB VRAM`).
- **Dynamic Shared Priority Pool & Spatial Pre-warming (`engine/scheduler.py`):** Zero pre-reserved slots — all 6 slots are shared via `PrioritySlotPool` (`player=0`, `nearby=1`, `prewarm=2`, `distant=3`), predictive KV-cache pre-warming when approaching a hamlet, and stale cancellation for departed hamlets.

## Quick Start

```powershell
# 1. Optional standalone CUDA llama-server launch (normally auto-managed by NPCAIService on WS connect)
.\NPCAIService\start_llama_slots.ps1

# 2. Download MiniLM ONNX memory embedder + Piper ONNX English voices
cd NPCAIService
python download_models.py

# 3. Start FastAPI + WebSocket server on http/ws 127.0.0.1:8766
python server.py
```

## Endpoints (`127.0.0.1:8766`)

- `GET /health` — LLM reachability, managed engine status, Piper TTS status, embedder, scheduler slot stats.
- `GET /metrics` — Live LLM latencies, `/slots` status, Piper stats, and scheduler telemetry.
- `GET /engine/status` / `POST /engine/start` / `POST /engine/stop` — Managed `llama-server` lifecycle control.
- `POST /tts` / `POST /tts/warmup` — In-process Piper ONNX CPU synthesis (16-bit PCM WAV) and RAM warmup.
- `POST /player/speak` — Direct face-to-face NPC reply (priority slot, fast 7-field schema, interrupts background chat, silent `overheard` memory for nearby NPCs).
- `POST /player/end_conversation` — Cleanly releases direct player dialogue focus.
- `POST /player/spatial` — Tracks player hamlet/heading, cancels stale distant considers, and pre-warms KV cache for approaching hamlet.
- `POST /route/classify` — Hybrid Tier-2 LLM tie-breaker (`npc` vs `world`) for borderline utterances near an NPC.
- `GET /npcs` — Live mood, current action/location, and memory count for all 12 residents.
- `GET /npcs/{npc_id}/memory` / `POST /npcs/{npc_id}/reset_memory` / `POST /reset_memories`.
- `POST /event` — Broadcast a world/audio event → runs parallel conversations across affected settlements.
- `POST /converse` — Explicit 2-NPC or group conversation.
- `POST /turn` — Single NPC turn decision.
- `WS /ws` — Streams `service_status`, `player_reply`, `route_decision`, `conversation_started`, `npc_line`, `conversation_outcome`, and `conversation_ended`.

### Movement Autonomy & Consensus Protocol
- Low-level left/right steering and obstacle avoidance remain **100% owned by Unity** (`free_steering: true` on every directive).
- Every `npc_line` carries a high-level `directive` (`action`, `target_location`, `speed_mode`: `idle|walk|hurry|run`, `gesture`: `none|nod|wave|point|shrug|look_sky|carry|shield_face`, `look_at_npc_id`, `follow_npc_id`, `urgency`, `duration_sec`).
- When a conversation ends, `NPCAIService` emits a separate **`conversation_outcome`** event containing `agreed_plan`, `mood_shift`, and one final `MovementDirective` per participant (also stored into both NPCs' memories) so dialogue and physical execution stay cleanly decoupled.

### Example `npc_line` & `conversation_outcome` Events
```json
{
  "type": "npc_line",
  "conversation_id": "conv_a1b2c3d4",
  "turn_index": 0,
  "npc_id": "bell_vendor_1",
  "npc_name": "Thomas Miller",
  "settlement": "Bell Square",
  "trade": "Vendor",
  "target_npc_id": "bell_porter_1",
  "target_npc_name": "Jakob Klein",
  "say": "Get the apple crates under the awning before this wind soaks them!",
  "emotion": "urgent",
  "action": "shelter",
  "target_location": "awning",
  "speed_mode": "hurry",
  "gesture": "carry",
  "stay_with_partner": true,
  "urgency": 0.85,
  "mood_score": -10,
  "mood_delta": -10,
  "memory_note": "Told Jakob to shelter apples before storm.",
  "directive": {
    "npc_id": "bell_vendor_1",
    "action": "shelter",
    "target_location": "awning",
    "speed_mode": "hurry",
    "gesture": "carry",
    "look_at_npc_id": "bell_porter_1",
    "follow_npc_id": "bell_porter_1",
    "urgency": 0.85,
    "duration_sec": 26.7,
    "free_steering": true,
    "reason": "Told Jakob to shelter apples before storm."
  },
  "latency_ms": 640.2,
  "used_fallback": false,
  "slot_id": 0
}
```

## Tests & Real Parallel Slot Benchmark
```powershell
pytest -v
python benchmark_parallel.py
```

## Measured Local Benchmark (`RTX 4070 Laptop 8 GB`, `qwen3:4b-instruct`, `OLLAMA_NUM_PARALLEL=3`, `q8_0` KV)

- **Test suite (`pytest -v`):** `7/7 passed` (`9.24 s`)
- **VRAM footprint:** `3,702 MiB` used / **`4,247 MiB` free** for Unity (`~3.15 GiB` delta above idle)
- **Concurrent Scaling with Full Movement Directives & Consensus Outcome (0 fallbacks, 100% strict JSON Schema):**
  - `1` slot (`2` turns): `wall = 4.58 s` (`0.44 turns/s`)
  - `2` slots (`4` turns): `wall = 5.39 s` (`0.74 turns/s`, **1.68×** throughput)
  - `3` slots (`6` turns): `wall = 6.60 s` (`0.91 turns/s`, **2.07×** throughput)
