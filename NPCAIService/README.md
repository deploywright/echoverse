# Echoverse `NPCAIService`

Standalone, MLOps-grade backend for **12 living alpine villagers** across Echoverse's three settlements (`Bell Square`, `Orchard End`, `Mill Hill`) — completely decoupled from Unity.

## Architecture

- **Single Shared LLM Engine + Parallel Slots (no duplicate model processes):**
  - Default: **Ollama** (`qwen3:4b-instruct`, `~2.33 GB` Q4_K_M) with `OLLAMA_NUM_PARALLEL=3`, `OLLAMA_FLASH_ATTENTION=1`, `OLLAMA_KV_CACHE_TYPE=q8_0` → `~3.2–3.6 GB` total VRAM, leaving safe headroom for Unity on an `8 GB` RTX 4070 Laptop GPU.
  - Pluggable OpenAI-compatible provider (`provider: "ollama" | "llama_server"`) in `config.json` for effortless switching to direct `llama-server` later.
- **Prefix-Cached Prompt Ordering (`engine/prompt_builder.py`):** Invariant world rules & JSON schema come first so KV-cache prefixes are shared across all 12 NPCs.
- **Zero-VRAM Per-NPC Persistent Memory (`engine/memory_store.py`):** Separate JSON memory file per resident under `memory/` with `mood_score`, peer `trust`, seed memories, and CPU-only `all-MiniLM-L6-v2` quantized ONNX (`~22 MB`, `0 MB VRAM`) semantic retrieval (switchable to `qwen3-embedding:0.6b` via `config.json`).
- **Parallel Slot Scheduler & Circuit Breaker (`engine/scheduler.py`, `engine/llm_client.py`):** Bounded async slot pool (`max_parallel_slots=3`), per-NPC cooldowns, strict JSON Schema enforcement, and instant deterministic fallback if the LLM backend is offline.

## Quick Start

```powershell
# 1. Start Ollama with 3 parallel slots & q8_0 KV cache (uses C:\Users\mmnst\.ollama\models where qwen3:4b-instruct lives)
.\NPCAIService\start_ollama_slots.ps1

# 2. Download/copy zero-VRAM MiniLM ONNX memory embedder (reuses AudioAIService cache if present)
cd NPCAIService
python download_models.py

# 3. Start FastAPI + WebSocket server on http/ws 127.0.0.1:8766
python server.py
```

## Endpoints (`127.0.0.1:8766`)

- `GET /health` — LLM reachability, embedder, scheduler slot stats.
- `GET /npcs` — Live mood, current action/location, and memory count for all 12 residents.
- `GET /npcs/{npc_id}/memory` / `POST /npcs/{npc_id}/reset_memory` / `POST /reset_memories`.
- `POST /event` — Broadcast a world/audio event (`event`, `settlement`, `weather`, `hour`, `season`, `mood_score`, `trigger_source`, `user_said_summary`, `turns`) → runs parallel conversations across affected settlements.
- `POST /converse` — Explicit 2-NPC conversation (`npc_a`, `npc_b`, `event`, `turns`).
- `POST /turn` — Single NPC turn decision.
- `WS /ws` — Streams `service_status`, `conversation_started`, `npc_line`, and `conversation_ended` JSON events for overhead bubbles & subtitles.

### Example `npc_line` Event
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
  "mood_score": -10,
  "mood_delta": -10,
  "memory_note": "Told Jakob to shelter apples before storm.",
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

- **Test suite (`pytest -v`):** `7/7 passed` (`7.58 s`)
- **VRAM footprint:** `3,702 MiB` used / **`4,247 MiB` free** for Unity (`~3.15 GiB` delta above idle)
- **Warmup:** `9.28 s` (first load)
- **Concurrent Scaling (0 fallbacks, 100% strict JSON Schema):**
  - `1` slot (`2` turns): `wall = 3.38 s` (`0.59 turns/s`)
  - `2` slots (`4` turns): `wall = 3.87 s` (`1.03 turns/s`, **1.75×** throughput)
  - `3` slots (`6` turns): `wall = 4.67 s` (`1.29 turns/s`, **2.19×** throughput)
