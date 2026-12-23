"""Tests for Tier-1/Tier-2 smart voice routing (Echo/world vs NPC), [T] lock, conversational guard, and WS context."""

from __future__ import annotations

from fastapi.testclient import TestClient

from ears.router import DecisionRouter, VoiceContext
from server import create_app, load_config


def test_nonverbal_always_routes_to_world_even_when_locked() -> None:
    cfg = load_config()
    router = DecisionRouter(cfg)
    router.set_voice_context({"focused_npc_id": "bell_vendor_1", "locked_npc_id": "bell_vendor_1", "focused_npc_distance": 2.0, "facing_dot": 0.95})
    dec = router.route_nonverbal([{"label": "Clapping", "score": 0.85}], source="mic", latency_ms=5.0, now=10.0)
    assert dec.applied is True
    assert dec.route == "world"
    assert dec.target_npc_id is None


def test_manual_lock_routes_even_imperative_commands_to_npc() -> None:
    cfg = load_config()
    router = DecisionRouter(cfg)
    ctx = VoiceContext(focused_npc_id="bell_vendor_1", locked_npc_id="bell_vendor_1", focused_npc_distance=3.0, facing_dot=0.9)
    dec = router.route_speech("Make it rain right now", "weather_rain", 0.95, "mic", 4.0, now=20.0, voice_context=ctx)
    assert dec.applied is True
    assert dec.route == "npc"
    assert dec.target_npc_id == "bell_vendor_1"
    assert dec.actions == []
    assert dec.confidence == 1.0


def test_clear_imperative_world_command_overrides_unlocked_npc() -> None:
    cfg = load_config()
    router = DecisionRouter(cfg)
    ctx = VoiceContext(focused_npc_id="bell_vendor_1", focused_npc_distance=2.8, facing_dot=0.92)
    for idx, (text, intent) in enumerate([
        ("Make it rain", "weather_rain"),
        ("Summon a thunderstorm", "weather_storm"),
        ("Light the campfire", "fire_ignite"),
    ]):
        dec = router.route_speech(text, intent, 0.90, "mic", 3.0, now=100.0 + idx * 10.0, voice_context=ctx)
        assert dec.applied is True, text
        assert dec.route == "world", text
        assert dec.target_npc_id is None
        assert dec.actions


def test_conversational_questions_and_small_talk_never_trigger_weather() -> None:
    cfg = load_config()
    router = DecisionRouter(cfg)
    facing_ctx = VoiceContext(focused_npc_id="bell_vendor_1", focused_npc_distance=3.0, facing_dot=0.88)

    phrases = [
        ("How's the weather today?", "weather_clear"),
        ("Is it going to rain today?", "weather_rain"),
        ("Nice weather today!", "weather_clear"),
        ("Hello!", "ignore_chatter"),
    ]
    # Facing NPC -> route to NPC, zero world actions!
    for text, fake_intent in phrases:
        dec = router.route_speech(text, fake_intent, 0.85, "mic", 2.0, now=200.0, voice_context=facing_ctx)
        assert dec.route == "npc", text
        assert dec.target_npc_id == "bell_vendor_1"
        assert dec.applied is True
        assert dec.actions == []

    # Alone (no NPC) -> safely ignored, zero world actions!
    alone_ctx = VoiceContext()
    for text, fake_intent in phrases:
        dec = router.route_speech(text, fake_intent, 0.85, "mic", 2.0, now=210.0, voice_context=alone_ctx)
        assert dec.route == "ignore", text
        assert dec.target_npc_id is None
        assert dec.applied is False
        assert dec.actions == []


def test_tier2_ambiguous_remark_invokes_classifier_and_obeys_verdict() -> None:
    cfg = load_config()
    seen_payloads: list[dict] = []

    def classify_npc(payload: dict) -> dict:
        seen_payloads.append(payload)
        return {"route": "npc", "confidence": 0.91, "reason": "Casual remark to nearby villager"}

    router_npc = DecisionRouter(cfg, route_classifier=classify_npc)
    ctx = VoiceContext(focused_npc_id="bell_vendor_1", focused_npc_name="Thomas Miller", focused_npc_distance=3.2, facing_dot=0.85)
    d_npc = router_npc.route_speech("It's freezing out here", "weather_snow", 0.72, "mic", 4.0, now=300.0, voice_context=ctx)
    assert len(seen_payloads) == 1
    assert d_npc.route == "npc" and d_npc.target_npc_id == "bell_vendor_1" and d_npc.actions == []

    def classify_world(payload: dict) -> dict:
        return {"route": "world", "confidence": 0.88, "reason": "Indirect world request"}

    router_world = DecisionRouter(cfg, route_classifier=classify_world)
    d_world = router_world.route_speech("Too hot today", "weather_wind", 0.75, "mic", 4.0, now=310.0, voice_context=ctx)
    assert d_world.route == "world" and d_world.applied is True and d_world.actions

    # Offline fallback favors close/active NPC
    def boom(_payload: dict) -> dict:
        raise RuntimeError("NPCAIService offline")

    router_fb = DecisionRouter(cfg, route_classifier=boom)
    d_fb = router_fb.route_speech("It's freezing out here", "weather_snow", 0.72, "mic", 4.0, now=320.0, voice_context=ctx)
    assert d_fb.route == "npc" and d_fb.target_npc_id == "bell_vendor_1"


def test_http_and_ws_voice_context_roundtrip() -> None:
    cfg = load_config()
    cfg["routing"]["npc_service_url"] = "http://127.0.0.1:19998"
    cfg["routing"]["tier2_timeout_sec"] = 0.2
    app = create_app(cfg, load_models=False)
    with TestClient(app) as client:
        r_post = client.post("/voice_context", json={
            "focused_npc_id": "bell_vendor_1",
            "focused_npc_name": "Thomas Miller",
            "focused_npc_distance": 2.5,
            "facing_dot": 0.94,
        })
        assert r_post.status_code == 200
        assert client.get("/voice_context").json()["focused_npc_id"] == "bell_vendor_1"

        r_q = client.post("/analyze_text", json={"text": "How's the weather today?"})
        assert r_q.status_code == 200
        assert r_q.json()["route"] == "npc" and r_q.json()["target_npc_id"] == "bell_vendor_1"

        r_cmd = client.post("/analyze_text", json={"text": "Make it rain"})
        assert r_cmd.status_code == 200
        assert r_cmd.json()["route"] == "world" and r_cmd.json()["applied"] is True

        # Per-request voice_context override with lock
        r_lock = client.post("/analyze_text", json={
            "text": "Make it snow",
            "voice_context": {"focused_npc_id": "orchard_vendor_1", "locked_npc_id": "orchard_vendor_1", "focused_npc_distance": 2.0, "facing_dot": 0.9},
        })
        assert r_lock.status_code == 200
        assert r_lock.json()["route"] == "npc" and r_lock.json()["target_npc_id"] == "orchard_vendor_1"

        with client.websocket_connect("/ws") as ws:
            _ = ws.receive_json()
            ws.send_json({
                "type": "set_voice_context",
                "ack": True,
                "payload": {"focused_npc_id": "mill_vendor_1", "focused_npc_distance": 4.0, "facing_dot": 0.8},
            })
            ack = ws.receive_json()
            assert ack["type"] == "voice_context_updated"
            assert ack["voice_context"]["focused_npc_id"] == "mill_vendor_1"
