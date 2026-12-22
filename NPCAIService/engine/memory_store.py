"""Per-NPC persistent JSON memory, personality drift, goal chains, rumor provenance, and forgetting."""

from __future__ import annotations

import copy
import json
import os
import threading
import time
from pathlib import Path
import numpy as np

from engine.schemas import TRAIT_KEYS


def _mean_pool_normalize(hidden: np.ndarray, attention_mask: np.ndarray) -> np.ndarray:
    mask = attention_mask[:, :, None].astype(np.float32)
    summed = np.sum(hidden * mask, axis=1)
    counts = np.maximum(np.sum(mask, axis=1), 1e-9)
    emb = summed / counts
    norm = np.linalg.norm(emb, axis=1, keepdims=True)
    return emb / np.maximum(norm, 1e-9)


class MiniLMCPUEmbedder:
    """Zero-VRAM sentence embedder using quantized all-MiniLM-L6-v2 ONNX on CPU."""

    def __init__(self, onnx_path: Path, tokenizer_path: Path) -> None:
        import onnxruntime as ort
        from tokenizers import Tokenizer

        if not onnx_path.exists() or not tokenizer_path.exists():
            raise FileNotFoundError(f"MiniLM model/tokenizer missing: {onnx_path}")

        self.tokenizer = Tokenizer.from_file(str(tokenizer_path))
        self.tokenizer.enable_truncation(max_length=128)
        self.tokenizer.enable_padding(pad_id=0, pad_token="[PAD]")
        self.session = ort.InferenceSession(str(onnx_path), providers=["CPUExecutionProvider"])
        self.input_names = {i.name for i in self.session.get_inputs()}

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


class OllamaEmbedder:
    """Optional Ollama embedding backend (e.g., qwen3-embedding:0.6b)."""

    def __init__(self, base_url: str, model: str) -> None:
        import httpx

        self.base_url = base_url.rstrip("/")
        self.model = model
        self._client = httpx.Client(timeout=15.0, trust_env=False)

    def encode(self, texts: list[str]) -> np.ndarray:
        if not texts:
            return np.zeros((0, 1), dtype=np.float32)
        resp = self._client.post(f"{self.base_url}/api/embed", json={"model": self.model, "input": texts})
        resp.raise_for_status()
        embs = np.asarray(resp.json()["embeddings"], dtype=np.float32)
        norms = np.linalg.norm(embs, axis=1, keepdims=True)
        return embs / np.maximum(norms, 1e-9)


def mutate_rumor(text: str, hops: int) -> str:
    """Lightweight plausible distortion as news passes mouth-to-mouth across villagers."""
    clean = (text or "").strip().rstrip(".")
    if not clean:
        return "Someone mentioned trouble near the square."
    if hops <= 1:
        return clean + "."
    prefixes = [
        "Word has it that ",
        "They say ",
        "I heard twice over that ",
    ]
    swaps = [
        ("rain", "storm"),
        ("disagreement", "bitter fight"),
        ("apple", "whole crate of apples"),
        ("lost", "had stolen"),
        ("saw", "caught"),
        ("argue", "threaten"),
    ]
    distorted = clean
    if hops >= 2:
        for src, dst in swaps:
            if src in distorted.lower():
                idx = distorted.lower().find(src)
                distorted = distorted[:idx] + dst + distorted[idx + len(src):]
                break
    return f"{prefixes[min(hops - 2, len(prefixes) - 1)]}{distorted[0].lower() + distorted[1:] if len(distorted) > 1 else distorted}."


class NPCMemoryStore:
    """Owns separate persistent JSON memory files for every resident NPC."""

    def __init__(
        self,
        profiles: list[dict],
        memory_dir: Path,
        max_memories: int = 60,
        embedder: MiniLMCPUEmbedder | OllamaEmbedder | None = None,
    ) -> None:
        self.profiles = {p["npc_id"]: p for p in profiles}
        self.memory_dir = Path(memory_dir)
        self.max_memories = int(max_memories)
        self.embedder = embedder
        self._lock = threading.RLock()
        self._vec_cache: dict[str, tuple[list[str], np.ndarray]] = {}
        os.makedirs(self.memory_dir, exist_ok=True)
        self._journal = self.memory_dir / ".restore.pending"
        if self._journal.exists():
            self._rollback_restore()
        for npc_id in self.profiles:
            if not self._path(npc_id).exists():
                self.reset_npc(npc_id)

    def _path(self, npc_id: str) -> Path:
        return self.memory_dir / f"{npc_id}.json"

    def _ensure_schema(self, npc_id: str, data: dict) -> dict:
        """Upgrades legacy memory JSON files seamlessly without losing history."""
        prof = self.profiles[npc_id]
        base_traits = prof.get("traits", {})
        traits = data.setdefault("traits", {})
        for key in TRAIT_KEYS:
            if key not in traits:
                traits[key] = float(base_traits.get(key, 0.5))
        data.setdefault("beliefs", list(prof.get("beliefs", [])))
        data.setdefault("fears", list(prof.get("fears", [])))
        data.setdefault("interests", list(prof.get("interests", [])))
        data.setdefault("life_goal", prof.get("life_goal", "Live well in the valley"))
        data.setdefault("reputation", 0)
        data.setdefault("recent_actions", [])
        data.setdefault("pending_intentions", {})
        data.setdefault("decision_history", [])
        data.setdefault("lessons", [])
        data.setdefault("goals", {
            "short_term": "",
            "long_term": prof.get("life_goal", ""),
            "steps": [],
            "step_index": 0,
            "status": "idle",
            "reason": "",
        })
        data.setdefault("trust", {peer: 0 for peer in prof.get("relationships", {})})
        for m in data.get("memories", []):
            src = m.get("source_type") or m.get("source") or "direct_observation"
            if src == "intention":
                src = "direct_observation"
            m.setdefault("source_type", src)
            m.setdefault("confidence", 1.0 if src != "rumor" else 0.55)
            m.setdefault("importance", 0.7 if src == "seed" else 0.5)
            m.setdefault("valence", 0.0)
            m.setdefault("origin_npc", None)
            m.setdefault("hop_count", 0)
        return data

    def load(self, npc_id: str) -> dict:
        with self._lock:
            p = self._path(npc_id)
            if not p.exists():
                return self.reset_npc(npc_id)
            with open(p, "r", encoding="utf-8") as f:
                data = json.load(f)
            return self._ensure_schema(npc_id, data)

    def _save(self, npc_id: str, data: dict) -> None:
        p = self._path(npc_id)
        tmp = p.with_suffix(".json.tmp")
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(data, f, indent=2, ensure_ascii=False)
        tmp.replace(p)

    def reset_npc(self, npc_id: str) -> dict:
        with self._lock:
            prof = self.profiles[npc_id]
            traits = {k: float(prof.get("traits", {}).get(k, 0.5)) for k in TRAIT_KEYS}
            data = {
                "npc_id": npc_id,
                "mood_score": 0,
                "reputation": 0,
                "current_action": "work",
                "current_location": "stall",
                "traits": traits,
                "beliefs": list(prof.get("beliefs", [])),
                "fears": list(prof.get("fears", [])),
                "interests": list(prof.get("interests", [])),
                "life_goal": prof.get("life_goal", "Live well in the valley"),
                "goals": {
                    "short_term": "",
                    "long_term": prof.get("life_goal", ""),
                    "steps": [],
                    "step_index": 0,
                    "status": "idle",
                    "reason": "",
                },
                "day_plan": {},
                "recent_actions": [],
                "pending_intentions": {},
                "decision_history": [],
                "lessons": [],
                "trust": {peer: 0 for peer in prof.get("relationships", {})},
                "memories": [
                    {
                        "text": m,
                        "ts": round(time.time(), 2),
                        "source": "seed",
                        "source_type": "seed",
                        "emotion": "calm",
                        "confidence": 1.0,
                        "importance": 0.9,
                        "valence": 0.0,
                        "origin_npc": npc_id,
                        "hop_count": 0,
                    }
                    for m in prof.get("seed_memories", [])
                ],
            }
            self._save(npc_id, data)
            self._vec_cache.pop(npc_id, None)
            return data

    def reset_all(self) -> int:
        with self._lock:
            for npc_id in self.profiles:
                self.reset_npc(npc_id)
            return len(self.profiles)

    def remember_plan(self, who: str, period: str, plan: str) -> None:
        with self._lock:
            state = self.load(who)
            state["day_plan"] = {"period": period, "goal": (plan or "")[:180], "ts": round(time.time(), 2)}
            self._save(who, state)

    def set_goal_chain(
        self,
        npc_id: str,
        short_term: str,
        long_term: str = "",
        steps: list[str] | None = None,
        reason: str = "",
    ) -> dict:
        with self._lock:
            state = self.load(npc_id)
            prev_long = state["goals"].get("long_term") or state.get("life_goal", "")
            state["goals"] = {
                "short_term": (short_term or "")[:180],
                "long_term": (long_term or prev_long)[:200],
                "steps": [s[:64] for s in (steps or [])[:4]],
                "step_index": 0,
                "status": "active" if (short_term or steps) else "idle",
                "reason": (reason or "")[:200],
                "updated_ts": round(time.time(), 2),
            }
            self._save(npc_id, state)
            return state["goals"]

    def advance_goal_step(self, npc_id: str) -> dict:
        with self._lock:
            state = self.load(npc_id)
            g = state["goals"]
            steps = g.get("steps", [])
            if steps and g.get("step_index", 0) < len(steps):
                g["step_index"] = int(g.get("step_index", 0)) + 1
            if not steps or g.get("step_index", 0) >= len(steps):
                g["status"] = "completed"
            self._save(npc_id, state)
            return g

    def record_pending_intention(
        self,
        npc_id: str,
        request_id: str,
        action: str,
        reason: str,
        priority: float = 0.5,
        steps: list[str] | None = None,
    ) -> None:
        """Keep unexecuted LLM intentions separate from factual memories until confirmed."""
        with self._lock:
            state = self.load(npc_id)
            pending = state.setdefault("pending_intentions", {})
            pending[request_id] = {
                "action": action,
                "reason": (reason or "")[:180],
                "priority": round(float(priority), 2),
                "steps": list(steps or [])[:4],
                "ts": round(time.time(), 2),
            }
            # Bound pending intentions map
            if len(pending) > 8:
                oldest = sorted(pending.items(), key=lambda kv: kv[1].get("ts", 0))[:-8]
                for k, _ in oldest:
                    pending.pop(k, None)
            hist = state.setdefault("decision_history", [])
            hist.append({
                "action": action,
                "reason": (reason or "")[:160],
                "status": "pending",
                "ts": round(time.time(), 2),
                "request_id": request_id,
            })
            state["decision_history"] = hist[-25:]
            self._save(npc_id, state)

    def confirm_outcome(
        self,
        npc_id: str,
        action: str,
        status: str,
        detail: str = "",
        request_id: str | None = None,
        partner_id: str | None = None,
        location: str = "stay",
        valence: float = 0.0,
        importance: float = 0.5,
        emotion: str = "calm",
        mood_delta: int = 0,
        lesson: str = "",
        trait_shifts: dict[str, float] | None = None,
    ) -> dict:
        """Commits an actually executed/failed/aborted action to memory (never phantom intentions)."""
        with self._lock:
            state = self.load(npc_id)
            pending = state.setdefault("pending_intentions", {})
            matched = pending.pop(request_id, None) if request_id else None
            # Update matching history entry
            for entry in reversed(state.get("decision_history", [])):
                if (request_id and entry.get("request_id") == request_id) or (
                    not request_id and entry.get("action") == action and entry.get("status") == "pending"
                ):
                    entry["status"] = status
                    entry["detail"] = (detail or "")[:140]
                    break

            if status == "completed":
                rec = state.setdefault("recent_actions", [])
                rec.append(action)
                state["recent_actions"] = rec[-10:]
                state["current_action"] = action
                if location != "stay":
                    state["current_location"] = location
                self._save(npc_id, state)
                self.advance_goal_step(npc_id)
                state = self.load(npc_id)
                note = detail or f"Completed {action}" + (f" ({matched['reason']})" if matched and matched.get("reason") else "")
                src_type = "direct_observation"
            elif status in ("failed", "blocked"):
                note = detail or f"Failed to {action}."
                src_type = "lesson"
                if lesson or detail:
                    lessons = state.setdefault("lessons", [])
                    lessons.append((lesson or f"Avoid retrying {action} right away: {detail}")[:160])
                    state["lessons"] = lessons[-12:]
                importance = max(importance, 0.65)
                valence = min(valence, -0.25)
            else:  # aborted
                note = detail or f"Changed mind and stopped {action}."
                src_type = "direct_observation"
                if state["goals"].get("status") == "active":
                    state["goals"]["status"] = "aborted"
                importance = min(importance, 0.35)

            self._save(npc_id, state)
            self.append_memory(
                npc_id=npc_id,
                text=note,
                emotion=emotion,
                action=action,
                location=location,
                mood_delta=mood_delta,
                partner_id=partner_id,
                source=src_type,
                source_type=src_type,
                confidence=1.0,
                importance=importance,
                valence=valence,
                origin_npc=npc_id,
                hop_count=0,
            )
            if trait_shifts:
                for k, delta in trait_shifts.items():
                    self.apply_trait_drift(npc_id, k, delta, f"{status}:{action}")
            return self.load(npc_id)

    def apply_trait_drift(self, npc_id: str, trait: str, delta: float, reason: str = "") -> float:
        """Gradually shifts a personality trait (0.0..1.0) in response to lived experiences."""
        if trait not in TRAIT_KEYS:
            return 0.5
        clamped_delta = max(-0.08, min(0.08, float(delta)))
        with self._lock:
            state = self.load(npc_id)
            cur = float(state["traits"].get(trait, 0.5))
            nxt = round(max(0.0, min(1.0, cur + clamped_delta)), 3)
            state["traits"][trait] = nxt
            if abs(clamped_delta) >= 0.005:
                state.setdefault("lessons", []).append(f"Shifted {trait} by {clamped_delta:+.2f} ({reason})".strip()[:140])
                state["lessons"] = state["lessons"][-12:]
            self._save(npc_id, state)
            return nxt

    def encounter(self, who: str, other: str, action: str) -> None:
        changes = {"trade": 4, "befriend": 12, "help": 9, "fight": -22, "gossip": 2, "argue": -8, "intervene": 5, "share_food": 10}
        trait_effects = {
            "fight": (("anger", 0.03), ("cooperation", -0.02)),
            "help": (("kindness", 0.02), ("cooperation", 0.02)),
            "befriend": (("cooperation", 0.02), ("kindness", 0.01)),
            "share_food": (("kindness", 0.03), ("greed", -0.02)),
            "trade": (("greed", 0.01),),
            "intervene": (("bravery", 0.03),),
        }
        if action not in changes or who == other:
            return
        with self._lock:
            first = self.load(who)
            listener = self.load(other)
            if action == "gossip":
                # Pick a factual (non-intention) memory to transmit as a rumor with mutation & trust-weighted confidence
                candidate = next(
                    (m for m in reversed(first.get("memories", [])) if m.get("source_type") not in ("intention", "seed")),
                    None,
                )
                hops = int(candidate.get("hop_count", 0)) + 1 if candidate else 1
                raw_text = candidate["text"] if candidate else "The market has been quiet."
                origin = candidate.get("origin_npc") or who if candidate else who
                distorted = mutate_rumor(raw_text, hops)
                trust_in_speaker = float(listener.get("trust", {}).get(who, 0))
                honesty = float(first.get("traits", {}).get("honesty", 0.5))
                confidence = round(max(0.15, min(0.95, 0.5 + (trust_in_speaker / 200.0) * 0.35 + (honesty - 0.5) * 0.3 - hops * 0.08)), 2)
                self.append_memory(
                    other,
                    f"Rumor from {self.profiles[who]['name']}: {distorted}",
                    emotion="curious",
                    action="gossip",
                    location="stay",
                    mood_delta=0,
                    partner_id=who,
                    source="rumor",
                    source_type="rumor",
                    confidence=confidence,
                    importance=0.45,
                    valence=float(candidate.get("valence", 0.0)) * 0.7 if candidate else 0.0,
                    origin_npc=origin,
                    hop_count=hops,
                )
                self.append_memory(
                    who,
                    f"Shared rumor with {self.profiles[other]['name']}.",
                    emotion="happy",
                    action="gossip",
                    location="stay",
                    mood_delta=0,
                    partner_id=other,
                    source="conversation",
                    source_type="conversation",
                    confidence=1.0,
                    importance=0.35,
                )
                return

            rep_delta = -6 if action == "fight" else (-2 if action == "argue" else (3 if action in ("help", "intervene", "share_food") else 0))
            if rep_delta:
                first["reputation"] = max(-100, min(100, int(first.get("reputation", 0)) + rep_delta))
                self._save(who, first)

            for a, b in ((who, other), (other, who)):
                note = f"{self.profiles[who]['name']} and {self.profiles[other]['name']}: {action}."
                self.append_memory(
                    a,
                    note,
                    emotion="annoyed" if changes[action] < 0 else "happy",
                    action=action,
                    location="stay",
                    mood_delta=0,
                    source="encounter",
                    source_type="direct_observation",
                    confidence=1.0,
                    importance=0.8 if action in ("fight", "intervene") else 0.55,
                    valence=-0.7 if action == "fight" else (-0.35 if action == "argue" else 0.45),
                    origin_npc=who,
                )
                state = self.load(a)
                ties = state.setdefault("trust", {})
                ties[b] = max(-100, min(100, ties.get(b, 0) + changes[action]))
                self._save(a, state)

            for trait, delta in trait_effects.get(action, ()):
                self.apply_trait_drift(who, trait, delta, f"encounter:{action}")

    def prune_and_decay(self, npc_id: str, now_ts: float | None = None) -> int:
        """Forgets oldest low-importance memories while preserving seeds, lessons, and major events."""
        now_ts = now_ts or time.time()
        with self._lock:
            state = self.load(npc_id)
            mems = state.get("memories", [])
            if len(mems) <= self.max_memories:
                return 0
            seeds = [m for m in mems if m.get("source_type") == "seed" or m.get("source") == "seed"][:3]
            seed_ids = {id(m) for m in seeds}
            dynamic = [m for m in mems if id(m) not in seed_ids]

            def retention_score(m: dict) -> float:
                imp = float(m.get("importance", 0.5))
                age_hours = max(0.0, (now_ts - float(m.get("ts", now_ts))) / 3600.0)
                val_bonus = abs(float(m.get("valence", 0.0))) * 0.25
                lesson_bonus = 0.35 if m.get("source_type") == "lesson" else 0.0
                return imp + val_bonus + lesson_bonus - min(0.45, age_hours * 0.01)

            keep_n = max(1, self.max_memories - len(seeds))
            ranked = sorted(range(len(dynamic)), key=lambda i: (retention_score(dynamic[i]), i), reverse=True)[:keep_n]
            kept = [dynamic[i] for i in sorted(ranked)]
            dropped = len(dynamic) - len(kept)
            state["memories"] = seeds + kept
            self._save(npc_id, state)
            self._vec_cache.pop(npc_id, None)
            return dropped

    def append_memory(
        self,
        npc_id: str,
        text: str,
        emotion: str = "calm",
        action: str = "talk",
        location: str = "stay",
        mood_delta: int = 0,
        partner_id: str | None = None,
        source: str = "conversation",
        source_type: str | None = None,
        confidence: float = 1.0,
        importance: float = 0.5,
        valence: float = 0.0,
        origin_npc: str | None = None,
        hop_count: int = 0,
    ) -> dict:
        with self._lock:
            data = self.load(npc_id)
            data["mood_score"] = max(-100, min(100, int(data.get("mood_score", 0)) + int(mood_delta)))
            if source != "rumor":
                data["current_action"] = action
                if location != "stay":
                    data["current_location"] = location
            if partner_id:
                trust = data.setdefault("trust", {})
                t_delta = 2 if emotion in ("happy", "calm", "curious", "proud") else (-1 if emotion in ("annoyed", "scared", "jealous") else 0)
                trust[partner_id] = max(-100, min(100, int(trust.get(partner_id, 0)) + t_delta))

            cleaned = (text or "").strip()
            st = source_type or source or "direct_observation"
            if cleaned:
                data.setdefault("memories", []).append({
                    "text": cleaned[:240],
                    "ts": round(time.time(), 2),
                    "source": source,
                    "source_type": st,
                    "emotion": emotion,
                    "confidence": round(max(0.0, min(1.0, float(confidence))), 2),
                    "importance": round(max(0.0, min(1.0, float(importance))), 2),
                    "valence": round(max(-1.0, min(1.0, float(valence))), 2),
                    "origin_npc": origin_npc,
                    "hop_count": int(hop_count),
                })
                self._vec_cache.pop(npc_id, None)

            self._save(npc_id, data)
            if len(data.get("memories", [])) > self.max_memories:
                self.prune_and_decay(npc_id)
                data = self.load(npc_id)
            return data

    def retrieve_entries(self, npc_id: str, query: str, top_k: int = 4) -> list[dict]:
        """Return top-k structured memories combining semantic similarity, importance, and recency."""
        with self._lock:
            data = self.load(npc_id)
            mems = data.get("memories", [])
            if not mems:
                return []
            if len(mems) <= top_k:
                return list(mems)

            texts = [m["text"] for m in mems]
            recency_bonus = np.linspace(0.0, 0.14, len(texts), dtype=np.float32)
            importance_bonus = np.array([float(m.get("importance", 0.5)) * 0.12 for m in mems], dtype=np.float32)

            if self.embedder is not None and query.strip():
                try:
                    cached = self._vec_cache.get(npc_id)
                    if cached is None or cached[0] != texts:
                        mat = self.embedder.encode(texts)
                        self._vec_cache[npc_id] = (texts, mat)
                    else:
                        mat = cached[1]
                    q_vec = self.embedder.encode([query])[0]
                    scores = (mat @ q_vec) + recency_bonus + importance_bonus
                    idx = np.argsort(scores)[::-1][:top_k]
                    return [mems[int(i)] for i in sorted(idx)]
                except Exception:
                    pass

            q_words = set(query.lower().split())
            scored = []
            for i, txt in enumerate(texts):
                overlap = len(q_words & set(txt.lower().split()))
                scored.append((overlap + float(recency_bonus[i]) + float(importance_bonus[i]), i, mems[i]))
            scored.sort(key=lambda item: item[0], reverse=True)
            chosen = sorted(scored[:top_k], key=lambda item: item[1])
            return [c[2] for c in chosen]

    def retrieve(self, npc_id: str, query: str, top_k: int = 4) -> list[str]:
        """Formatted top-k memory strings tagging observation vs. rumor provenance."""
        entries = self.retrieve_entries(npc_id, query, top_k=top_k)
        out = []
        for m in entries:
            st = m.get("source_type", m.get("source", "direct_observation"))
            if st == "rumor":
                conf = int(round(float(m.get("confidence", 0.5)) * 100))
                out.append(f"[RUMOR {conf}%] {m['text']}")
            elif st == "lesson":
                out.append(f"[LESSON] {m['text']}")
            else:
                out.append(m["text"])
        return out

    def export_snapshot(self) -> dict[str, dict]:
        """Exports all NPC states for atomic Save/Load persistence."""
        with self._lock:
            return {nid: copy.deepcopy(self.load(nid)) for nid in self.profiles}

    def _rollback_restore(self) -> None:
        previous = json.loads(self._journal.read_text(encoding="utf-8"))
        if set(previous) != set(self.profiles):
            raise RuntimeError("Pending restore belongs to a different roster")
        for nid, data in previous.items():
            self._save(nid, data)
        self._vec_cache.clear()
        self._journal.unlink()

    def import_snapshot(self, snapshot: dict[str, dict]) -> int:
        """Validate the full roster before changing any resident."""
        with self._lock:
            if self._journal.exists():
                self._rollback_restore()
            if set(snapshot) != set(self.profiles):
                raise ValueError("Snapshot must contain exactly the current roster")
            prepared = {}
            for nid, data in snapshot.items():
                if not isinstance(data, dict) or data.get("npc_id") != nid:
                    raise ValueError("Snapshot resident identity mismatch")
                prepared[nid] = self._ensure_schema(nid, copy.deepcopy(data))

            tmp = self._journal.with_suffix(".tmp")
            with tmp.open("w", encoding="utf-8") as stream:
                json.dump(self.export_snapshot(), stream, ensure_ascii=False)
                stream.flush()
                os.fsync(stream.fileno())
            tmp.replace(self._journal)
            try:
                for nid, data in prepared.items():
                    self._save(nid, data)
                self._vec_cache.clear()
                self._journal.unlink()
            except Exception:
                self._rollback_restore()
                raise
            return len(prepared)
