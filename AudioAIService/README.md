# Echoverse `AudioAIService`

Lightweight, local **World Listener AI** service for Echoverse (`127.0.0.1:8765`).

It unifies **three input sources** — Live Microphone, uploaded audio files (`.wav`/`.mp3`/`.ogg`), and built-in test presets — into a single low-latency pipeline feeding Echoverse's `WorldEngineHub` allowlisted capabilities (`41` total engine capabilities; `24` audio-safe capabilities enabled in `config.json`).

## Pipeline Architecture

1. **DSP & Activity Gate (`ears/dsp_features.py`):** `< 2 ms` CPU 4-band FFT meter (`rms`, `bass`, `mid`, `high`, `air`), `EnergyVAD` with `240 ms` pre-roll buffer, echo guard margin, tone/loudness estimation, and clap/whistle heuristics.
2. **Non-Verbal Audio Tagger (`ears/nonverbal_tagger.py`):** `YAMNet ONNX` (`~15 MB`, `521` AudioSet classes on CPU via `onnxruntime`) detecting `clap`, `glass_break`, `thunder`, `rain`, `wind`, `laughter`, `fire_crackle`, `whistle`, `shout_anger`, and `music` while ignoring `cough`, `breathing`, `typing`, `static`, etc.
3. **Speech-to-Intent (`ears/speech_intent.py`):** `faster-whisper` (`base.en` / `small.en`, auto CUDA → CPU fallback) + quantized `all-MiniLM-L6-v2` ONNX (`~23 MB`) zero-shot intent matcher mapping natural English speech to `25` intents (including `ignore_chatter`) without requiring a heavy LLM.
4. **Decision Router (`ears/router.py`):** Enforces `WorldEngineHub` capability allowlist (blocks destructive actions like `world.reset`), confidence thresholds, per-event cooldowns, and persistent valley mood (`-100..+100`).
5. **Transport (`server.py`):** FastAPI + WebSocket (`ws://127.0.0.1:8765/ws`, HTTP `/health`, `/presets`, `/analyze_file`).

## Quick Start

```powershell
cd AudioAIService
pip install -r requirements.txt
python download_models.py          # Downloads YAMNet ONNX (~15 MB) + MiniLM ONNX (~23 MB) into models/
python benchmark.py                # Measure real latency & accuracy on presets + speech sentences
python server.py                   # Start local WebSocket/HTTP server on 127.0.0.1:8765
```

### CLI Testing
```powershell
python cli_demo.py --preset thunder --play
python cli_demo.py --file path\to\voice_or_sfx.wav --play
python cli_demo.py --mic
```

### Running Tests
```powershell
pytest -v
```

## WebSocket Protocol (`ws://127.0.0.1:8765/ws`)

- **Server → Unity:** `service_status`, `audio_level` (~24 Hz for live Floating Storm Glass animation), `sound_event` (`source`, `track`, `label`, `transcript`, `confidence`, `latency_ms`, `mood_score`, `mood_delta`, `element`, `applied`, `reason`, `actions[]`).
- **Unity → Server:** `set_mode` (`muted` | `mic_vad` | `mic_ptt`, `sensitivity`, `ducking_level`, `ptt_active`), `analyze_file` (`path`, `play_audio`), `play_preset` (`clip_id`, `play_audio`), `ping`.

## Measured Benchmark (Local Machine, CPU Fallback for Whisper)

- **Startup load (YAMNet + MiniLM + Whisper `base.en`):** `2.33 s`
- **Test suite (`pytest -v`):** `8/8 passed` (`5.55 s`)
- **Zero-shot Speech Intent (`all-MiniLM-L6-v2` quantized ONNX):** `17/17 (100.0%)`, avg latency `8.3 ms`
- **Spoken WAV End-to-End (`Whisper` → `MiniLM` → `Router`):**
  - `"Make it rain across the valley right now."` → `weather_rain` (`conf=0.885`, `applied=True`, `879 ms`)
  - `"Open the water gate and release the waterfall."` → `hydro_open_gate` (`conf=0.939`, `applied=True`, `1321 ms`)
  - Casual chatter → ignored (`applied=False`)
- **Non-Verbal Presets (`YAMNet ONNX` + DSP):**
  - `clap` → `clap` (`conf=0.92`, `applied=True`, `3.7 ms`)
  - `whistle` → `whistle` (`conf=0.95`, `applied=True`, `12.3 ms`)
  - `wind` → `wind` (`conf=0.33`, `applied=True`, `19.8 ms`)
  - `thunder` → `rain` (`conf=0.46`, `applied=True`, `16.1 ms`; `Thunderstorm` at `0.30` in averaged 5s clip window)
  - Note: `fire_crackle` and `rain` presets score `< 0.30` under zero-shot averaging, making them clean candidates for peak-window scoring or a small head trained on YAMNet's `output_1` (`1024`-dim embedding).
- **CUDA Note:** `ears/speech_intent.py` probes `cublas64_12.dll` safely on Windows before invoking CUDA; if only CUDA 13 (`cublas64_13.dll`) is installed, it falls back cleanly to CPU `int8` without crashing or deadlocking.
