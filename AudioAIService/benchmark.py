"""Benchmark AudioAIService accuracy and latency across real project audio & speech sentences."""

from __future__ import annotations

import json
import time
from pathlib import Path

from server import AudioAIEngine, load_config

ROOT = Path(__file__).resolve().parent

SPEECH_CASES = [
    ("Make it rain right now across the valley.", "weather_rain"),
    ("Summon a dark thunderstorm with lightning!", "weather_storm"),
    ("Can you make it snow and turn it to winter?", "weather_snow"),
    ("Cover the mountains in thick fog.", "weather_fog"),
    ("Clear up the sky, bring back the sun.", "weather_clear"),
    ("Turn the time to midnight under the stars.", "time_night"),
    ("Show me the sunset golden hour.", "time_sunset"),
    ("Open the water gate and let the waterfall roar.", "hydro_open_gate"),
    ("Light the campfire so it feels warm.", "fire_ignite"),
    ("Trigger a rockfall down the cliff.", "event_rockfall"),
    ("Show the northern lights aurora in the sky.", "event_aurora"),
    ("Release glowing sky lanterns!", "event_lanterns"),
    ("Cut the village lights for a blackout.", "event_outage"),
    ("Whistle and call my horse here.", "horse_recall"),
    ("Hold on I need to grab some coffee first.", "ignore_chatter"),
    ("Testing one two three microphone check.", "ignore_chatter"),
    ("Did you reply to that email yesterday?", "ignore_chatter"),
]


def main() -> None:
    cfg = load_config()
    t0 = time.perf_counter()
    engine = AudioAIEngine(cfg, load_models=True)
    load_s = time.perf_counter() - t0
    print(f"Loaded models in {load_s:.2f}s | status={json.dumps(engine.status_dict()['models'])}")

    print("\n=== NON-VERBAL PRESET BENCHMARK (YAMNet + DSP) ===")
    t_clock = 100.0
    for p in sorted((ROOT / "presets").glob("*.wav")):
        from ears.audio_ingest import load_audio_file
        audio = load_audio_file(p, engine.sr)
        res = engine.analyze_segment(audio, source="preset", allow_speech=True, now=t_clock).to_dict()
        t_clock += 30.0  # Separate virtual timestamps so cooldown doesn't mask individual clips
        top3 = ", ".join(f"{t['label']}({t['score']:.2f})" for t in res.get("top_tags", [])[:3])
        print(f"  {p.stem:<16} -> {res['label']:<14} conf={res['confidence']:.2f} applied={str(res['applied']):<5} {res['latency_ms']:5.1f}ms | {top3}")

    print("\n=== SPEECH INTENT BENCHMARK (MiniLM Zero-Shot) ===")
    if engine.intent_matcher is not None:
        ok = 0
        total_ms = 0.0
        for text, expected in SPEECH_CASES:
            pred, conf, _top, ms = engine.intent_matcher.match(text)
            total_ms += ms
            match = pred == expected
            ok += int(match)
            mark = "PASS" if match else "MISS"
            print(f"  [{mark}] {expected:<16} pred={pred:<16} conf={conf:.2f} {ms:4.1f}ms | {text}")
        print(f"\nIntent Accuracy: {ok}/{len(SPEECH_CASES)} ({100.0*ok/len(SPEECH_CASES):.1f}%) | Avg latency: {total_ms/len(SPEECH_CASES):.1f} ms")


if __name__ == "__main__":
    main()
