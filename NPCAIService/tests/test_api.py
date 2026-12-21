"""HTTP + WebSocket integration tests for NPCAIService."""

from __future__ import annotations

from pathlib import Path
from fastapi.testclient import TestClient

from server import create_app, load_config


def test_http_and_websocket_roundtrip_with_fallback(tmp_path: Path) -> None:
    cfg = load_config()
    # Point to unreachable port to deterministically verify instant offline fallback over WS/HTTP
    cfg["llm"]["base_url"] = "http://127.0.0.1:19999"
    cfg["llm"]["timeout_sec"] = 0.4
    app = create_app(cfg, memory_dir=tmp_path / "mem")

    with TestClient(app) as client:
        h = client.get("/health")
        assert h.status_code == 200
        assert h.json()["npc_count"] == 12

        npcs = client.get("/npcs").json()
        assert len(npcs) == 12

        r = client.post("/event", json={"event": "Heavy thunderstorm", "weather": "Thunderstorm", "turns": 2})
        assert r.status_code == 200
        data = r.json()
        assert len(data["conversations"]) == 3
        for conv in data["conversations"]:
            assert conv["outcome"]["type"] == "conversation_outcome"
            assert len(conv["outcome"]["directives"]) == 2
            assert all(d["free_steering"] is True for d in conv["outcome"]["directives"])

        mem = client.get("/npcs/bell_vendor_1/memory").json()
        assert len(mem["memories"]) >= 3

        with client.websocket_connect("/ws") as ws:
            status = ws.receive_json()
            assert status["type"] == "service_status"

            ws.send_json({"type": "ping"})
            pong = ws.receive_json()
            assert pong["type"] == "pong"

            ws.send_json({"type": "reset_memories"})
            rst = ws.receive_json()
            assert rst["type"] == "memories_reset"
            assert rst["count"] == 12
