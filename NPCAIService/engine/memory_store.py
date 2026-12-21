"""Per-NPC persistent JSON memory store with zero-VRAM CPU MiniLM ONNX semantic retrieval."""

from __future__ import annotations

import json
import os
import threading
import time
from pathlib import Path
import numpy as np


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
        self._client = httpx.Client(timeout=15.0)

    def encode(self, texts: list[str]) -> np.ndarray:
        if not texts:
            return np.zeros((0, 1), dtype=np.float32)
        resp = self._client.post(f"{self.base_url}/api/embed", json={"model": self.model, "input": texts})
        resp.raise_for_status()
        embs = np.asarray(resp.json()["embeddings"], dtype=np.float32)
        norms = np.linalg.norm(embs, axis=1, keepdims=True)
        return embs / np.maximum(norms, 1e-9)


class NPCMemoryStore:
    """Owns separate persistent JSON memory files for every resident NPC."""

    def __init__(
        self,
        profiles: list[dict],
        memory_dir: Path,
        max_memories: int = 40,
        embedder: MiniLMCPUEmbedder | OllamaEmbedder | None = None,
    ) -> None:
        self.profiles = {p["npc_id"]: p for p in profiles}
        self.memory_dir = Path(memory_dir)
        self.max_memories = int(max_memories)
        self.embedder = embedder
        self._lock = threading.RLock()
        self._vec_cache: dict[str, tuple[list[str], np.ndarray]] = {}
        os.makedirs(self.memory_dir, exist_ok=True)
        for npc_id in self.profiles:
            if not self._path(npc_id).exists():
                self.reset_npc(npc_id)

    def _path(self, npc_id: str) -> Path:
        return self.memory_dir / f"{npc_id}.json"

    def load(self, npc_id: str) -> dict:
        with self._lock:
            p = self._path(npc_id)
            if not p.exists():
                return self.reset_npc(npc_id)
            with open(p, "r", encoding="utf-8") as f:
                return json.load(f)

    def _save(self, npc_id: str, data: dict) -> None:
        p = self._path(npc_id)
        tmp = p.with_suffix(".json.tmp")
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(data, f, indent=2, ensure_ascii=False)
        tmp.replace(p)

    def reset_npc(self, npc_id: str) -> dict:
        with self._lock:
            prof = self.profiles[npc_id]
            data = {
                "npc_id": npc_id,
                "mood_score": 0,
                "current_action": "work",
                "current_location": "stall",
                "trust": {peer: 0 for peer in prof.get("relationships", {})},
                "memories": [
                    {"text": m, "ts": time.time(), "source": "seed", "emotion": "calm"}
                    for m in prof.get("seed_memories", [])
                ],
            }
            self._save(npc_id, data)
            self._vec_cache.pop(npc_id, None)
            return data

    def remember_plan(self, who, period, plan):
        with self._lock:
            state = self.load(who)
            state["day_plan"] = {"period":period, "goal":plan[:160]}
            self._save(who,state)

    def encounter(self, who, other, action):
        changes = {"trade":4,"befriend":12,"help":9,"fight":-22,"gossip":2,"argue":-8,"intervene":5}
        if action not in changes or who == other:
            return
        with self._lock:
            first = self.load(who)
            news = next((m["text"] for m in reversed(first.get("memories", []))
                         if m.get("source") != "intention"), "The market has been quiet.")
            for a,b in ((who,other),(other,who)):
                note = f"{who} and {other}: {action}."
                if action == "gossip" and a == other:
                    note = f"Heard from {who}: {news[:150]}"
                self.append_memory(a,note,emotion="annoyed" if changes[action]<0 else "happy",
                                   action=action,location="stay",mood_delta=0,source="encounter")
                state = self.load(a)
                ties = state.setdefault("trust",{})
                ties[b] = max(-100,min(100,ties.get(b,0)+changes[action]))
                self._save(a,state)

    def reset_all(self) -> int:
        with self._lock:
            for npc_id in self.profiles:
                self.reset_npc(npc_id)
            return len(self.profiles)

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
    ) -> dict:
        with self._lock:
            data = self.load(npc_id)
            data["mood_score"] = max(-100, min(100, int(data.get("mood_score", 0)) + int(mood_delta)))
            data["current_action"] = action
            if location != "stay":
                data["current_location"] = location
            if partner_id:
                trust = data.setdefault("trust", {})
                t_delta = 2 if emotion in ("happy", "calm", "curious") else (-1 if emotion in ("annoyed", "scared") else 0)
                trust[partner_id] = max(-100, min(100, int(trust.get(partner_id, 0)) + t_delta))

            cleaned = (text or "").strip()
            if cleaned:
                data.setdefault("memories", []).append({
                    "text": cleaned[:220],
                    "ts": round(time.time(), 2),
                    "source": source,
                    "emotion": emotion,
                })
                if len(data["memories"]) > self.max_memories:
                    # Keep the original seed memories when trimming oldest dynamic notes
                    seeds = [m for m in data["memories"] if m.get("source") == "seed"][:2]
                    dynamic = [m for m in data["memories"] if m.get("source") != "seed"]
                    keep = max(1, self.max_memories - len(seeds))
                    data["memories"] = seeds + dynamic[-keep:]
                self._vec_cache.pop(npc_id, None)

            self._save(npc_id, data)
            return data

    def retrieve(self, npc_id: str, query: str, top_k: int = 4) -> list[str]:
        """Return top-k relevant memories combining semantic similarity + recency."""
        with self._lock:
            data = self.load(npc_id)
            mems = data.get("memories", [])
            if not mems:
                return []
            if len(mems) <= top_k:
                return [m["text"] for m in mems]

            texts = [m["text"] for m in mems]
            # Always keep the single most recent dynamic memory for continuity
            recency_bonus = np.linspace(0.0, 0.14, len(texts), dtype=np.float32)

            if self.embedder is not None and query.strip():
                try:
                    cached = self._vec_cache.get(npc_id)
                    if cached is None or cached[0] != texts:
                        mat = self.embedder.encode(texts)
                        self._vec_cache[npc_id] = (texts, mat)
                    else:
                        mat = cached[1]
                    q_vec = self.embedder.encode([query])[0]
                    scores = (mat @ q_vec) + recency_bonus
                    idx = np.argsort(scores)[::-1][:top_k]
                    return [texts[int(i)] for i in sorted(idx)]
                except Exception:
                    pass

            # Lightweight lexical fallback if embedder is absent
            q_words = set(query.lower().split())
            scored = []
            for i, txt in enumerate(texts):
                overlap = len(q_words & set(txt.lower().split()))
                scored.append((overlap + float(recency_bonus[i]), i, txt))
            scored.sort(reverse=True)
            chosen = sorted(scored[:top_k], key=lambda item: item[1])
            return [c[2] for c in chosen]
