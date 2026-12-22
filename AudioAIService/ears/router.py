"""Decision router enforcing WorldEngineHub allowlist, confidence, cooldowns, and valley mood."""

from __future__ import annotations

import time
from dataclasses import dataclass, field


from ears.nlu import SemanticNLU

@dataclass
class SoundDecision:
    type: str = "sound_event"
    source: str = "mic"
    track: str = "nonverbal"  # nonverbal | speech | silence | dsp
    label: str = "ignore"
    transcript: str = ""
    language: str = "en"
    emotion: str = "neutral"
    delivery: str = "normal"
    confidence: float = 0.0
    latency_ms: float = 0.0
    mood_score: int = 0
    mood_delta: int = 0
    element: str = "neutral"
    applied: bool = False
    reason: str = ""
    tone: dict = field(default_factory=dict)
    top_tags: list = field(default_factory=list)
    actions: list = field(default_factory=list)

    def to_dict(self) -> dict:
        return {
            "type": self.type,
            "source": self.source,
            "track": self.track,
            "label": self.label,
            "transcript": self.transcript,
            "language": self.language,
            "emotion": self.emotion,
            "delivery": self.delivery,
            "confidence": round(self.confidence, 3),
            "latency_ms": round(self.latency_ms, 1),
            "mood_score": self.mood_score,
            "mood_delta": self.mood_delta,
            "element": self.element,
            "applied": self.applied,
            "reason": self.reason,
            "tone": self.tone,
            "top_tags": self.top_tags,
            "actions": self.actions,
        }


class DecisionRouter:
    """Applies allowlist filtering, thresholds, cooldowns, and persistent mood (-100..+100)."""

    def __init__(self, config: dict) -> None:
        self.config = config
        routing = config.get("routing", {})
        self.allowlist = set(routing.get("allowlist", []))
        self.min_nonverbal_conf = float(routing.get("min_nonverbal_confidence", 0.30))
        self.min_intent_conf = float(routing.get("min_intent_confidence", 0.42))
        self.global_cooldown_sec = float(routing.get("global_event_cooldown_sec", 1.2))
        self.nonverbal_mappings = config.get("nonverbal_mappings", {})
        self.ignored_labels = set(l.lower() for l in config.get("ignored_yamnet_labels", []))
        self.speech_intents = config.get("speech_intents", {})

        self.mood_score = 0
        self.nlu = SemanticNLU(self.allowlist)
        self._last_global_time = -1e9
        self._last_key_time: dict[str, float] = {}

    def _filter_actions(self, actions: list[dict]) -> list[dict]:
        return [a for a in actions if a.get("CapabilityId") in self.allowlist]

    def _cooldown_ok(self, key: str, cooldown_sec: float, now: float) -> bool:
        if now - self._last_global_time < self.global_cooldown_sec and cooldown_sec > 0.0:
            return False
        prev = self._last_key_time.get(key, -1e9)
        return (now - prev) >= cooldown_sec

    def _mark_fired(self, key: str, now: float) -> None:
        self._last_global_time = now
        self._last_key_time[key] = now

    def _apply_mood(self, delta: int) -> int:
        self.mood_score = max(-100, min(100, self.mood_score + int(delta)))
        return self.mood_score

    def route_nonverbal(
        self,
        top_tags: list[dict],
        source: str,
        latency_ms: float,
        tone: dict | None = None,
        dsp_cue: tuple[str | None, float] = (None, 0.0),
        now: float | None = None,
    ) -> SoundDecision:
        now = time.monotonic() if now is None else now
        tone = tone or {}

        # Match YAMNet/PANNs ranked tags against configured event families
        best_key = None
        best_weighted = 0.0
        best_score = 0.0
        best_label = ""
        for tag in top_tags:
            label = str(tag.get("label", ""))
            score = float(tag.get("score", 0.0))
            if label.lower() in self.ignored_labels:
                continue
            for key, spec in self.nonverbal_mappings.items():
                targets = {t.lower() for t in spec.get("yamnet_labels", [])}
                if label.lower() in targets:
                    req = max(self.min_nonverbal_conf, float(spec.get("min_conf", 0.25)))
                    if score >= req:
                        # Prioritize dramatic acute cues (thunder, glass_break, clap, whistle) over generic ambient beds
                        priority = 1.35 if key in ("thunder", "glass_break", "clap", "whistle", "shout_anger", "laughter") else 1.0
                        weighted = score * priority
                        if weighted > best_weighted:
                            best_key = key
                            best_weighted = weighted
                            best_score = score
                            best_label = label

        # Allow fast DSP clap/whistle fallback if no strong AudioSet tag won
        if best_key is None and dsp_cue[0] in self.nonverbal_mappings and dsp_cue[1] >= 0.45:
            best_key = dsp_cue[0]
            best_score = float(dsp_cue[1])
            best_label = f"dsp:{dsp_cue[0]}"

        if best_key is None:
            top_name = top_tags[0]["label"] if top_tags else "unknown"
            top_conf = float(top_tags[0]["score"]) if top_tags else 0.0
            return SoundDecision(
                source=source,
                track="nonverbal",
                label=top_name,
                confidence=top_conf,
                latency_ms=latency_ms,
                mood_score=self.mood_score,
                element="neutral",
                applied=False,
                reason=f"Ignored non-actionable sound ({top_name})",
                tone=tone,
                top_tags=top_tags[:5],
            )

        spec = self.nonverbal_mappings[best_key]
        actions = self._filter_actions(spec.get("actions", []))
        cooldown = float(spec.get("cooldown_sec", 4.0))
        if not self._cooldown_ok(f"nv:{best_key}", cooldown, now):
            return SoundDecision(
                source=source,
                track="nonverbal",
                label=best_key,
                confidence=best_score,
                latency_ms=latency_ms,
                mood_score=self.mood_score,
                element=spec.get("element", "neutral"),
                applied=False,
                reason=f"Cooldown active for '{best_key}'",
                tone=tone,
                top_tags=top_tags[:5],
                actions=[],
            )

        delta = int(spec.get("mood_delta", 0))
        self._apply_mood(delta)
        self._mark_fired(f"nv:{best_key}", now)
        return SoundDecision(
            source=source,
            track="nonverbal",
            label=best_key,
            confidence=best_score,
            latency_ms=latency_ms,
            mood_score=self.mood_score,
            mood_delta=delta,
            element=spec.get("element", "neutral"),
            applied=bool(actions),
            reason=f"{spec.get('reason', best_key)} (matched '{best_label}')",
            tone=tone,
            top_tags=top_tags[:5],
            actions=actions,
        )

    def route_speech(
        self,
        transcript: str,
        intent_key: str,
        confidence: float,
        source: str,
        latency_ms: float,
        tone: dict | None = None,
        top_tags: list[dict] | None = None,
        now: float | None = None,
        language: str | None = None,
    ) -> SoundDecision:
        now = time.monotonic() if now is None else now
        tone = tone or {}
        top_tags = top_tags or []

        nlu_res = self.nlu.parse(transcript, tone=tone)
        lang = language or nlu_res.language
        # Explicit negation guard MUST stop MiniLM fallback from firing negated commands!
        if nlu_res.negated:
            return SoundDecision(
                source=source, track="speech", label="negated_command", transcript=transcript,
                language=lang, emotion=nlu_res.emotion, delivery=nlu_res.delivery,
                confidence=0.95, latency_ms=latency_ms, mood_score=self.mood_score,
                applied=False, reason=nlu_res.reason,
                tone=tone, top_tags=top_tags[:5],
            )
        # Multi-command, Persian, indirect phrasing, or context follow-up overrides single-intent fallback
        if nlu_res.intents == ["ignore_joke"]:
            self._apply_mood(nlu_res.mood_delta)
            return SoundDecision(
                source=source, track="speech", label="ignore_joke", transcript=transcript,
                language=lang, emotion=nlu_res.emotion, delivery=nlu_res.delivery,
                confidence=0.92, latency_ms=latency_ms, mood_score=self.mood_score,
                mood_delta=nlu_res.mood_delta, applied=False, reason=nlu_res.reason,
                tone=tone, top_tags=top_tags[:5],
            )

        low_conf_same_intent = (intent_key in self.speech_intents and intent_key != "ignore_chatter" and confidence < self.min_intent_conf)
        if nlu_res.actions and not low_conf_same_intent and (nlu_res.is_followup or len(nlu_res.intents) > 1 or lang == "fa" or intent_key == "ignore_chatter"):
            primary = nlu_res.intents[0]
            if not self._cooldown_ok(f"sp:{primary}", 2.0, now):
                return SoundDecision(
                    source=source, track="speech", label=primary, transcript=transcript,
                    language=lang, emotion=nlu_res.emotion, delivery=nlu_res.delivery,
                    confidence=0.88, latency_ms=latency_ms, mood_score=self.mood_score,
                    applied=False, reason=f"Cooldown active for '{primary}'",
                    tone=tone, top_tags=top_tags[:5],
                )
            self._apply_mood(nlu_res.mood_delta)
            self._mark_fired(f"sp:{primary}", now)
            return SoundDecision(
                source=source, track="speech", label=primary, transcript=transcript,
                language=lang, emotion=nlu_res.emotion, delivery=nlu_res.delivery,
                confidence=0.88, latency_ms=latency_ms, mood_score=self.mood_score,
                mood_delta=nlu_res.mood_delta, element=primary,
                applied=True, reason=nlu_res.reason,
                tone=tone, top_tags=top_tags[:5], actions=nlu_res.actions,
            )

        if not transcript.strip() or intent_key == "ignore_chatter" or intent_key not in self.speech_intents:
            return SoundDecision(
                source=source,
                track="speech",
                label="ignore_chatter",
                transcript=transcript,
                language=lang,
                emotion=nlu_res.emotion,
                delivery=nlu_res.delivery,
                confidence=confidence,
                latency_ms=latency_ms,
                mood_score=self.mood_score,
                element="neutral",
                applied=False,
                reason="Ignored ambient speech / unrelated chatter",
                tone=tone,
                top_tags=top_tags[:5],
            )

        if confidence < self.min_intent_conf:
            return SoundDecision(
                source=source,
                track="speech",
                label=intent_key,
                transcript=transcript,
                confidence=confidence,
                latency_ms=latency_ms,
                mood_score=self.mood_score,
                element="neutral",
                applied=False,
                reason=f"Below confidence threshold ({confidence:.2f} < {self.min_intent_conf:.2f})",
                tone=tone,
                top_tags=top_tags[:5],
            )

        spec = self.speech_intents[intent_key]
        actions = self._filter_actions(spec.get("actions", []))
        cooldown = float(spec.get("cooldown_sec", 3.0))
        if not self._cooldown_ok(f"sp:{intent_key}", cooldown, now):
            return SoundDecision(
                source=source,
                track="speech",
                label=intent_key,
                transcript=transcript,
                confidence=confidence,
                latency_ms=latency_ms,
                mood_score=self.mood_score,
                element=spec.get("element", "neutral"),
                applied=False,
                reason=f"Cooldown active for '{intent_key}'",
                tone=tone,
                top_tags=top_tags[:5],
            )

        delta = int(spec.get("mood_delta", 0))
        if tone.get("loudness") == "shout":
            delta -= 6
        self._apply_mood(delta)
        self._mark_fired(f"sp:{intent_key}", now)
        return SoundDecision(
            source=source,
            track="speech",
            label=intent_key,
            transcript=transcript,
            confidence=confidence,
            latency_ms=latency_ms,
            mood_score=self.mood_score,
            mood_delta=delta,
            element=spec.get("element", "neutral"),
            applied=bool(actions),
            reason=f"Speech intent '{intent_key}' -> {len(actions)} action(s)",
            tone=tone,
            top_tags=top_tags[:5],
            actions=actions,
        )

    def route_long_silence(self, source: str = "mic", now: float | None = None) -> SoundDecision:
        now = time.monotonic() if now is None else now
        self._apply_mood(4)
        self._mark_fired("silence", now)
        actions = self._filter_actions([
            {"CapabilityId": "weather.set_fog", "Value": 0.30},
            {"CapabilityId": "weather.set_wind", "Value": 0.14},
        ])
        return SoundDecision(
            source=source,
            track="silence",
            label="long_silence",
            confidence=1.0,
            mood_score=self.mood_score,
            mood_delta=4,
            element="fog",
            applied=bool(actions),
            reason="Extended silence — calming wind and drifting light mist",
            actions=actions,
        )
