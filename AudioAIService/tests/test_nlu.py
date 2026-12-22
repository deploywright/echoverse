"""Tests for Phase 7 bilingual (EN + FA) Semantic NLU, multi-command, context follow-ups, jokes, tone, and HTTP API."""

from __future__ import annotations

from fastapi.testclient import TestClient

from ears.nlu import SemanticNLU, detect_language
from ears.router import DecisionRouter
from server import create_app, load_config


def test_bilingual_language_and_indirect_commands() -> None:
    nlu = SemanticNLU()
    assert detect_language("بارون ببار") == "fa"
    assert detect_language("Make it rain") == "en"

    fa = nlu.parse("بارون ببار")
    assert "weather_rain" in fa.intents
    assert any(a["CapabilityId"] == "weather.set_rain" for a in fa.actions)

    indirect_en = nlu.parse("It is way too dark, I can't see anything")
    assert "time_dawn" in indirect_en.intents

    indirect_hot = nlu.parse("هوا خیلی گرمه")
    assert "weather_wind" in indirect_hot.intents

    neg = nlu.parse("بارون نیاد لطفا")
    assert "weather_rain" not in neg.intents

    neg_en = nlu.parse("Don't make it rain")
    assert "weather_rain" not in neg_en.intents
    assert neg_en.negated is True

    compound_en = nlu.parse("Let it drizzle until sunset, then clear up.")
    assert "weather_rain" in compound_en.intents
    assert "time_sunset" in compound_en.intents
    assert "weather_clear" in compound_en.intents


def test_multi_command_and_context_followup() -> None:
    nlu = SemanticNLU()
    multi = nlu.parse("Make it rain and strike lightning and turn to night")
    assert {"weather_rain", "weather_thunder", "time_night"}.issubset(set(multi.intents))
    assert len(multi.actions) >= 4

    more = nlu.parse("more")
    assert more.is_followup is True
    assert more.actions

    stop = nlu.parse("بسه")
    assert stop.is_followup is True
    assert any(a.get("Option") == "Clear" for a in stop.actions)


def test_joke_guard_and_emotion_tone() -> None:
    nlu = SemanticNLU()
    joke = nlu.parse("destroy the village with lightning haha just kidding")
    assert joke.intents == ["ignore_joke"]
    assert joke.actions == []

    angry = nlu.parse("I am furious, bring thunder!", tone={"loudness": "shout"})
    assert angry.emotion == "angry"
    assert angry.delivery == "shout"
    assert angry.mood_delta < -10


def test_router_integrates_nlu_and_api_endpoints() -> None:
    cfg = load_config()
    router = DecisionRouter(cfg)
    dec = router.route_speech("باران و رعد و برق بزن", "ignore_chatter", 0.0, "mic", 12.0, now=100.0)
    assert dec.applied is True
    assert dec.language == "fa"
    assert len(dec.actions) >= 3

    # Critical regression test: negation MUST block MiniLM fallback!
    dec_neg = router.route_speech("Don't make it rain", "weather_rain", 0.92, "mic", 10.0, now=200.0)
    assert dec_neg.applied is False
    assert dec_neg.label == "negated_command"
    assert dec_neg.actions == []

    app = create_app(cfg, load_models=False)
    with TestClient(app) as client:
        assert client.get("/devices").status_code == 200
        assert client.get("/metrics").status_code == 200
        sens = client.post("/sensitivity", json={"sensitivity": 0.75})
        assert sens.status_code == 200
        txt = client.post("/analyze_text", json={"text": "light the campfire please", "loudness": "normal"})
        assert txt.status_code == 200
        assert txt.json()["applied"] is True
