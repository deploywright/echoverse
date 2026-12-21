"""Fast unit tests for DSP features, VAD, echo guard, allowlist, cooldowns, and valley mood."""

from __future__ import annotations

import json
from pathlib import Path
import numpy as np

from ears.dsp_features import EnergyVAD, compute_level, detect_fast_cue, estimate_tone
from ears.router import DecisionRouter

ROOT = Path(__file__).resolve().parent.parent


def load_cfg() -> dict:
    with open(ROOT / "config.json", "r", encoding="utf-8") as f:
        return json.load(f)


def test_compute_level_silence_and_sine() -> None:
    sr = 16000
    silent = np.zeros(480, dtype=np.float32)
    lvl0 = compute_level(silent, sr)
    assert lvl0.rms == 0.0
    assert lvl0.peak == 0.0

    t = np.arange(1600, dtype=np.float32) / sr
    tone = 0.5 * np.sin(2 * np.pi * 1000.0 * t)
    lvl1 = compute_level(tone, sr)
    assert lvl1.rms > 0.5
    assert lvl1.mid > 0.2
    assert 900.0 <= lvl1.dominant_hz <= 1100.0


def test_detect_fast_cue_whistle_and_clap() -> None:
    sr = 16000
    t = np.arange(int(0.5 * sr), dtype=np.float32) / sr
    whistle = 0.4 * np.sin(2 * np.pi * 1850.0 * t)
    cue, conf = detect_fast_cue(whistle, sr)
    assert cue == "whistle"
    assert conf > 0.6

    clap = np.zeros(int(0.35 * sr), dtype=np.float32)
    rng = np.random.default_rng(42)
    clap[1000:1300] = rng.standard_normal(300).astype(np.float32) * 0.45
    clap[1050] = 0.95
    cue2, conf2 = detect_fast_cue(clap, sr)
    assert cue2 == "clap"
    assert conf2 > 0.35


def test_vad_segment_and_echo_guard() -> None:
    vad = EnergyVAD(sample_rate=16000, frame_ms=30, rms_threshold=0.02, min_speech_ms=120, silence_hangover_ms=120)
    quiet = np.zeros(480, dtype=np.float32)
    loud = np.ones(480, dtype=np.float32) * 0.08

    # Raise game echo level so moderate noise does NOT trigger
    vad.game_audio_level = 0.8
    assert vad.effective_threshold() > 0.1
    assert vad.push_frame(loud) == (None, None)

    # Lower echo level -> triggers normally and emits segment on hangover
    vad.game_audio_level = 0.0
    for _ in range(6):
        vad.push_frame(loud)
    emitted = None
    for _ in range(6):
        kind, seg = vad.push_frame(quiet)
        if kind == "segment":
            emitted = seg
            break
    assert emitted is not None
    assert emitted.size > 0


def test_router_allowlist_and_cooldown() -> None:
    cfg = load_cfg()
    cfg["speech_intents"]["evil_reset"] = {
        "examples": ["reset everything"],
        "element": "neutral",
        "mood_delta": 0,
        "cooldown_sec": 0.0,
        "actions": [{"CapabilityId": "world.reset"}],
    }
    router = DecisionRouter(cfg)

    # world.reset MUST be stripped by allowlist
    d_bad = router.route_speech("reset everything", "evil_reset", 0.95, "mic", 10.0, now=10.0)
    assert not d_bad.applied
    assert d_bad.actions == []

    # Valid rain intent fires once, then blocked by cooldown immediately after
    d1 = router.route_speech("make it rain", "weather_rain", 0.88, "mic", 15.0, now=20.0)
    assert d1.applied
    assert d1.actions[0]["CapabilityId"] == "weather.set_preset"
    mood_after = router.mood_score
    assert mood_after < 0

    d2 = router.route_speech("make it rain", "weather_rain", 0.88, "mic", 15.0, now=20.5)
    assert not d2.applied
    assert "Cooldown" in d2.reason

    d3 = router.route_speech("make it rain", "weather_rain", 0.88, "mic", 15.0, now=25.0)
    assert d3.applied


def test_router_ignores_low_confidence_and_cough() -> None:
    cfg = load_cfg()
    router = DecisionRouter(cfg)

    d_low = router.route_speech("hmm maybe rain", "weather_rain", 0.22, "mic", 10.0, now=10.0)
    assert not d_low.applied

    d_cough = router.route_nonverbal([{"label": "Cough", "score": 0.92}], "mic", 18.0, now=12.0)
    assert not d_cough.applied
    assert d_cough.label == "Cough"


def test_router_shout_mood_penalty_and_tone() -> None:
    cfg = load_cfg()
    router = DecisionRouter(cfg)
    sr = 16000
    loud_wave = np.ones(16000, dtype=np.float32) * 0.45
    tone = estimate_tone(loud_wave, sr)
    assert tone["loudness"] == "shout"

    d = router.route_speech("bring a storm", "weather_storm", 0.90, "mic", 12.0, tone=tone, now=50.0)
    assert d.applied
    assert d.mood_delta == -26  # -20 storm - 6 shout
