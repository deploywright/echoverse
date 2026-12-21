"""CLI demo to test AudioAIService against any audio file, preset, or live microphone."""

from __future__ import annotations

import argparse
import json
import time
from pathlib import Path

from server import AudioAIEngine, load_config
from ears.audio_ingest import MicrophoneStream
from ears.dsp_features import compute_level


def main() -> None:
    parser = argparse.ArgumentParser(description="Echoverse AudioAIService CLI")
    parser.add_argument("--file", type=str, help="Analyze a single .wav/.mp3/.ogg file")
    parser.add_argument("--preset", type=str, help="Analyze a built-in preset clip id")
    parser.add_argument("--play", action="store_true", help="Play audio while analyzing")
    parser.add_argument("--mic", action="store_true", help="Run live microphone listener")
    parser.add_argument("--no-models", action="store_true", help="DSP-only mode without ONNX/Whisper")
    args = parser.parse_args()

    cfg = load_config()
    engine = AudioAIEngine(cfg, load_models=not args.no_models)
    print(json.dumps(engine.status_dict(), indent=2))

    if args.file:
        res = engine.analyze_file(args.file, play_audio=args.play, source="file")
        print(json.dumps(res["event"], indent=2))
        return

    if args.preset:
        target = Path(__file__).resolve().parent / "presets" / f"{args.preset}.wav"
        res = engine.analyze_file(target, play_audio=args.play, source="preset")
        print(json.dumps(res["event"], indent=2))
        return

    if args.mic:
        mic = MicrophoneStream(sample_rate=engine.sr, frame_ms=int(cfg["vad"]["frame_ms"]))
        mic.start()
        print("Listening on microphone... Press Ctrl+C to stop.")
        try:
            while True:
                try:
                    frame = mic.frames.get(timeout=0.1)
                except Exception:
                    continue
                lvl = compute_level(frame, engine.sr)
                kind, seg = engine.vad.push_frame(frame)
                if kind == "long_silence":
                    dec = engine.router.route_long_silence(source="mic")
                    print("[SILENCE]", json.dumps(dec.to_dict()))
                elif kind == "segment" and seg is not None:
                    dec = engine.analyze_segment(seg, source="mic", allow_speech=True)
                    print(f"[EVENT rms={lvl.rms:.2f}]", json.dumps(dec.to_dict()))
                time.sleep(0.001)
        except KeyboardInterrupt:
            pass
        finally:
            mic.stop()
        return

    parser.print_help()


if __name__ == "__main__":
    main()
