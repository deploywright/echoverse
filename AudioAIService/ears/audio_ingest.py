"""Unified 16kHz mono audio loading (soundfile / ffmpeg fallback) and live microphone streaming."""

from __future__ import annotations

import math
import queue
import shutil
import subprocess
import tempfile
import threading
from pathlib import Path
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly


def to_mono_16k(data: np.ndarray, sr: int, target_sr: int = 16000) -> np.ndarray:
    x = np.asarray(data, dtype=np.float32)
    if x.ndim == 2:
        x = np.mean(x, axis=1)
    if x.size == 0:
        return np.zeros(0, dtype=np.float32)
    if sr != target_sr:
        g = math.gcd(int(sr), int(target_sr))
        x = resample_poly(x, target_sr // g, sr // g).astype(np.float32)
    peak = float(np.max(np.abs(x)))
    if peak > 1.0:
        x = x / peak
    return np.ascontiguousarray(x, dtype=np.float32)


def load_audio_file(path: str | Path, target_sr: int = 16000) -> np.ndarray:
    """Load .wav/.ogg/.flac/.mp3 into contiguous mono float32 at target_sr."""
    p = Path(path)
    if not p.exists():
        raise FileNotFoundError(f"Audio file not found: {p}")

    try:
        data, sr = sf.read(str(p), dtype="float32", always_2d=False)
        return to_mono_16k(data, int(sr), target_sr)
    except Exception:
        ffmpeg = shutil.which("ffmpeg")
        if not ffmpeg:
            raise
        with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tmp:
            tmp_path = Path(tmp.name)
        try:
            subprocess.run(
                [ffmpeg, "-y", "-v", "error", "-i", str(p), "-ac", "1", "-ar", str(target_sr), "-sample_fmt", "s16", str(tmp_path)],
                check=True,
            )
            data, sr = sf.read(str(tmp_path), dtype="float32", always_2d=False)
            return to_mono_16k(data, int(sr), target_sr)
        finally:
            if tmp_path.exists():
                tmp_path.unlink(missing_ok=True)


def play_audio_async(audio_16k: np.ndarray, sr: int = 16000) -> None:
    """Non-blocking local playback for uploaded files / presets."""
    def _play() -> None:
        try:
            import sounddevice as sd
            sd.play(audio_16k, samplerate=sr, blocking=True)
        except Exception:
            pass

    threading.Thread(target=_play, daemon=True).start()


def list_input_devices() -> list[dict]:
    """Enumerate available microphone input devices safely via sounddevice."""
    try:
        import sounddevice as sd
        devices = sd.query_devices()
        default_in = sd.default.device[0] if sd.default.device else None
        out = []
        for idx, dev in enumerate(devices):
            if int(dev.get("max_input_channels", 0)) > 0:
                out.append({
                    "id": idx,
                    "name": str(dev.get("name", f"Input {idx}")),
                    "channels": int(dev.get("max_input_channels", 1)),
                    "default": idx == default_in,
                })
        return out
    except Exception:
        return []


class MicrophoneStream:
    """Captures mono 16kHz float32 frames via sounddevice into a bounded queue."""

    def __init__(self, sample_rate: int = 16000, frame_ms: int = 30, device: int | None = None) -> None:
        self.sample_rate = sample_rate
        self.blocksize = int(sample_rate * frame_ms / 1000)
        self.device = device
        self.frames: queue.Queue[np.ndarray] = queue.Queue(maxsize=200)
        self._stream = None
        self.running = False

    def start(self) -> None:
        if self.running:
            return
        import sounddevice as sd

        def callback(indata, _frames, _time, status) -> None:  # noqa: ANN001
            mono = np.asarray(indata[:, 0], dtype=np.float32).copy()
            try:
                self.frames.put_nowait(mono)
            except queue.Full:
                try:
                    self.frames.get_nowait()
                    self.frames.put_nowait(mono)
                except queue.Empty:
                    pass

        self._stream = sd.InputStream(
            samplerate=self.sample_rate,
            channels=1,
            dtype="float32",
            blocksize=self.blocksize,
            device=self.device,
            callback=callback,
        )
        self._stream.start()
        self.running = True

    def stop(self) -> None:
        self.running = False
        if self._stream is not None:
            try:
                self._stream.stop()
                self._stream.close()
            except Exception:
                pass
            self._stream = None
