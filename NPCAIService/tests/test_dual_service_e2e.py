"""End-to-end dual-service integration test: AudioAIService <-> NPCAIService (in-process, 0 MB VRAM)."""

from __future__ import annotations

import importlib.util
import io
import sys
import wave
from pathlib import Path

from fastapi.testclient import TestClient

from engine.schemas import PlayerReplyDecision
from server import create_app as create_npc_app, load_config as load_npc_config


def _load_audio_server_module():
    repo_root = Path(__file__).resolve().parents[2]
    audio_dir = str(repo_root / "AudioAIService")
    if audio_dir not in sys.path:
        sys.path.insert(0, audio_dir)
    spec = importlib.util.spec_from_file_location("audio_ai_server_e2e", repo_root / "AudioAIService" / "server.py")
    assert spec is not None and spec.loader is not None
    mod = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = mod
    spec.loader.exec_module(mod)
    return mod


class _FakeSmartLLM:
    def __init__(self) -> None:
        self.route_calls: list[str] = []

    async def generate_player_turn(self, messages, max_tokens=None, id_slot=None):
        return PlayerReplyDecision(
            say="Clear sky above Bell Square today—good morning for trading!",
            emotion="happy",
            gesture="look_sky",
            action="wave",
            target_location="stay",
            mood_delta=3,
            memory_note="Traveler asked about the weather in Bell Square.",
        ), 14.0

    async def classify_voice_route(self, messages, id_slot=None):
        content = messages[1]["content"]
        self.route_calls.append(content)
        if "freezing" in content.lower():
            return {"route": "npc", "confidence": 0.93, "reason": "Casual weather complaint to villager"}, 9.0
        return {"route": "world", "confidence": 0.95, "reason": "Direct weather command"}, 8.0


def test_dual_service_voice_routing_dialogue_overhearing_and_piper_tts(tmp_path: Path) -> None:
    audio_mod = _load_audio_server_module()
    audio_cfg = audio_mod.load_config()
    npc_cfg = load_npc_config()
    npc_cfg["llm"]["base_url"] = "http://127.0.0.1:19999"
    npc_cfg["llm"]["timeout_sec"] = 0.3

    npc_app = create_npc_app(npc_cfg, memory_dir=tmp_path / "mem")
    fake_llm = _FakeSmartLLM()
    npc_app.state.llm = fake_llm
    npc_app.state.scheduler.llm = fake_llm

    audio_app = audio_mod.create_app(audio_cfg, load_models=False)

    with TestClient(npc_app) as npc_client, TestClient(audio_app) as audio_client:
        # Wire AudioAIService Tier-2 classifier directly to NPCAIService POST /route/classify
        audio_app.state.engine.router.route_classifier = lambda payload: npc_client.post("/route/classify", json=payload).json()

        # 1. Set spatial voice context facing Thomas Miller (bell_vendor_1)
        ctx_resp = audio_client.post("/voice_context", json={
            "focused_npc_id": "bell_vendor_1",
            "focused_npc_name": "Thomas Miller",
            "focused_npc_distance": 2.6,
            "facing_dot": 0.92,
            "weather": "Clear",
        })
        assert ctx_resp.status_code == 200

        # 2. Conversational weather question -> routes to NPC (zero world actions)
        r_q = audio_client.post("/analyze_text", json={"text": "How's the weather today?"})
        assert r_q.status_code == 200
        q_body = r_q.json()
        assert q_body["route"] == "npc"
        assert q_body["target_npc_id"] == "bell_vendor_1"
        assert q_body["actions"] == []

        # 3. Forward to NPCAIService /player/speak with silent overhearing neighbor
        ps = npc_client.post("/player/speak", json={
            "npc_id": q_body["target_npc_id"],
            "transcript": q_body["transcript"],
            "weather": "Clear",
            "overhearing_npc_ids": ["bell_porter_1"],
        })
        assert ps.status_code == 200
        reply = ps.json()
        assert reply["type"] == "player_reply"
        assert reply["overheard_by"] == ["bell_porter_1"]
        assert reply["used_fallback"] is False
        assert any(m["source_type"] == "overheard" for m in npc_client.get("/npcs/bell_porter_1/memory").json()["memories"])

        # 4. Synthesize real Piper ONNX PCM16 WAV from reply (0 MB VRAM)
        tts_resp = npc_client.post("/tts", json={"npc_id": reply["npc_id"], "text": reply["say"], "emotion": reply["emotion"]})
        assert tts_resp.status_code == 200
        assert tts_resp.headers["X-TTS-Engine"] == "piper"
        with wave.open(io.BytesIO(tts_resp.content), "rb") as wf:
            assert wf.getsampwidth() == 2 and wf.getnframes() > 1000

        # 5. Ambiguous environmental remark -> triggers real Tier-2 /route/classify on NPCAIService
        r_amb = audio_client.post("/analyze_text", json={"text": "It's freezing out here"})
        assert r_amb.status_code == 200
        assert r_amb.json()["route"] == "npc"
        assert r_amb.json()["target_npc_id"] == "bell_vendor_1"
        assert len(fake_llm.route_calls) == 1

        # 6. Clear imperative world command unlocked -> routes to Echo/world
        r_world = audio_client.post("/analyze_text", json={"text": "Make it rain"})
        assert r_world.status_code == 200
        assert r_world.json()["route"] == "world"
        assert r_world.json()["applied"] is True
        assert r_world.json()["actions"]

        # 7. Clear imperative world command with [T] lock -> routes to locked NPC
        audio_client.post("/voice_context", json={
            "focused_npc_id": "bell_vendor_1",
            "locked_npc_id": "bell_vendor_1",
            "focused_npc_distance": 2.6,
            "facing_dot": 0.92,
        })
        r_locked = audio_client.post("/analyze_text", json={"text": "Make it rain"})
        assert r_locked.status_code == 200
        assert r_locked.json()["route"] == "npc"
        assert r_locked.json()["target_npc_id"] == "bell_vendor_1"
        assert r_locked.json()["actions"] == []
