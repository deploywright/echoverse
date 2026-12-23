"""Tests for PrioritySlotPool, LlamaServerManager, player_speak, spatial prewarm, voice route classify, and Piper TTS."""

from __future__ import annotations

import asyncio
import io
import wave
from pathlib import Path
from unittest.mock import MagicMock

from fastapi.testclient import TestClient

from engine.llama_manager import LlamaServerManager, resolve_ollama_gguf
from engine.llm_client import LLMClient
from engine.memory_store import NPCMemoryStore
from engine.schemas import (
    PlayerReplyDecision,
    PlayerSpatialTelemetry,
    PlayerSpeakRequest,
    VoiceRouteRequest,
)
from engine.scheduler import (
    PRIORITY_DISTANT,
    PRIORITY_NEARBY,
    PRIORITY_PLAYER,
    ParallelConversationScheduler,
    PrioritySlotPool,
)
from server import create_app, load_config, load_profiles


def test_priority_slot_pool_six_parallel_and_priority_order() -> None:
    async def _run() -> None:
        pool = PrioritySlotPool(6)
        assert pool.free_count == 6
        acquired = [await pool.acquire(PRIORITY_NEARBY) for _ in range(6)]
        assert acquired == [0, 1, 2, 3, 4, 5]
        assert pool.empty()

        order: list[str] = []

        async def waiter(name: str, prio: int) -> None:
            sid = await pool.acquire(prio)
            order.append(name)
            pool.release(sid)

        t_dist = asyncio.create_task(waiter("distant", PRIORITY_DISTANT))
        t_near = asyncio.create_task(waiter("nearby", PRIORITY_NEARBY))
        t_play = asyncio.create_task(waiter("player", PRIORITY_PLAYER))
        await asyncio.sleep(0.02)
        assert pool.waiter_count() == 3

        pool.release(0)
        await asyncio.sleep(0.02)
        await asyncio.gather(t_dist, t_near, t_play)
        for s in range(1, 6):
            pool.release(s)
        assert order == ["player", "nearby", "distant"]
        assert pool.free_count == 6

    asyncio.run(_run())


def test_priority_slot_pool_cancellation_and_breaker_safety() -> None:
    async def _run() -> None:
        pool = PrioritySlotPool(1)
        sid = await pool.acquire(PRIORITY_NEARBY)

        async def wait_and_cancel() -> None:
            await pool.acquire(PRIORITY_DISTANT)

        t = asyncio.create_task(wait_and_cancel())
        await asyncio.sleep(0.02)
        t.cancel()
        try:
            await t
        except asyncio.CancelledError:
            pass
        pool.release(sid)
        assert pool.free_count == 1
        assert pool.waiter_count() == 0

        # Ensure CancelledError does NOT trip LLMClient circuit breaker
        llm = LLMClient({"provider": "llama_server", "base_url": "http://127.0.0.1:19999", "circuit_breaker_failures": 1})
        try:
            llm.breaker.record_success()

            async def boom_cancel(*args, **kwargs):
                raise asyncio.CancelledError()

            llm._client.post = boom_cancel  # type: ignore[method-assign]
            try:
                await llm.generate_player_turn([{"role": "user", "content": "hi"}])
            except asyncio.CancelledError:
                pass
            assert llm.total_errors == 0
            assert not llm.breaker.is_open
        finally:
            await llm.aclose()

    asyncio.run(_run())


def test_llama_manager_gguf_resolution_and_scene_bound_lifecycle(tmp_path: Path, monkeypatch) -> None:
    # Verify real local Ollama manifest resolution (checks ~/.ollama/models before OLLAMA_MODELS)
    real_blob = resolve_ollama_gguf("qwen3:4b-instruct")
    assert real_blob is not None and real_blob.exists() and real_blob.stat().st_size > 1_000_000_000

    # Mocked manifest & binary for deterministic lifecycle test
    models_dir = tmp_path / "ollama"
    manifest_dir = models_dir / "manifests" / "registry.ollama.ai" / "library" / "demo"
    blobs_dir = models_dir / "blobs"
    manifest_dir.mkdir(parents=True)
    blobs_dir.mkdir(parents=True)
    blob_file = blobs_dir / "sha256-deadbeef"
    blob_file.write_bytes(b"x" * (1024 * 1024 + 16))
    (manifest_dir / "4b").write_text(
        '{"layers":[{"mediaType":"application/vnd.ollama.image.model","digest":"sha256:deadbeef"}]}',
        encoding="utf-8",
    )
    resolved = resolve_ollama_gguf("demo:4b", models_dir=models_dir)
    assert resolved == blob_file

    fake_bin = tmp_path / "llama-server.exe"
    fake_bin.write_bytes(b"MZ")

    mgr = LlamaServerManager({
        "provider": "llama_server",
        "base_url": "http://127.0.0.1:18089",
        "model": "demo:4b",
        "ollama_models_dir": str(models_dir),
        "llama_server_bin": str(fake_bin),
        "managed_lifecycle": "scene_bound",
        "idle_shutdown_sec": 0.15,
        "warmup_on_start": False,
        "max_parallel_slots": 6,
        "num_ctx": 2048,
        "n_gpu_layers": 99,
        "kv_cache_type": "q8_0",
        "flash_attn": True,
        "reasoning_budget": 0,
    }, root_dir=tmp_path)

    cmd = mgr.build_command(fake_bin, blob_file)
    assert "-np" in cmd and "6" in cmd
    assert "-c" in cmd and "12288" in cmd
    assert "-ngl" in cmd and "99" in cmd
    assert "-ctk" in cmd and "q8_0" in cmd
    assert "-fa" in cmd and "on" in cmd
    assert "--cache-prompt" in cmd and "--reasoning-budget" in cmd

    # Ensure test port 19999 is NEVER managed
    test_mgr = LlamaServerManager({"provider": "llama_server", "base_url": "http://127.0.0.1:19999"})
    assert not test_mgr.is_managed_target

    async def _run_lifecycle() -> None:
        mock_proc = MagicMock()
        mock_proc.pid = 4242
        mock_proc.poll.return_value = None

        def _fake_term():
            mock_proc.poll.return_value = 0

        mock_proc.terminate.side_effect = _fake_term
        mock_proc.wait.return_value = 0

        calls = {"probe": 0}

        async def fake_probe() -> bool:
            calls["probe"] += 1
            return calls["probe"] >= 2  # False before spawn, True after spawn

        monkeypatch.setattr("engine.llama_manager.subprocess.Popen", lambda *a, **kw: mock_proc)
        monkeypatch.setattr(mgr, "_probe_health", fake_probe)

        await mgr.on_ws_connect()
        assert mgr.status()["running"] is True
        assert mgr.status()["pid"] == 4242

        # Disconnect last WS client -> triggers idle shutdown after 0.15s
        mgr.on_ws_disconnect(0)
        await asyncio.sleep(0.30)
        assert mgr.status()["running"] is False
        mock_proc.terminate.assert_called_once()

    asyncio.run(_run_lifecycle())


def test_player_speak_overhearing_interrupt_and_spatial_prewarm(tmp_path: Path) -> None:
    class FakeSmartLLM:
        def __init__(self) -> None:
            self.prewarmed: list[str] = []
            self.calls: list[str] = []

        async def generate_player_turn(self, messages, max_tokens=None, id_slot=None):
            self.calls.append("player")
            return PlayerReplyDecision(
                say="Looks like crisp mountain air today, traveler!",
                emotion="happy",
                gesture="look_sky",
                action="wave",
                target_location="stay",
                mood_delta=4,
                memory_note="Traveler asked about the weather in Bell Square.",
            ), 12.5

        async def generate_turn(self, messages, choices=None, use_fast_model=False, id_slot=None):
            await asyncio.sleep(0.08)
            from engine.schemas import NPCTurnDecision
            return NPCTurnDecision(say="Busy day.", action="work", memory_note="Worked."), 80.0

        async def prewarm_prompt(self, messages, id_slot=None):
            self.prewarmed.append(messages[1]["content"].splitlines()[0])
            return 9.0

        async def classify_voice_route(self, messages, id_slot=None):
            text = messages[1]["content"].lower()
            if "make it rain" in text:
                return {"route": "world", "confidence": 0.96, "reason": "Direct weather command"}, 8.0
            return {"route": "npc", "confidence": 0.94, "reason": "Question aimed at villager"}, 7.0

    async def _run() -> None:
        cfg = load_config()
        profiles = load_profiles()
        store = NPCMemoryStore(profiles, tmp_path / "mem")
        fake = FakeSmartLLM()
        sched = ParallelConversationScheduler(profiles, store, fake, cfg)
        events: list[dict] = []

        async def emit(e: dict) -> None:
            events.append(e)

        # Start background NPC conversation involving bell_vendor_1, then interrupt with player_speak
        bg_task = asyncio.create_task(
            sched.run_conversation("bell_vendor_1", "bell_porter_1", "Morning check-in", {"weather": "Clear"}, turns=4, emit=emit)
        )
        await asyncio.sleep(0.02)
        reply = await sched.run_player_turn(
            PlayerSpeakRequest(
                npc_id="bell_vendor_1",
                transcript="How is the weather today?",
                weather="Clear",
                overhearing_npc_ids=["bell_buyer_1", "bell_vendor_1"],
            ),
            emit=emit,
        )
        await bg_task

        assert reply.type == "player_reply"
        assert reply.say == "Looks like crisp mountain air today, traveler!"
        assert reply.overheard_by == ["bell_buyer_1"]
        assert reply.used_fallback is False

        # Background chat stopped cleanly before running all 4 turns
        bg_lines = [e for e in events if e.get("type") == "npc_line"]
        assert len(bg_lines) < 4

        # Overheard memory stored silently in bell_buyer_1 (zero LLM call for buyer)
        buyer_mems = store.load("bell_buyer_1")["memories"]
        assert any(m.get("source_type") == "overheard" for m in buyer_mems)
        assert any(m.get("source_type") == "player_dialogue" for m in store.load("bell_vendor_1")["memories"])

        # Spatial telemetry triggers prewarm for approaching settlement (debounced)
        r1 = sched.update_player_spatial(PlayerSpatialTelemetry(current_settlement="Bell Square", approaching_settlement="Mill Hill"))
        assert len(r1["prewarm_scheduled"]) == 3
        await asyncio.sleep(0.05)
        assert len(fake.prewarmed) == 3

        # Re-sending same approach should NOT re-schedule (debounced)
        r2 = sched.update_player_spatial(PlayerSpatialTelemetry(current_settlement="Bell Square", approaching_settlement="Mill Hill"))
        assert r2["prewarm_scheduled"] == []

        # Voice route classification (locked fast path, LLM npc, LLM world)
        locked = await sched.classify_voice_route(VoiceRouteRequest(transcript="Make it rain", locked_npc_id="bell_vendor_1"))
        assert locked.route == "npc" and locked.target_npc_id == "bell_vendor_1" and locked.confidence == 1.0
        q_npc = await sched.classify_voice_route(VoiceRouteRequest(transcript="How's the weather today?", focused_npc_id="bell_vendor_1"))
        assert q_npc.route == "npc" and q_npc.target_npc_id == "bell_vendor_1"
        cmd_world = await sched.classify_voice_route(VoiceRouteRequest(transcript="Make it rain", focused_npc_id="bell_vendor_1"))
        assert cmd_world.route == "world" and cmd_world.target_npc_id is None

        ended = sched.end_player_conversation("bell_vendor_1")
        assert ended["active_player_npc"] is None

    asyncio.run(_run())


def test_http_new_endpoints_and_real_piper_tts(tmp_path: Path) -> None:
    cfg = load_config()
    cfg["llm"]["base_url"] = "http://127.0.0.1:19999"
    cfg["llm"]["timeout_sec"] = 0.3
    app = create_app(cfg, memory_dir=tmp_path / "mem")

    with TestClient(app) as client:
        # Real Piper TTS male vs female + cache hit
        r_male = client.post("/tts", json={"npc_id": "bell_vendor_1", "text": "Fresh loaves at the bell square stall.", "emotion": "calm"})
        assert r_male.status_code == 200
        assert r_male.headers["X-TTS-Engine"] == "piper"
        assert r_male.headers["X-TTS-Cache"] == "miss"
        male_voice = r_male.headers["X-TTS-Voice"]
        with wave.open(io.BytesIO(r_male.content), "rb") as wf:
            assert wf.getsampwidth() == 2
            assert wf.getnframes() > 1000

        r_male_hit = client.post("/tts", json={"npc_id": "bell_vendor_1", "text": "Fresh loaves at the bell square stall.", "emotion": "calm"})
        assert r_male_hit.status_code == 200
        assert r_male_hit.headers["X-TTS-Cache"] == "hit"

        r_female = client.post("/tts", json={"npc_id": "orchard_vendor_1", "text": "Sweet apples picked at dawn.", "emotion": "happy"})
        assert r_female.status_code == 200
        assert r_female.headers["X-TTS-Engine"] == "piper"
        assert r_female.headers["X-TTS-Voice"] != male_voice

        # Offline fallback for /route/classify and /player/speak
        rc_q = client.post("/route/classify", json={"transcript": "How's the weather today?", "focused_npc_id": "bell_vendor_1", "focused_npc_distance": 3.0, "facing_dot": 0.9})
        assert rc_q.status_code == 200
        assert rc_q.json()["route"] == "npc" and rc_q.json()["used_fallback"] is True

        rc_cmd = client.post("/route/classify", json={"transcript": "Make it rain right now", "focused_npc_id": "bell_vendor_1", "focused_npc_distance": 3.0, "facing_dot": 0.9})
        assert rc_cmd.status_code == 200
        assert rc_cmd.json()["route"] == "world"

        ps = client.post("/player/speak", json={"npc_id": "bell_vendor_1", "transcript": "How's the weather?", "weather": "HeavyRain", "overhearing_npc_ids": ["bell_porter_1"]})
        assert ps.status_code == 200
        body = ps.json()
        assert body["used_fallback"] is True
        assert body["overheard_by"] == ["bell_porter_1"]

        pe = client.post("/player/end_conversation", json={"npc_id": "bell_vendor_1"})
        assert pe.status_code == 200 and pe.json()["active_player_npc"] is None

        sp = client.post("/player/spatial", json={"current_settlement": "Bell Square", "approaching_settlement": "Orchard End"})
        assert sp.status_code == 200

        es = client.get("/engine/status")
        assert es.status_code == 200 and "engine" in es.json()
