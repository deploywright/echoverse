"""Fast CPU-only audio DSP features, 4-band meter, VAD, and heuristic event cues."""

from __future__ import annotations

from dataclasses import dataclass
import numpy as np


@dataclass
class AudioLevel:
    rms: float
    peak: float
    bass: float
    mid: float
    high: float
    air: float
    is_speech_like: bool
    dominant_hz: float

    def to_dict(self, source: str = "mic") -> dict:
        return {
            "type": "audio_level",
            "source": source,
            "rms": round(self.rms, 4),
            "peak": round(self.peak, 4),
            "bass": round(self.bass, 4),
            "mid": round(self.mid, 4),
            "high": round(self.high, 4),
            "air": round(self.air, 4),
            "dominant_hz": round(self.dominant_hz, 1),
        }


def compute_level(frame: np.ndarray, sr: int = 16000) -> AudioLevel:
    """Compute RMS, peak, 4 spectral bands, and dominant frequency in <1ms."""
    if frame.size == 0:
        return AudioLevel(0.0, 0.0, 0.0, 0.0, 0.0, 0.0, False, 0.0)

    x = np.asarray(frame, dtype=np.float32).reshape(-1)
    x = x - np.mean(x)
    rms = float(np.sqrt(np.mean(x * x)))
    peak = float(np.max(np.abs(x)))

    win = np.hanning(len(x)).astype(np.float32)
    spec = np.abs(np.fft.rfft(x * win))
    freqs = np.fft.rfftfreq(len(x), d=1.0 / sr)
    total = float(np.sum(spec) + 1e-8)

    def band(lo: float, hi: float, gain: float) -> float:
        mask = (freqs >= lo) & (freqs < hi)
        if not np.any(mask):
            return 0.0
        # Normalized RMS energy inside the band so both pure tones and broadband sounds read cleanly
        val = float(np.sqrt(np.mean(spec[mask] ** 2))) / (len(x) * 0.05 + 1e-8) * gain
        return float(np.clip(val, 0.0, 1.0))

    bass = band(40.0, 220.0, 1.4)
    mid = band(220.0, 1400.0, 2.2)
    high = band(1400.0, 4000.0, 3.0)
    air = band(4000.0, 7800.0, 4.0)

    voice_ratio = float(np.sum(spec[(freqs >= 120.0) & (freqs <= 3400.0)])) / total
    dom_idx = int(np.argmax(spec[1:])) + 1 if len(spec) > 1 else 0
    dom_hz = float(freqs[dom_idx]) if dom_idx < len(freqs) else 0.0

    return AudioLevel(
        rms=float(np.clip(rms * 3.0, 0.0, 1.0)),
        peak=float(np.clip(peak, 0.0, 1.0)),
        bass=bass,
        mid=mid,
        high=high,
        air=air,
        is_speech_like=voice_ratio > 0.55 and rms > 0.012,
        dominant_hz=dom_hz,
    )


def estimate_tone(segment: np.ndarray, sr: int = 16000) -> dict:
    """Estimate simple loudness category and pitch brightness from a speech segment."""
    if segment.size == 0:
        return {"loudness": "silent", "rms": 0.0, "peak": 0.0, "duration_sec": 0.0, "brightness": 0.0}
    x = np.asarray(segment, dtype=np.float32).reshape(-1)
    rms = float(np.sqrt(np.mean(x * x)))
    peak = float(np.max(np.abs(x)))
    dur = float(len(x) / sr)

    if rms < 0.012:
        loud = "silent"
    elif rms < 0.045:
        loud = "whisper"
    elif rms < 0.14:
        loud = "normal"
    elif rms < 0.28:
        loud = "loud"
    else:
        loud = "shout"

    spec = np.abs(np.fft.rfft(x[: min(len(x), sr * 2)]))
    freqs = np.fft.rfftfreq(min(len(x), sr * 2), d=1.0 / sr)
    centroid = float(np.sum(freqs * spec) / (np.sum(spec) + 1e-8))
    brightness = float(np.clip(centroid / 4000.0, 0.0, 1.0))

    return {
        "loudness": loud,
        "rms": round(rms, 4),
        "peak": round(peak, 4),
        "duration_sec": round(dur, 2),
        "brightness": round(brightness, 3),
    }


def detect_fast_cue(segment: np.ndarray, sr: int = 16000) -> tuple[str | None, float]:
    """Ultra-fast (<2ms) heuristic DSP detector for clap and whistle cues."""
    if segment.size < int(0.08 * sr):
        return None, 0.0
    x = np.asarray(segment, dtype=np.float32).reshape(-1)
    peak = float(np.max(np.abs(x)))
    rms = float(np.sqrt(np.mean(x * x)) + 1e-8)
    crest = peak / rms

    # Sharp broadband impulse (clap / slap)
    active_samples = np.sum(np.abs(x) > peak * 0.2)
    active_ms = (active_samples / sr) * 1000.0
    if peak > 0.28 and crest > 6.0 and active_ms < 65.0:
        conf = float(np.clip((crest - 5.0) / 8.0, 0.35, 0.92))
        return "clap", conf

    # Pure narrowband whistle tone (1000..3300 Hz)
    spec = np.abs(np.fft.rfft(x * np.hanning(len(x))))
    freqs = np.fft.rfftfreq(len(x), d=1.0 / sr)
    band = (freqs >= 950.0) & (freqs <= 3400.0)
    if np.any(band):
        band_spec = spec[band]
        total_energy = float(np.sum(spec * spec) + 1e-8)
        top_idx = int(np.argmax(band_spec))
        lo = max(0, top_idx - 6)
        hi = min(len(band_spec), top_idx + 7)
        narrow_energy = float(np.sum(band_spec[lo:hi] ** 2))
        purity = narrow_energy / total_energy
        if purity > 0.72 and rms > 0.025 and (len(x) / sr) >= 0.20:
            return "whistle", float(np.clip(purity, 0.4, 0.95))

    return None, 0.0


class EnergyVAD:
    """Streaming energy-based Voice/Sound Activity Detector with pre-roll buffer."""

    def __init__(
        self,
        sample_rate: int = 16000,
        frame_ms: int = 30,
        rms_threshold: float = 0.018,
        min_speech_ms: int = 240,
        silence_hangover_ms: int = 550,
        max_utterance_sec: float = 8.0,
        long_silence_sec: float = 20.0,
    ) -> None:
        self.sr = sample_rate
        self.frame_samples = int(sample_rate * frame_ms / 1000)
        self.rms_threshold = rms_threshold
        self.min_frames = max(1, min_speech_ms // frame_ms)
        self.hangover_frames = max(1, silence_hangover_ms // frame_ms)
        self.max_frames = max(10, int((max_utterance_sec * 1000) / frame_ms))
        self.long_silence_frames = max(10, int((long_silence_sec * 1000) / frame_ms))

        self._preroll: list[np.ndarray] = []
        self._active: list[np.ndarray] = []
        self._in_segment = False
        self._silence_count = 0
        self._idle_silence_count = 0
        self._long_silence_fired = False
        self.game_audio_level = 0.0
        self.echo_guard_margin = 0.14

    def discard_pending(self) -> None:
        self._preroll.clear()
        self._active.clear()
        self._in_segment = self._long_silence_fired = False
        self._silence_count = self._idle_silence_count = 0

    def effective_threshold(self) -> float:
        return self.rms_threshold + self.game_audio_level * self.echo_guard_margin

    def push_frame(self, frame: np.ndarray) -> tuple[str | None, np.ndarray | None]:
        """Push one mono float32 frame.

        Returns:
            ("segment", audio_ndarray) when an active sound/utterance completes.
            ("long_silence", None) once after prolonged silence.
            (None, None) otherwise.
        """
        x = np.asarray(frame, dtype=np.float32).reshape(-1)
        rms = float(np.sqrt(np.mean(x * x))) if x.size else 0.0
        active = rms >= self.effective_threshold()

        if not self._in_segment:
            self._preroll.append(x)
            if len(self._preroll) > 8:  # ~240ms pre-roll
                self._preroll.pop(0)
            if active:
                self._in_segment = True
                self._silence_count = 0
                self._idle_silence_count = 0
                self._long_silence_fired = False
                self._active = list(self._preroll)
                self._preroll.clear()
            else:
                self._idle_silence_count += 1
                if not self._long_silence_fired and self._idle_silence_count >= self.long_silence_frames:
                    self._long_silence_fired = True
                    return "long_silence", None
            return None, None

        self._active.append(x)
        if active:
            self._silence_count = 0
        else:
            self._silence_count += 1

        if self._silence_count >= self.hangover_frames or len(self._active) >= self.max_frames:
            seg = np.concatenate(self._active) if self._active else np.zeros(0, dtype=np.float32)
            frame_count = len(self._active)
            self._active.clear()
            self._in_segment = False
            self._silence_count = 0
            if frame_count >= self.min_frames:
                return "segment", seg
        return None, None
