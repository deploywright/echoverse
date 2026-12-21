"""Pluggable async LLM client supporting Ollama (native JSON Schema + parallel slots) and llama-server."""

from __future__ import annotations

import json
import time
import httpx

from engine.schemas import NPC_TURN_JSON_SCHEMA, NPCTurnDecision, build_intention_schema


class CircuitBreaker:
    """Prevents stalling Unity / callers when the local LLM server is down or overloaded."""

    def __init__(self, failure_threshold: int = 3, reset_sec: float = 20.0) -> None:
        self.failure_threshold = int(failure_threshold)
        self.reset_sec = float(reset_sec)
        self.failures = 0
        self.opened_at = -1e9

    def allow(self, now: float | None = None) -> bool:
        now = time.monotonic() if now is None else now
        if self.failures < self.failure_threshold:
            return True
        if now - self.opened_at >= self.reset_sec:
            return True  # half-open probe
        return False

    def record_success(self) -> None:
        self.failures = 0

    def record_failure(self, now: float | None = None) -> None:
        now = time.monotonic() if now is None else now
        self.failures += 1
        if self.failures >= self.failure_threshold:
            self.opened_at = now

    @property
    def is_open(self) -> bool:
        return not self.allow()


class LLMClient:
    """Async pooled HTTP client for Ollama or OpenAI-compatible llama-server."""

    def __init__(self, llm_cfg: dict) -> None:
        self.provider = str(llm_cfg.get("provider", "ollama")).lower()
        self.base_url = str(llm_cfg.get("base_url", "http://127.0.0.1:11434")).rstrip("/")
        self.model = str(llm_cfg.get("model", "qwen3:4b-instruct"))
        self.fast_model = str(llm_cfg.get("fast_model", "") or self.model)
        self.timeout_sec = float(llm_cfg.get("timeout_sec", 25.0))
        self.temperature = float(llm_cfg.get("temperature", 0.65))
        self.max_tokens = int(llm_cfg.get("max_tokens", 180))
        self.num_ctx = int(llm_cfg.get("num_ctx", 2048))
        self.keep_alive = str(llm_cfg.get("keep_alive", "15m"))
        self.max_parallel = int(llm_cfg.get("max_parallel_slots", 3))

        self.breaker = CircuitBreaker(
            failure_threshold=int(llm_cfg.get("circuit_breaker_failures", 3)),
            reset_sec=float(llm_cfg.get("circuit_breaker_reset_sec", 20.0)),
        )
        limits = httpx.Limits(max_connections=max(6, self.max_parallel * 2), max_keepalive_connections=max(4, self.max_parallel))
        self._client = httpx.AsyncClient(timeout=self.timeout_sec, limits=limits, trust_env=False)
        self.total_requests = 0
        self.total_errors = 0
        self.recent_latencies_ms: list[float] = []

    async def aclose(self) -> None:
        await self._client.aclose()

    def set_model(self, model_name: str, fast_model: str | None = None) -> None:
        self.model = model_name
        if fast_model is not None:
            self.fast_model = fast_model or model_name

    def metrics(self) -> dict:
        avg_ms = sum(self.recent_latencies_ms) / len(self.recent_latencies_ms) if self.recent_latencies_ms else 0.0
        return {
            "provider": self.provider,
            "model": self.model,
            "fast_model": self.fast_model,
            "total_requests": self.total_requests,
            "total_errors": self.total_errors,
            "avg_latency_ms": round(avg_ms, 1),
            "breaker_open": self.breaker.is_open,
        }

    async def health(self) -> dict:
        try:
            url = f"{self.base_url}/api/tags" if self.provider == "ollama" else f"{self.base_url}/health"
            r = await self._client.get(url, timeout=3.0)
            ok = r.status_code == 200
            models = []
            if ok and self.provider == "ollama":
                models = [m.get("name", "") for m in r.json().get("models", [])]
            return {
                "reachable": ok,
                "provider": self.provider,
                "model": self.model,
                "fast_model": self.fast_model,
                "available_models": models,
                "breaker_open": self.breaker.is_open,
            }
        except Exception as ex:
            return {"reachable": False, "provider": self.provider, "model": self.model, "error": str(ex), "breaker_open": self.breaker.is_open}

    async def generate_turn(self, messages: list[dict], choices=None, use_fast_model: bool = False) -> tuple[NPCTurnDecision, float]:
        schema = build_intention_schema(choices) if choices else NPC_TURN_JSON_SCHEMA
        if not self.breaker.allow():
            raise RuntimeError("Circuit breaker open: LLM backend temporarily unavailable")

        chosen_model = self.fast_model if (use_fast_model and self.fast_model) else self.model
        t0 = time.perf_counter()
        self.total_requests += 1
        try:
            if self.provider == "ollama":
                payload = {
                    "model": chosen_model,
                    "messages": messages,
                    "stream": False,
                    "keep_alive": self.keep_alive,
                    "format": schema,
                    "options": {
                        "temperature": self.temperature,
                        "num_predict": self.max_tokens,
                        "num_ctx": self.num_ctx,
                    },
                }
                resp = await self._client.post(f"{self.base_url}/api/chat", json=payload)
                resp.raise_for_status()
                content = resp.json()["message"]["content"]
            else:
                payload = {
                    "model": chosen_model,
                    "messages": messages,
                    "temperature": self.temperature,
                    "max_tokens": self.max_tokens,
                    "response_format": {
                        "type": "json_schema",
                        "json_schema": {"name": "npc_turn", "strict": True, "schema": schema},
                    },
                }
                resp = await self._client.post(f"{self.base_url}/v1/chat/completions", json=payload)
                resp.raise_for_status()
                content = resp.json()["choices"][0]["message"]["content"]

            raw = json.loads(content)
            if choices and raw.get("action") not in choices:
                raise ValueError("Invalid resident intention")
            decision = NPCTurnDecision.model_validate(raw)
            latency_ms = (time.perf_counter() - t0) * 1000.0
            self.recent_latencies_ms.append(latency_ms)
            self.recent_latencies_ms = self.recent_latencies_ms[-40:]
            self.breaker.record_success()
            return decision, latency_ms
        except Exception:
            self.total_errors += 1
            self.breaker.record_failure()
            raise


def deterministic_fallback_turn(speaker: dict, event_desc: str, weather: str) -> NPCTurnDecision:
    """Safe instant fallback when LLM server is offline or circuit breaker trips."""
    w = (weather or "").lower()
    e = (event_desc or "").lower()
    if any(k in w or k in e for k in ("thunder", "storm", "hail", "rockfall")):
        return NPCTurnDecision(
            say="Under the awning now—this storm looks dangerous!",
            emotion="urgent",
            action="shelter",
            target_location="awning",
            speed_mode="run",
            gesture="shield_face",
            stay_with_partner=True,
            urgency=0.92,
            mood_delta=-10,
            memory_note=f"Took cover during {weather or 'storm'}.",
        )
    if any(k in w or k in e for k in ("rain", "snow", "wind", "outage")):
        return NPCTurnDecision(
            say="Best pull the baskets inside until this passes.",
            emotion="wary",
            action="shelter",
            target_location="awning",
            speed_mode="hurry",
            gesture="carry",
            stay_with_partner=False,
            urgency=0.68,
            mood_delta=-5,
            memory_note=f"Sheltered wares during {weather or 'bad weather'}.",
        )
    if any(k in e for k in ("aurora", "lantern", "firework", "laugh", "music", "festival")):
        return NPCTurnDecision(
            say="Look up at the valley—never seen a brighter evening!",
            emotion="happy",
            action="gather",
            target_location="square",
            speed_mode="walk",
            gesture="look_sky",
            stay_with_partner=True,
            urgency=0.55,
            mood_delta=10,
            memory_note="Watched a bright celebration in the valley.",
        )
    return NPCTurnDecision(
        say="Quiet shift so far—keeping an eye on the sky.",
        emotion="calm",
        action="work",
        target_location="stall",
        speed_mode="walk",
        gesture="none",
        stay_with_partner=False,
        urgency=0.2,
        mood_delta=0,
        memory_note=f"Checked the sky near {speaker['settlement']}.",
    )
