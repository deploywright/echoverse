"""Decision router enforcing WorldEngineHub allowlist, confidence, cooldowns, and valley mood."""

from __future__ import annotations

import json
import time
import urllib.request
from dataclasses import dataclass, field
from typing import Callable

from ears.nlu import SemanticNLU


@dataclass
class VoiceContext:
    """Spatial & focus context sent from Unity for smart Echo-vs-NPC voice routing."""
    focused_npc_id: str | None = None
    focused_npc_name: str | None = None
    focused_npc_distance: float | None = None
    facing_dot: float | None = None
    active_conversation_npc_id: str | None = None
    locked_npc_id: str | None = None
    weather: str = "Clear"
    updated_at: float = 0.0

    def is_fresh(self, now: float, max_age_sec: float = 30.0) -> bool:
        if self.updated_at <= 0.0:
            return True
        return (now - self.updated_at) <= max_age_sec

    def effective_target_npc(
        self,
        now: float,
        max_age_sec: float = 30.0,
        max_distance_m: float = 7.0,
        min_facing_dot: float = 0.40,
    ) -> str | None:
        if not self.is_fresh(now, max_age_sec=max_age_sec):
            return None
        if self.locked_npc_id:
            return self.locked_npc_id
        if self.active_conversation_npc_id:
            return self.active_conversation_npc_id
        if self.focused_npc_id:
            dist_ok = self.focused_npc_distance is None or self.focused_npc_distance <= max_distance_m
            dot_ok = self.facing_dot is None or self.facing_dot >= min_facing_dot
            if dist_ok and dot_ok:
                return self.focused_npc_id
        return None

    def to_dict(self) -> dict:
        return {
            "focused_npc_id": self.focused_npc_id,
            "focused_npc_name": self.focused_npc_name,
            "focused_npc_distance": self.focused_npc_distance,
            "facing_dot": self.facing_dot,
            "active_conversation_npc_id": self.active_conversation_npc_id,
            "locked_npc_id": self.locked_npc_id,
            "weather": self.weather,
            "updated_at": round(self.updated_at, 3),
        }


@dataclass
class SoundDecision:
    type: str = "sound_event"
    source: str = "mic"
    track: str = "nonverbal"  # nonverbal | speech | silence | dsp
    route: str = "world"  # world | npc | ignore
    target_npc_id: str | None = None
    route_reason: str = ""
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
            "route": self.route,
            "target_npc_id": self.target_npc_id,
            "route_reason": self.route_reason,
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
    """Applies allowlist filtering, thresholds, cooldowns, voice context routing, and persistent mood (-100..+100)."""

    def __init__(self, config: dict, route_classifier: Callable[[dict], dict] | None = None) -> None:
        self.config = config
        routing = config.get("routing", {})
        self.allowlist = set(routing.get("allowlist", []))
        self.min_nonverbal_conf = float(routing.get("min_nonverbal_confidence", 0.30))
        self.min_intent_conf = float(routing.get("min_intent_confidence", 0.42))
        self.global_cooldown_sec = float(routing.get("global_event_cooldown_sec", 1.2))
        self.npc_service_url = str(routing.get("npc_service_url", "http://127.0.0.1:8766")).rstrip("/")
        self.tier2_timeout_sec = float(routing.get("tier2_timeout_sec", 1.5))
        self.npc_max_distance_m = float(routing.get("npc_max_distance_m", 7.0))
        self.npc_min_facing_dot = float(routing.get("npc_min_facing_dot", 0.40))
        self.nonverbal_mappings = config.get("nonverbal_mappings", {})
        self.ignored_labels = set(l.lower() for l in config.get("ignored_yamnet_labels", []))
        self.speech_intents = config.get("speech_intents", {})

        self.mood_score = 0
        self.nlu = SemanticNLU(self.allowlist)
        self.voice_context = VoiceContext()
        self.route_classifier = route_classifier
        self._last_global_time = -1e9
        self._last_key_time: dict[str, float] = {}

    def set_voice_context(self, ctx: VoiceContext | dict, now: float | None = None) -> dict:
        ts = time.monotonic() if now is None else now
        if isinstance(ctx, VoiceContext):
            self.voice_context = VoiceContext(
                focused_npc_id=ctx.focused_npc_id,
                focused_npc_name=ctx.focused_npc_name,
                focused_npc_distance=ctx.focused_npc_distance,
                facing_dot=ctx.facing_dot,
                active_conversation_npc_id=ctx.active_conversation_npc_id,
                locked_npc_id=ctx.locked_npc_id,
                weather=ctx.weather or "Clear",
                updated_at=ts if ctx.updated_at <= 0.0 else ctx.updated_at,
            )
        else:
            self.voice_context = VoiceContext(
                focused_npc_id=ctx.get("focused_npc_id"),
                focused_npc_name=ctx.get("focused_npc_name"),
                focused_npc_distance=ctx.get("focused_npc_distance"),
                facing_dot=ctx.get("facing_dot"),
                active_conversation_npc_id=ctx.get("active_conversation_npc_id"),
                locked_npc_id=ctx.get("locked_npc_id"),
                weather=str(ctx.get("weather") or "Clear"),
                updated_at=ts,
            )
        return self.voice_context.to_dict()

    def get_voice_context(self) -> dict:
        return self.voice_context.to_dict()

    def _classify_tier2(self, transcript: str, ctx: VoiceContext) -> tuple[str, float, str]:
        payload = {
            "transcript": transcript,
            "focused_npc_id": ctx.focused_npc_id,
            "focused_npc_name": ctx.focused_npc_name,
            "focused_npc_distance": ctx.focused_npc_distance,
            "facing_dot": ctx.facing_dot,
            "active_conversation_npc_id": ctx.active_conversation_npc_id,
            "locked_npc_id": ctx.locked_npc_id,
            "weather": ctx.weather,
        }
        try:
            if self.route_classifier is not None:
                data = self.route_classifier(payload)
            else:
                req = urllib.request.Request(
                    f"{self.npc_service_url}/route/classify",
                    data=json.dumps(payload).encode("utf-8"),
                    headers={"Content-Type": "application/json"},
                )
                opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
                with opener.open(req, timeout=self.tier2_timeout_sec) as resp:
                    data = json.loads(resp.read().decode("utf-8"))
            route = "npc" if data.get("route") == "npc" else "world"
            conf = float(data.get("confidence", 0.75))
            reason = str(data.get("reason", "LLM tie-breaker"))[:90]
            return route, conf, reason
        except Exception:
            if ctx.active_conversation_npc_id or (
                ctx.focused_npc_distance is not None
                and ctx.focused_npc_distance <= 5.0
                and (ctx.facing_dot is None or ctx.facing_dot >= 0.55)
            ):
                return "npc", 0.60, "offline fallback favored close/active NPC"
            return "world", 0.60, "offline fallback favored world"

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
                route="ignore",
                target_npc_id=None,
                route_reason="Ignored non-actionable sound",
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
                route="ignore",
                target_npc_id=None,
                route_reason="Cooldown active for nonverbal cue",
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
            route="world" if actions else "ignore",
            target_npc_id=None,
            route_reason="Tier 1: nonverbal audio always routes to Echo/world",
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
        voice_context: VoiceContext | None = None,
    ) -> SoundDecision:
        now = time.monotonic() if now is None else now
        tone = tone or {}
        top_tags = top_tags or []
        ctx = voice_context if voice_context is not None else self.voice_context
        fresh = ctx.is_fresh(now)
        target_npc = ctx.effective_target_npc(
            now,
            max_distance_m=self.npc_max_distance_m,
            min_facing_dot=self.npc_min_facing_dot,
        )

        # Rule 1 (Manual [T] Lock): routes all spoken utterances straight to the locked NPC.
        if fresh and ctx.locked_npc_id and transcript.strip():
            nlu_quick = self.nlu.parse(transcript, tone=tone, conversational_guard=True)
            return SoundDecision(
                source=source,
                track="speech",
                route="npc",
                target_npc_id=ctx.locked_npc_id,
                route_reason="Tier 1: manual NPC focus lock active",
                label="npc_dialogue",
                transcript=transcript,
                language=language or nlu_quick.language,
                emotion=nlu_quick.emotion,
                delivery=nlu_quick.delivery,
                confidence=1.0,
                latency_ms=latency_ms,
                mood_score=self.mood_score,
                element="dialogue",
                applied=True,
                reason=f"Locked speech routed to NPC '{ctx.locked_npc_id}'",
                tone=tone,
                top_tags=top_tags[:5],
                actions=[],
            )

        nlu_res = self.nlu.parse(transcript, tone=tone, conversational_guard=True)
        lang = language or nlu_res.language
        # Explicit negation guard MUST stop MiniLM fallback from firing negated commands!
        if nlu_res.negated:
            return SoundDecision(
                source=source, track="speech", route="ignore", target_npc_id=None,
                route_reason="Negated world command",
                label="negated_command", transcript=transcript,
                language=lang, emotion=nlu_res.emotion, delivery=nlu_res.delivery,
                confidence=0.95, latency_ms=latency_ms, mood_score=self.mood_score,
                applied=False, reason=nlu_res.reason,
                tone=tone, top_tags=top_tags[:5],
            )
        # Multi-command, Persian, indirect phrasing, or context follow-up overrides single-intent fallback
        if nlu_res.intents == ["ignore_joke"]:
            self._apply_mood(nlu_res.mood_delta)
            return SoundDecision(
                source=source, track="speech", route="ignore", target_npc_id=None,
                route_reason="Joke guard ignored destructive command",
                label="ignore_joke", transcript=transcript,
                language=lang, emotion=nlu_res.emotion, delivery=nlu_res.delivery,
                confidence=0.92, latency_ms=latency_ms, mood_score=self.mood_score,
                mood_delta=nlu_res.mood_delta, applied=False, reason=nlu_res.reason,
                tone=tone, top_tags=top_tags[:5],
            )

        # Rule 3 (Conversational Speech / Question): never trigger world effects!
        if nlu_res.conversational:
            if target_npc:
                return SoundDecision(
                    source=source,
                    track="speech",
                    route="npc",
                    target_npc_id=target_npc,
                    route_reason="Tier 1: conversational speech aimed at nearby/active NPC",
                    label="npc_dialogue",
                    transcript=transcript,
                    language=lang,
                    emotion=nlu_res.emotion,
                    delivery=nlu_res.delivery,
                    confidence=0.95,
                    latency_ms=latency_ms,
                    mood_score=self.mood_score,
                    element="dialogue",
                    applied=True,
                    reason=f"Conversational speech routed to NPC '{target_npc}'",
                    tone=tone,
                    top_tags=top_tags[:5],
                    actions=[],
                )
            return SoundDecision(
                source=source,
                track="speech",
                route="ignore",
                target_npc_id=None,
                route_reason="Tier 1: conversational speech with no NPC in range",
                label="ignore_chatter",
                transcript=transcript,
                language=lang,
                emotion=nlu_res.emotion,
                delivery=nlu_res.delivery,
                confidence=0.90,
                latency_ms=latency_ms,
                mood_score=self.mood_score,
                element="neutral",
                applied=False,
                reason=nlu_res.reason,
                tone=tone,
                top_tags=top_tags[:5],
                actions=[],
            )

        # Rule 2 vs Rule 4: clear imperative world command wins immediately; ambiguous remark near NPC uses Tier 2 LLM tie-breaker.
        world_route_reason = "Tier 1: clear imperative world command" if nlu_res.clear_command else "Tier 1: matched world intent"
        has_world_candidate = bool(nlu_res.actions) or (
            intent_key in self.speech_intents and intent_key != "ignore_chatter" and confidence >= self.min_intent_conf
        )
        if target_npc and not nlu_res.clear_command and (nlu_res.ambiguous or has_world_candidate):
            t2_route, t2_conf, t2_reason = self._classify_tier2(transcript, ctx)
            if t2_route == "npc":
                return SoundDecision(
                    source=source,
                    track="speech",
                    route="npc",
                    target_npc_id=target_npc,
                    route_reason=f"Tier 2: {t2_reason}",
                    label="npc_dialogue",
                    transcript=transcript,
                    language=lang,
                    emotion=nlu_res.emotion,
                    delivery=nlu_res.delivery,
                    confidence=t2_conf,
                    latency_ms=latency_ms,
                    mood_score=self.mood_score,
                    element="dialogue",
                    applied=True,
                    reason=f"Tier 2 routed utterance to NPC '{target_npc}' ({t2_reason})",
                    tone=tone,
                    top_tags=top_tags[:5],
                    actions=[],
                )
            world_route_reason = f"Tier 2: {t2_reason}"

        low_conf_same_intent = (intent_key in self.speech_intents and intent_key != "ignore_chatter" and confidence < self.min_intent_conf)
        if nlu_res.actions and not low_conf_same_intent and (nlu_res.is_followup or len(nlu_res.intents) > 1 or lang == "fa" or intent_key == "ignore_chatter"):
            primary = nlu_res.intents[0]
            if not self._cooldown_ok(f"sp:{primary}", 2.0, now):
                return SoundDecision(
                    source=source, track="speech", route="ignore", target_npc_id=None,
                    route_reason=f"Cooldown active for '{primary}'",
                    label=primary, transcript=transcript,
                    language=lang, emotion=nlu_res.emotion, delivery=nlu_res.delivery,
                    confidence=0.88, latency_ms=latency_ms, mood_score=self.mood_score,
                    applied=False, reason=f"Cooldown active for '{primary}'",
                    tone=tone, top_tags=top_tags[:5],
                )
            self._apply_mood(nlu_res.mood_delta)
            self._mark_fired(f"sp:{primary}", now)
            return SoundDecision(
                source=source, track="speech", route="world", target_npc_id=None,
                route_reason=world_route_reason,
                label=primary, transcript=transcript,
                language=lang, emotion=nlu_res.emotion, delivery=nlu_res.delivery,
                confidence=0.88, latency_ms=latency_ms, mood_score=self.mood_score,
                mood_delta=nlu_res.mood_delta, element=primary,
                applied=True, reason=nlu_res.reason,
                tone=tone, top_tags=top_tags[:5], actions=nlu_res.actions,
            )

        # Rule 5: non-world speech while facing/in-chat with an NPC routes straight to that NPC.
        if not transcript.strip() or intent_key == "ignore_chatter" or intent_key not in self.speech_intents:
            if target_npc and transcript.strip():
                return SoundDecision(
                    source=source,
                    track="speech",
                    route="npc",
                    target_npc_id=target_npc,
                    route_reason="Tier 1: spoken utterance directed at nearby/active NPC",
                    label="npc_dialogue",
                    transcript=transcript,
                    language=lang,
                    emotion=nlu_res.emotion,
                    delivery=nlu_res.delivery,
                    confidence=0.85,
                    latency_ms=latency_ms,
                    mood_score=self.mood_score,
                    element="dialogue",
                    applied=True,
                    reason=f"Speech routed to nearby NPC '{target_npc}'",
                    tone=tone,
                    top_tags=top_tags[:5],
                    actions=[],
                )
            return SoundDecision(
                source=source,
                track="speech",
                route="ignore",
                target_npc_id=None,
                route_reason="No NPC in range and no world command matched",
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
            if target_npc and transcript.strip():
                return SoundDecision(
                    source=source,
                    track="speech",
                    route="npc",
                    target_npc_id=target_npc,
                    route_reason="Tier 1: low-confidence world intent near NPC routed as dialogue",
                    label="npc_dialogue",
                    transcript=transcript,
                    language=lang,
                    emotion=nlu_res.emotion,
                    delivery=nlu_res.delivery,
                    confidence=0.75,
                    latency_ms=latency_ms,
                    mood_score=self.mood_score,
                    element="dialogue",
                    applied=True,
                    reason=f"Ambiguous utterance routed to nearby NPC '{target_npc}'",
                    tone=tone,
                    top_tags=top_tags[:5],
                    actions=[],
                )
            return SoundDecision(
                source=source,
                track="speech",
                route="ignore",
                target_npc_id=None,
                route_reason="Below world intent confidence threshold",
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
                route="ignore",
                target_npc_id=None,
                route_reason=f"Cooldown active for '{intent_key}'",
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
            route="world" if actions else "ignore",
            target_npc_id=None,
            route_reason=world_route_reason if actions else "Intent produced no allowlisted actions",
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
