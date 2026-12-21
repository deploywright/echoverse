"""Benchmark real 1 / 2 / 3 parallel slot conversations against local Ollama (qwen3:4b-instruct)."""

from __future__ import annotations

import asyncio
import json
import tempfile
import time
from pathlib import Path

from engine.llm_client import LLMClient
from engine.memory_store import NPCMemoryStore
from engine.scheduler import ParallelConversationScheduler
from server import build_embedder, load_config, load_profiles

PAIRS = [
    ("bell_vendor_1", "bell_porter_1", "Sudden thunderstorm rolled over Bell Square with heavy wind and rain."),
    ("orchard_vendor_1", "orchard_porter_1", "Sharp thunderclap echoed above Orchard End while dark clouds covered the pear trees."),
    ("mill_vendor_1", "mill_porter_1", "Strong gusts are slamming the windmill sails on Mill Hill right as rain begins."),
]


async def run_batch(n_parallel: int) -> None:
    cfg = load_config()
    cfg["llm"]["max_parallel_slots"] = n_parallel
    profiles = load_profiles()
    embedder = build_embedder(cfg)

    with tempfile.TemporaryDirectory() as tmpdir:
        memory = NPCMemoryStore(profiles, Path(tmpdir), embedder=embedder)
        llm = LLMClient(cfg["llm"])
        scheduler = ParallelConversationScheduler(profiles, memory, llm, cfg)
        try:
            world_ctx = {"weather": "Thunderstorm", "hour": 16.5, "season": "Autumn", "mood_score": -20}
            t0 = time.perf_counter()
            tasks = [
                scheduler.run_conversation(a, b, evt, world_ctx, turns=2)
                for a, b, evt in PAIRS[:n_parallel]
            ]
            results = await asyncio.gather(*tasks)
            wall_s = time.perf_counter() - t0
            total_turns = sum(len(r["lines"]) for r in results)
            fallbacks = sum(1 for r in results for ln in r["lines"] if ln["used_fallback"])
            print(f"\n=== PARALLEL SLOTS = {n_parallel} | {total_turns} turns | wall={wall_s:.2f}s | {total_turns/wall_s:.2f} turns/s | fallbacks={fallbacks} ===")
            for r in results:
                for ln in r["lines"]:
                    print(f"  [slot {ln['slot_id']}] {ln['npc_name']} ({ln['emotion']}/{ln['action']}->{ln['target_location']} {ln['speed_mode']}/{ln['gesture']} u={ln['urgency']}) {ln['latency_ms']:.0f}ms: \"{ln['say']}\"")
                if r.get("outcome"):
                    print(f"  [OUTCOME] {r['outcome']['agreed_plan']} (mood_shift={r['outcome']['mood_shift']})")
        finally:
            await llm.aclose()


async def main() -> None:
    cfg = load_config()
    llm = LLMClient(cfg["llm"])
    h = await llm.health()
    print("LLM health:", json.dumps(h))
    if not h.get("reachable"):
        await llm.aclose()
        print("Ollama not reachable! Run start_ollama_slots.ps1 first.")
        return

    # Warm up model once so benchmark measures steady-state KV-cached parallel slots
    t_w = time.perf_counter()
    await llm.generate_turn([
        {"role": "system", "content": "Return JSON with say, emotion, action, target_location, mood_delta, memory_note."},
        {"role": "user", "content": "Warmup check."},
    ])
    print(f"Warmup finished in {time.perf_counter() - t_w:.2f}s")
    await llm.aclose()

    for n in (1, 2, 3):
        await run_batch(n)


if __name__ == "__main__":
    asyncio.run(main())
