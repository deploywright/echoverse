"""Lightweight speech-to-text (faster-whisper) and zero-shot ONNX intent matcher (all-MiniLM-L6-v2)."""

from __future__ import annotations

import ctypes
import sys
import time
from pathlib import Path
import numpy as np
import onnxruntime as ort
from tokenizers import Tokenizer

_CUDA_CHECKED: bool | None = None


def _has_cublas12() -> bool:
    global _CUDA_CHECKED
    if _CUDA_CHECKED is not None:
        return _CUDA_CHECKED
    if sys.platform != "win32":
        _CUDA_CHECKED = True
        return True
    try:
        ctypes.WinDLL("cublas64_12.dll")
        _CUDA_CHECKED = True
    except OSError:
        _CUDA_CHECKED = False
    return _CUDA_CHECKED


def _mean_pool_normalize(hidden: np.ndarray, attention_mask: np.ndarray) -> np.ndarray:
    mask = attention_mask[:, :, None].astype(np.float32)
    summed = np.sum(hidden * mask, axis=1)
    counts = np.maximum(np.sum(mask, axis=1), 1e-9)
    emb = summed / counts
    norm = np.linalg.norm(emb, axis=1, keepdims=True)
    return emb / np.maximum(norm, 1e-9)


class MiniLMIntentMatcher:
    """Zero-shot intent matcher over speech_intents using quantized MiniLM ONNX (~23 MB, CPU ~8-15ms)."""

    def __init__(self, onnx_path: str | Path, tokenizer_path: str | Path, speech_intents: dict) -> None:
        self.onnx_path = Path(onnx_path)
        self.tokenizer_path = Path(tokenizer_path)
        if not self.onnx_path.exists():
            raise FileNotFoundError(f"MiniLM ONNX model not found: {self.onnx_path}")
        if not self.tokenizer_path.exists():
            raise FileNotFoundError(f"MiniLM tokenizer not found: {self.tokenizer_path}")

        self.tokenizer = Tokenizer.from_file(str(self.tokenizer_path))
        self.tokenizer.enable_truncation(max_length=128)
        self.tokenizer.enable_padding(pad_id=0, pad_token="[PAD]")

        self.session = ort.InferenceSession(str(self.onnx_path), providers=["CPUExecutionProvider"])
        self.input_names = {inp.name for inp in self.session.get_inputs()}

        self.intent_keys: list[str] = []
        example_texts: list[str] = []
        for key, spec in speech_intents.items():
            for ex in spec.get("examples", []):
                self.intent_keys.append(key)
                example_texts.append(ex)

        self.example_embeddings = self.encode(example_texts)

    def encode(self, texts: list[str]) -> np.ndarray:
        if not texts:
            return np.zeros((0, 384), dtype=np.float32)
        encs = self.tokenizer.encode_batch(texts)
        input_ids = np.array([e.ids for e in encs], dtype=np.int64)
        attention_mask = np.array([e.attention_mask for e in encs], dtype=np.int64)
        feed = {"input_ids": input_ids, "attention_mask": attention_mask}
        if "token_type_ids" in self.input_names:
            feed["token_type_ids"] = np.zeros_like(input_ids, dtype=np.int64)
        hidden = self.session.run(None, feed)[0]
        return _mean_pool_normalize(hidden, attention_mask).astype(np.float32)

    def match(self, text: str) -> tuple[str, float, list[dict], float]:
        t0 = time.perf_counter()
        cleaned = (text or "").strip()
        if not cleaned or len(self.intent_keys) == 0:
            return "ignore_chatter", 0.0, [], 0.0

        q = self.encode([cleaned])[0]
        sims = self.example_embeddings @ q

        # Best similarity per intent class, blended lightly with antonym guard for opposing commands
        best_per_intent: dict[str, float] = {}
        for k, s in zip(self.intent_keys, sims):
            val = float(s)
            if k not in best_per_intent or val > best_per_intent[k]:
                best_per_intent[k] = val

        low_text = cleaned.lower()
        if any(w in low_text for w in ("open", "release", "unleash")) and "hydro_open_gate" in best_per_intent:
            best_per_intent["hydro_open_gate"] += 0.06
            if "hydro_close_gate" in best_per_intent:
                best_per_intent["hydro_close_gate"] -= 0.08
        elif any(w in low_text for w in ("close", "shut", "block")) and "hydro_close_gate" in best_per_intent:
            best_per_intent["hydro_close_gate"] += 0.06
            if "hydro_open_gate" in best_per_intent:
                best_per_intent["hydro_open_gate"] -= 0.08
        if any(w in low_text for w in ("extinguish", "put out", "douse")) and "fire_extinguish" in best_per_intent:
            best_per_intent["fire_extinguish"] += 0.08
            if "fire_ignite" in best_per_intent:
                best_per_intent["fire_ignite"] -= 0.08

        ranked = sorted(best_per_intent.items(), key=lambda kv: kv[1], reverse=True)
        best_key, best_score = ranked[0]
        conf = float(np.clip(best_score, 0.0, 1.0))
        top_matches = [{"intent": k, "score": round(v, 4)} for k, v in ranked[:4]]
        latency_ms = (time.perf_counter() - t0) * 1000.0
        return best_key, conf, top_matches, latency_ms


class WhisperSTT:
    """Thin wrapper over faster-whisper supporting auto/en/fa language detection and safe CUDA -> CPU fallback."""

    def __init__(self, model_size: str = "base.en", device: str = "auto", compute_type: str = "int8_float16", language: str = "auto") -> None:
        from faster_whisper import WhisperModel

        self.model_size = model_size
        self.language_pref = (language or "auto").lower()
        self.is_multilingual = not model_size.endswith(".en")
        self.device_used = "cpu"
        self.compute_used = "int8"

        if device in ("auto", "cuda") and _has_cublas12():
            try:
                candidate = WhisperModel(model_size, device="cuda", compute_type=compute_type)
                warm_segs, _ = candidate.transcribe(
                    np.zeros(4000, dtype=np.float32),
                    language="en" if not self.is_multilingual else None,
                    beam_size=1,
                    vad_filter=False,
                )
                list(warm_segs)
                self.model = candidate
                self.device_used = "cuda"
                self.compute_used = compute_type
                return
            except Exception:
                pass
        self.model = WhisperModel(model_size, device="cpu", compute_type="int8")

    def transcribe(self, audio_16k: np.ndarray) -> tuple[str, float]:
        text, _lang, latency_ms = self.transcribe_with_lang(audio_16k)
        return text, latency_ms

    def transcribe_with_lang(self, audio_16k: np.ndarray) -> tuple[str, str, float]:
        t0 = time.perf_counter()
        x = np.asarray(audio_16k, dtype=np.float32).reshape(-1)
        if x.size < 3200:
            return "", "en", 0.0
        # Lightweight DC/hum high-pass cleanup for noise suppression
        x = x - np.mean(x)
        peak = float(np.max(np.abs(x)))
        if peak < 0.004:
            return "", "en", 0.0
        if self.is_multilingual and self.language_pref == "auto":
            lang_arg = None
        elif self.is_multilingual and self.language_pref in ("en", "fa"):
            lang_arg = self.language_pref
        else:
            lang_arg = "en"
        segments, info = self.model.transcribe(
            x,
            language=lang_arg,
            beam_size=1,
            best_of=1,
            vad_filter=False,
            condition_on_previous_text=False,
        )
        text = " ".join(s.text.strip() for s in segments if s.text.strip()).strip()
        detected = getattr(info, "language", lang_arg or "en") or "en"
        latency_ms = (time.perf_counter() - t0) * 1000.0
        return text, detected, latency_ms
