"""Benchmark 1 / 3 / 6 parallel slots on llama-server (or Ollama), player_speak, prewarm, and Piper CPU TTS."""

from __future__ import annotations

import argparse
import asyncio
import json
import tempfile
import time
from pathlib import Path

from engine.llm_client import LLMClient
from engine.memory_store import NPCMemoryStore
from engine.prompt_builder import build_prewarm_messages
from engine.schemas import PlayerSpeakRequest
from engine.scheduler import ParallelConversationScheduler
from engine.tts_engine import PiperTTSEngine
from server import build_embedder, load_config, load_profiles

PAIRS = [
    ("bell_vendor_1", "bell_porter_1", "Sudden thunderstorm rolled over Bell Square with heavy wind and rain."),
    ("orchard_vendor_1", "orchard_porter_1", "Sharp thunderclap echoed above Orchard End while dark clouds covered the pear trees."),
    ("mill_vendor_1", "mill_porter_1", "Strong gusts are slamming the windmill sails on Mill Hill right as rain begins."),
    ("bell_vendor_2", "bell_buyer_1", "Lanterns swung wildly across the upper stalls as rain drummed on the canvas."),
    ("bell_porter_2", "bell_buyer_2", "Muddy runoff is rushing near the stone well before the evening market closes."),
    ("orchard_buyer_1", "mill_buyer_1", "Cold mountain mist rolled between the orchard path and the mill road."),
]

TTS_BENCH_LINES = [
    ("male", "calm", "Clear sky above Bell Square today."),
    ("female", "happy", "The apples came in crisp and sweet after last night's breeze!"),
    ("male", "urgent", "Get those crates under the awning before the storm breaks!"),
    ("female", "curious", "Headed up toward Mill Hill? Watch the muddy turn by the bridge."),
    ("male", "sad", "Too quiet by the well when rain shuts the stalls down early."),
    ("female", "calm", "Warm tea is brewing near the hearth if you want to rest."),
]


def run_tts_benchmark() -> None:
    cfg = load_config()
    tts = PiperTTSEngine(cfg.get("tts", {}))
    t_warm = time.perf_counter()
    warmed = tts.warmup()
    print(f"\n=== PIPER ONNX CPU TTS BENCHMARK (0 MB VRAM) ===")
    print(f"Warmup: {warmed} ({(time.perf_counter() - t_warm)*1000:.0f} ms)")
    latencies: list[float] = []
    for gender, emo, text in TTS_BENCH_LINES:
        wav, voice, ms, hit, eng = tts.synthesize(text, gender=gender, emotion=emo)
        latencies.append(ms)
        dur_s = max(0.01, (len(wav) - 44) / (22050 * 2))
        print(f"  [{eng}/{voice} {emo:7s}] {ms:6.1f} ms | audio={dur_s:.2f}s | RTF={ms/(dur_s*1000):.3f} | hit={hit} | \"{text}\"")
    avg_ms = sum(latencies) / len(latencies)
    print(f"Summary: avg={avg_ms:.1f} ms | min={min(latencies):.1f} ms | max={max(latencies):.1f} ms")
    # Repeat first line to verify cache hit speed
    _, _, hit_ms, is_hit, _ = tts.synthesize(TTS_BENCH_LINES[0][2], gender=TTS_BENCH_LINES[0][0], emotion=TTS_BENCH_LINES[0][1])
    print(f"Cache hit check: {hit_ms:.2f} ms (hit={is_hit})")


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


async def run_player_and_prewarm_benchmark() -> None:
    cfg = load_config()
    profiles = load_profiles()
    embedder = build_embedder(cfg)
    with tempfile.TemporaryDirectory() as tmpdir:
        memory = NPCMemoryStore(profiles, Path(tmpdir), embedder=embedder)
        llm = LLMClient(cfg["llm"])
        scheduler = ParallelConversationScheduler(profiles, memory, llm, cfg)
        try:
            p = scheduler.profiles["mill_vendor_1"]
            st = memory.load("mill_vendor_1")
            mems = memory.retrieve("mill_vendor_1", "Mill Hill flour", top_k=4)
            pw_ms = await llm.prewarm_prompt(build_prewarm_messages(p, st, mems), id_slot=0)
            print(f"\n=== PREWARM + PLAYER_SPEAK BENCHMARK ===")
            print(f"KV prewarm_prompt latency: {pw_ms:.1f} ms")
            cold = await scheduler.run_player_turn(
                PlayerSpeakRequest(npc_id="bell_vendor_1", transcript="How's the weather today?", weather="Clear")
            )
            warm = await scheduler.run_player_turn(
                PlayerSpeakRequest(npc_id="mill_vendor_1", transcript="How's the weather today?", weather="Clear")
            )
            print(f"player_speak (unwarmed bell_vendor_1): {cold.latency_ms:.0f} ms | \"{cold.say}\"")
            print(f"player_speak (prewarmed mill_vendor_1): {warm.latency_ms:.0f} ms | \"{warm.say}\"")
        finally:
            await llm.aclose()


async def main() -> None:
    parser = argparse.ArgumentParser(description="Echoverse NPCAIService parallel/prewarm/TTS benchmark")
    parser.add_argument("--tts-only", action="store_true", help="Run Piper ONNX CPU-only benchmark (0 MB VRAM)")
    parser.add_argument("--slots", type=str, default="1,3,6", help="Comma-separated slot counts to test")
    args = parser.parse_args()

    run_tts_benchmark()
    if args.tts_only:
        return

    cfg = load_config()
    llm = LLMClient(cfg["llm"])
    h = await llm.health()
    print("\nLLM health:", json.dumps(h))
    if not h.get("reachable"):
        await llm.aclose()
        print("LLM backend not reachable! Start llama-server (start_llama_slots.ps1) or Ollama first.")
        return

    t_w = time.perf_counter()
    await llm.generate_turn([
        {"role": "system", "content": "Return JSON with say, emotion, action, target_location, mood_delta, memory_note."},
        {"role": "user", "content": "Warmup check."},
    ])
    print(f"Warmup finished in {time.perf_counter() - t_w:.2f}s")
    await llm.aclose()

    for n in [int(x.strip()) for x in args.slots.split(",") if x.strip()]:
        await run_batch(n)
    await run_player_and_prewarm_benchmark()


if __name__ == "__main__":
    asyncio.run(main())
