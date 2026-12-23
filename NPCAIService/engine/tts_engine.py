"""In-process CPU-only Piper ONNX TTS engine (0 MB VRAM) with LRU caching and optional SAPI fallback."""

from __future__ import annotations

import base64
import hashlib
import io
import logging
import subprocess
import threading
import time
import wave
from collections import OrderedDict
from pathlib import Path
from typing import Any

log = logging.getLogger(__name__)

# Emotion -> speaking pace multiplier (length_scale < 1.0 is faster, > 1.0 is slower)
_EMOTION_LENGTH_SCALE: dict[str, float] = {
    "excited": 0.88,
    "happy": 0.94,
    "urgent": 0.86,
    "scared": 0.88,
    "fear": 0.88,
    "annoyed": 0.93,
    "angry": 0.90,
    "sad": 1.14,
    "tired": 1.16,
    "calm": 1.02,
    "curious": 0.98,
    "wary": 1.04,
    "proud": 0.98,
    "jealous": 0.96,
}

_EMOTION_SAPI_RATE: dict[str, int] = {
    "excited": 2, "happy": 1, "angry": 1, "urgent": 2, "scared": 2, "fear": 2, "sad": -2, "tired": -2,
}


class PiperTTSEngine:
    """Thread-safe CPU-only Piper ONNX synthesizer keeping male/female models warm in RAM."""

    def __init__(self, tts_cfg: dict[str, Any] | None = None, root_dir: Path | None = None) -> None:
        cfg = tts_cfg or {}
        self.engine_mode = str(cfg.get("engine", "piper")).lower()
        base = root_dir or Path(__file__).resolve().parents[1]
        self.models_dir = base / str(cfg.get("models_dir", "models/piper"))
        self.male_voice = str(cfg.get("male_voice", "en_US-joe-medium"))
        self.female_voice = str(cfg.get("female_voice", "en_GB-alba-medium"))
        self.fallback_sapi = bool(cfg.get("fallback_sapi", True))
        self.cache_max = int(cfg.get("cache_max_entries", 128))

        self._voices: dict[str, Any] = {}
        self._load_errors: dict[str, str] = {}
        self._cache: OrderedDict[str, tuple[bytes, str]] = OrderedDict()
        self._lock = threading.Lock()
        self._piper_mod: Any = None
        self._piper_checked = False
        self.total_synthesized = 0
        self.cache_hits = 0
        self.recent_latencies_ms: list[float] = []

    def _import_piper(self) -> Any:
        if self._piper_checked:
            return self._piper_mod
        self._piper_checked = True
        try:
            import piper_tts as mod  # type: ignore
            self._piper_mod = mod
        except Exception:
            try:
                import piper as mod  # type: ignore
                self._piper_mod = mod
            except Exception as exc:
                self._load_errors["import"] = str(exc)
                self._piper_mod = None
        return self._piper_mod

    def _voice_id_for_gender(self, gender: str) -> str:
        return self.female_voice if (gender or "").strip().lower() == "female" else self.male_voice

    def _get_piper_voice(self, voice_id: str) -> Any | None:
        if self.engine_mode != "piper":
            return None
        with self._lock:
            if voice_id in self._voices:
                return self._voices[voice_id]
            mod = self._import_piper()
            if mod is None:
                return None
            model_path = self.models_dir / f"{voice_id}.onnx"
            cfg_path = self.models_dir / f"{voice_id}.onnx.json"
            if not model_path.exists():
                self._load_errors[voice_id] = f"Missing model file: {model_path}"
                return None
            try:
                voice = mod.PiperVoice.load(
                    str(model_path),
                    config_path=str(cfg_path) if cfg_path.exists() else None,
                    use_cuda=False,
                )
                self._voices[voice_id] = voice
                self._load_errors.pop(voice_id, None)
                return voice
            except Exception as exc:
                self._load_errors[voice_id] = str(exc)
                log.warning("Failed to load Piper voice %s: %s", voice_id, exc)
                return None

    def warmup(self) -> dict[str, bool]:
        """Pre-loads male and female voice models into CPU RAM and primes ONNX kernels (0 MB VRAM)."""
        result: dict[str, bool] = {}
        for vid in (self.male_voice, self.female_voice):
            voice = self._get_piper_voice(vid)
            ok = voice is not None
            if ok:
                try:
                    buf = io.BytesIO()
                    with self._lock:
                        with wave.open(buf, "wb") as wf:
                            voice.synthesize_wav("hi", wf)
                except Exception as exc:
                    log.warning("Piper warmup synthesis warning for %s: %s", vid, exc)
            result[vid] = ok
        return result

    def status(self) -> dict[str, Any]:
        male_exists = (self.models_dir / f"{self.male_voice}.onnx").exists()
        female_exists = (self.models_dir / f"{self.female_voice}.onnx").exists()
        avg_ms = (
            sum(self.recent_latencies_ms) / len(self.recent_latencies_ms)
            if self.recent_latencies_ms
            else 0.0
        )
        return {
            "engine": self.engine_mode,
            "vram_mb": 0,
            "male_voice": self.male_voice,
            "female_voice": self.female_voice,
            "models_present": {self.male_voice: male_exists, self.female_voice: female_exists},
            "loaded_voices": sorted(self._voices.keys()),
            "cache_entries": len(self._cache),
            "cache_hits": self.cache_hits,
            "total_synthesized": self.total_synthesized,
            "avg_latency_ms": round(avg_ms, 1),
            "fallback_sapi": self.fallback_sapi,
            "errors": dict(self._load_errors),
        }

    def _synthesize_sapi(self, text: str, gender: str, emotion: str) -> tuple[bytes, str]:
        voice_name = "Microsoft Zira Desktop" if (gender or "").strip().lower() == "female" else "Microsoft David Desktop"
        rate = _EMOTION_SAPI_RATE.get((emotion or "calm").strip().lower(), 0)
        safe_b64 = base64.b64encode(text.encode("utf-8")).decode("ascii")
        ps_script = (
            "Add-Type -AssemblyName System.Speech; "
            "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; "
            f"try {{ $s.SelectVoice('{voice_name}') }} catch {{}}; "
            f"$s.Rate = {rate}; "
            "$ms = New-Object System.IO.MemoryStream; "
            "$s.SetOutputToWaveStream($ms); "
            f"$t = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String('{safe_b64}')); "
            "$s.Speak($t); "
            "$s.Dispose(); "
            "[System.Convert]::ToBase64String($ms.ToArray())"
        )
        proc = subprocess.run(
            ["powershell", "-NoProfile", "-NonInteractive", "-Command", ps_script],
            capture_output=True, text=True, timeout=15,
        )
        if proc.returncode != 0 or not proc.stdout.strip():
            raise RuntimeError(proc.stderr.strip() or "empty SAPI TTS output")
        return base64.b64decode(proc.stdout.strip().splitlines()[-1]), voice_name

    def synthesize(self, text: str, gender: str = "male", emotion: str = "calm") -> tuple[bytes, str, float, bool, str]:
        """Returns (wav_bytes, voice_name, latency_ms, cache_hit, engine_used)."""
        clean_text = (text or "").strip()[:260]
        emo = (emotion or "calm").strip().lower()
        gen = (gender or "male").strip().lower()
        voice_id = self._voice_id_for_gender(gen)
        length_scale = _EMOTION_LENGTH_SCALE.get(emo, 1.0)
        cache_key = hashlib.sha256(f"{self.engine_mode}|{voice_id}|{length_scale:.2f}|{clean_text}".encode("utf-8")).hexdigest()[:24]

        t0 = time.perf_counter()
        with self._lock:
            cached = self._cache.get(cache_key)
            if cached is not None:
                self._cache.move_to_end(cache_key)
                self.cache_hits += 1
                wav_bytes, used_voice = cached
                engine_used = "piper" if used_voice in (self.male_voice, self.female_voice) else "sapi"
                return wav_bytes, used_voice, round((time.perf_counter() - t0) * 1000.0, 1), True, engine_used

        voice = self._get_piper_voice(voice_id)
        if voice is not None:
            buf = io.BytesIO()
            mod = self._import_piper()
            syn_cfg = None
            if mod is not None and hasattr(mod, "SynthesisConfig"):
                try:
                    syn_cfg = mod.SynthesisConfig(length_scale=length_scale)
                except Exception:
                    syn_cfg = None
            with self._lock:
                with wave.open(buf, "wb") as wf:
                    voice.synthesize_wav(clean_text, wf, syn_config=syn_cfg)
            wav_bytes = buf.getvalue()
            used_voice = voice_id
            engine_used = "piper"
        elif self.fallback_sapi:
            wav_bytes, used_voice = self._synthesize_sapi(clean_text, gen, emo)
            engine_used = "sapi"
        else:
            raise RuntimeError(f"Piper voice '{voice_id}' unavailable and SAPI fallback disabled")

        latency_ms = (time.perf_counter() - t0) * 1000.0
        with self._lock:
            self._cache[cache_key] = (wav_bytes, used_voice)
            self._cache.move_to_end(cache_key)
            while len(self._cache) > self.cache_max:
                self._cache.popitem(last=False)
            self.total_synthesized += 1
            self.recent_latencies_ms.append(latency_ms)
            self.recent_latencies_ms = self.recent_latencies_ms[-40:]
        return wav_bytes, used_voice, round(latency_ms, 1), False, engine_used
