"""Integration tests against downloaded ONNX models, presets, Whisper STT, and FastAPI/WS server."""

from __future__ import annotations

from pathlib import Path
from fastapi.testclient import TestClient

from server import AudioAIEngine, create_app, load_config

ROOT = Path(__file__).resolve().parent.parent


def test_disconnect_releases_microphone_without_recording(monkeypatch):
    from server import MicrophoneStream
    monkeypatch.setattr(MicrophoneStream, "start", lambda self: None)
    app = create_app(load_models=False)
    with TestClient(app) as client:
        with client.websocket_connect("/ws") as ws:
            assert ws.receive_json()["mode"] == "muted"
            ws.send_json({"type": "set_mode", "mode": "mic_vad"})
            assert ws.receive_json()["mode"] == "mic_vad"
            app.state.engine.vad._preroll.append(None)
        assert client.get("/health").json()["mode"] == "muted"
        assert not app.state.engine.vad._preroll


def test_real_models_and_presets() -> None:
    cfg = load_config()
    engine = AudioAIEngine(cfg, load_models=True)
    status = engine.status_dict()
    assert status["models"]["yamnet"], f"YAMNet failed: {status['model_errors']}"
    assert status["models"]["minilm"], f"MiniLM failed: {status['model_errors']}"

    # MiniLM intent accuracy sanity check
    pred, conf, _top, ms = engine.intent_matcher.match("Please make it snow and freeze the valley")
    assert pred == "weather_snow"
    assert conf > 0.45
    assert ms < 500.0

    pred_ign, _c2, _t2, _m2 = engine.intent_matcher.match("Hold on let me grab coffee and check my email")
    assert pred_ign == "ignore_chatter"

    # Real preset check (thunder & rain)
    thunder_wav = ROOT / "presets" / "thunder.wav"
    if thunder_wav.exists():
        res = engine.analyze_file(thunder_wav, play_audio=False, source="preset")["event"]
        assert res["track"] == "nonverbal"
        assert res["label"] in ("thunder", "rain", "wind", "Thunder", "Rain")
        assert res["latency_ms"] < 2000.0


def test_http_and_websocket_endpoints() -> None:
    cfg = load_config()
    app = create_app(cfg, load_models=True)
    with TestClient(app) as client:
        r = client.get("/health")
        assert r.status_code == 200
        assert r.json()["ready"] is True

        p = client.get("/presets")
        assert p.status_code == 200
        presets = p.json()
        assert len(presets) >= 4

        with client.websocket_connect("/ws") as ws:
            welcome = ws.receive_json()
            assert welcome["type"] == "service_status"

            ws.send_json({"type": "ping"})
            pong = ws.receive_json()
            assert pong["type"] == "pong"

            ws.send_json({"type": "play_preset", "clip_id": "whistle", "play_audio": False})
            msg1 = ws.receive_json()
            msg2 = ws.receive_json()
            types = {msg1["type"], msg2["type"]}
            assert "audio_level" in types
            assert "sound_event" in types
