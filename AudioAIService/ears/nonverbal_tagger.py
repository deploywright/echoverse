"""Lightweight YAMNet ONNX AudioSet (521-class) non-verbal sound tagger."""

from __future__ import annotations

import csv
import time
from pathlib import Path
import numpy as np
import onnxruntime as ort


def _hz_to_mel(hz: np.ndarray) -> np.ndarray:
    return 1127.0 * np.log(1.0 + hz / 700.0)


def _mel_to_hz(mel: np.ndarray) -> np.ndarray:
    return 700.0 * (np.exp(mel / 1127.0) - 1.0)


def _build_yamnet_mel_matrix(
    num_mel_bins: int = 64,
    num_spectrogram_bins: int = 257,
    sr: int = 16000,
    lower_edge_hertz: float = 125.0,
    upper_edge_hertz: float = 7500.0,
) -> np.ndarray:
    """Standard AudioSet / YAMNet triangular mel filterbank matrix [257, 64]."""
    nyquist = sr / 2.0
    linear_freqs = np.linspace(0.0, nyquist, num_spectrogram_bins, dtype=np.float32)
    mel_edges = np.linspace(
        _hz_to_mel(np.array(lower_edge_hertz)),
        _hz_to_mel(np.array(upper_edge_hertz)),
        num_mel_bins + 2,
        dtype=np.float32,
    )
    hz_edges = _mel_to_hz(mel_edges)
    fb = np.zeros((num_spectrogram_bins, num_mel_bins), dtype=np.float32)
    for i in range(num_mel_bins):
        lo, center, hi = hz_edges[i], hz_edges[i + 1], hz_edges[i + 2]
        up = (linear_freqs - lo) / max(1e-6, center - lo)
        down = (hi - linear_freqs) / max(1e-6, hi - center)
        fb[:, i] = np.maximum(0.0, np.minimum(up, down))
    return fb


def compute_yamnet_log_mel_patches(waveform_16k: np.ndarray, sr: int = 16000) -> np.ndarray:
    """Convert 16kHz mono float32 waveform into YAMNet patches [N, 1, 96, 64] / [N, 96, 64]."""
    x = np.asarray(waveform_16k, dtype=np.float32).reshape(-1)
    min_len = int(sr * 0.975)  # 15600 samples
    if x.size < min_len:
        x = np.pad(x, (0, min_len - x.size))

    win_len = 400   # 25 ms
    hop_len = 160   # 10 ms
    n_fft = 512
    window = np.hanning(win_len + 1)[:-1].astype(np.float32)  # periodic Hann

    # Frame signal
    n_frames = 1 + (len(x) - win_len) // hop_len
    idx = np.arange(win_len)[None, :] + hop_len * np.arange(n_frames)[:, None]
    frames = x[idx] * window[None, :]
    mag = np.abs(np.fft.rfft(frames, n=n_fft, axis=1)).astype(np.float32)

    mel_fb = _build_yamnet_mel_matrix(64, n_fft // 2 + 1, sr)
    mel = mag @ mel_fb
    log_mel = np.log(mel + 0.001).astype(np.float32)

    patch_frames = 96
    patch_hop = 48  # 0.48 s hop
    if log_mel.shape[0] < patch_frames:
        log_mel = np.pad(log_mel, ((0, patch_frames - log_mel.shape[0]), (0, 0)))

    patches = []
    for start in range(0, log_mel.shape[0] - patch_frames + 1, patch_hop):
        patches.append(log_mel[start : start + patch_frames])
    if not patches:
        patches.append(log_mel[:patch_frames])
    return np.stack(patches, axis=0).astype(np.float32)


class YAMNetTagger:
    """Runs jafet21/yamnetonnx (or compatible raw/mel YAMNet ONNX) on CPU via onnxruntime."""

    def __init__(self, model_path: str | Path, class_map_path: str | Path) -> None:
        self.model_path = Path(model_path)
        self.class_map_path = Path(class_map_path)
        if not self.model_path.exists():
            raise FileNotFoundError(f"YAMNet ONNX model not found: {self.model_path}")
        if not self.class_map_path.exists():
            raise FileNotFoundError(f"YAMNet class map not found: {self.class_map_path}")

        self.class_names: list[str] = []
        with open(self.class_map_path, "r", encoding="utf-8") as f:
            reader = csv.DictReader(f)
            for row in reader:
                self.class_names.append(row["display_name"])

        self.session = ort.InferenceSession(
            str(self.model_path),
            providers=["CPUExecutionProvider"],
        )
        self.input_meta = self.session.get_inputs()[0]
        self.input_name = self.input_meta.name
        self.input_shape = self.input_meta.shape
        self.output_names = [o.name for o in self.session.get_outputs()]

        # Determine whether this ONNX expects raw waveform or log-mel patches
        rank = len(self.input_shape)
        self.expects_waveform = rank == 1 or (rank == 2 and self.input_shape[-1] in (15600, "time", None))
        if rank >= 3:
            self.expects_waveform = False

    def tag(self, audio_16k: np.ndarray, sr: int = 16000, top_k: int = 8) -> tuple[list[dict], float]:
        t0 = time.perf_counter()
        x = np.asarray(audio_16k, dtype=np.float32).reshape(-1)
        if x.size == 0:
            return [], 0.0

        if self.expects_waveform:
            min_len = 15600
            if x.size < min_len:
                x = np.pad(x, (0, min_len - x.size))
            if len(self.input_shape) == 1:
                inp = x
            else:
                inp = x[None, :]
            outputs = self.session.run(self.output_names, {self.input_name: inp})
            scores = np.asarray(outputs[0], dtype=np.float32)
            if scores.ndim == 2:
                scores = np.mean(scores, axis=0)
            elif scores.ndim == 3:
                scores = np.mean(scores, axis=(0, 1))
        else:
            patches = compute_yamnet_log_mel_patches(x, sr)
            rank = len(self.input_shape)
            all_scores = []
            for p in patches:
                if rank == 4:
                    # Detect NCHW vs NHWC
                    if self.input_shape[1] == 1:
                        inp = p[None, None, :, :]
                    else:
                        inp = p[None, :, :, None]
                elif rank == 3:
                    inp = p[None, :, :]
                else:
                    inp = p
                out = self.session.run(self.output_names, {self.input_name: inp})
                sc = np.asarray(out[0], dtype=np.float32).reshape(-1, len(self.class_names))
                all_scores.append(np.mean(sc, axis=0))
            scores = np.mean(np.stack(all_scores, axis=0), axis=0)

        # Ensure probabilities are in [0, 1] if model outputs logits
        if scores.min() < -0.01 or scores.max() > 1.01:
            scores = 1.0 / (1.0 + np.exp(-np.clip(scores, -30.0, 30.0)))

        top_idx = np.argsort(scores)[::-1][:top_k]
        tags = [
            {
                "label": self.class_names[int(i)] if int(i) < len(self.class_names) else str(int(i)),
                "score": round(float(scores[int(i)]), 4),
            }
            for i in top_idx
        ]
        latency_ms = (time.perf_counter() - t0) * 1000.0
        return tags, latency_ms
