"""Parallel slot scheduler allowing multiple independent NPC pairs to converse concurrently."""

from __future__ import annotations

import asyncio
import time
import uuid
from typing import Awaitable, Callable

from engine.llm_client import LLMClient, deterministic_fallback_turn
from engine.memory_store import NPCMemoryStore
from engine.prompt_builder import build_npc_messages, clamp_bubble_line
from engine.schemas import NPCLineEvent, WorldEventPayload

EventCallback = Callable[[dict], Awaitable[None]]


class ParallelConversationScheduler:
    """Bounds concurrent LLM calls to max_parallel_slots so two+ pairs run in parallel without blocking."""

    def __init__(
        self,
        profiles: list[dict],
        memory: NPCMemoryStore,
        llm: LLMClient,
        config: dict,
    ) -> None:
        self.profiles = {p["npc_id"]: p for p in profiles}
        self.by_settlement: dict[str, list[str]] = {}
        for p in profiles:
            self.by_settlement.setdefault(p["settlement"], []).append(p["npc_id"])

        self.memory = memory
        self.llm = llm
        conv_cfg = config.get("conversation", {})
        llm_cfg = config.get("llm", {})

        self.max_slots = int(llm_cfg.get("max_parallel_slots", 3))
        self.retrieve_top_k = int(config.get("memory", {}).get("retrieve_top_k", 4))
        self.default_turns = int(conv_cfg.get("default_turns", 2))
        self.max_turns = int(conv_cfg.get("max_turns", 4))
        self.max_say_words = int(conv_cfg.get("max_say_words", 18))
        self.npc_cooldown_sec = float(conv_cfg.get("npc_cooldown_sec", 4.0))

        self._slot_pool: asyncio.Queue[int] = asyncio.Queue()
        for sid in range(self.max_slots):
            self._slot_pool.put_nowait(sid)

        self._active_npcs: set[str] = set()
        self._last_npc_time: dict[str, float] = {}
        self.total_turns = 0
        self.fallback_turns = 0
        self.active_conversations = 0

    def stats(self) -> dict:
        return {
            "max_parallel_slots": self.max_slots,
            "free_slots": self._slot_pool.qsize(),
            "active_conversations": self.active_conversations,
            "active_npcs": sorted(self._active_npcs),
            "total_turns": self.total_turns,
            "fallback_turns": self.fallback_turns,
        }

    def pick_pairs_for_event(self, payload: WorldEventPayload) -> list[tuple[str, str]]:
        """Select up to max_slots distinct NPC pairs across affected settlement(s)."""
        now = time.monotonic()
        settlements = [payload.settlement] if payload.settlement and payload.settlement in self.by_settlement else list(self.by_settlement.keys())
        pairs: list[tuple[str, str]] = []
        used: set[str] = set(self._active_npcs)

        for st in settlements:
            members = [nid for nid in self.by_settlement[st] if nid not in used and (now - self._last_npc_time.get(nid, -1e9)) >= self.npc_cooldown_sec]
            if len(members) >= 2:
                # Prefer pairing same-stall neighbors when available
                a, b = members[0], members[1]
                pairs.append((a, b))
                used.add(a)
                used.add(b)
            if len(pairs) >= self.max_slots:
                break
        return pairs

    async def run_turn(
        self,
        speaker_id: str,
        partner_id: str,
        event_desc: str,
        world_context: dict,
        conversation_id: str,
        turn_index: int,
        last_partner_line: str = "",
        emit: EventCallback | None = None,
    ) -> NPCLineEvent:
        speaker = self.profiles[speaker_id]
        partner = self.profiles[partner_id]
        state = self.memory.load(speaker_id)
        query = f"{event_desc} {last_partner_line}".strip()
        memories = self.memory.retrieve(speaker_id, query, top_k=self.retrieve_top_k)

        messages = build_npc_messages(
            speaker=speaker,
            partner=partner,
            speaker_state=state,
            retrieved_memories=memories,
            event_desc=event_desc,
            world_context=world_context,
            last_partner_line=last_partner_line,
        )

        slot_id = await self._slot_pool.get()
        used_fallback = False
        try:
            t0 = time.perf_counter()
            try:
                decision, latency_ms = await self.llm.generate_turn(messages)
            except Exception:
                decision = deterministic_fallback_turn(speaker, event_desc, str(world_context.get("weather", "")))
                latency_ms = (time.perf_counter() - t0) * 1000.0
                used_fallback = True
                self.fallback_turns += 1
        finally:
            self._slot_pool.put_nowait(slot_id)

        say = clamp_bubble_line(decision.say, max_words=self.max_say_words)
        updated = self.memory.append_memory(
            npc_id=speaker_id,
            text=decision.memory_note or f"Told {partner['name']}: {say}",
            emotion=decision.emotion,
            action=decision.action,
            location=decision.target_location,
            mood_delta=decision.mood_delta,
            partner_id=partner_id,
            source="conversation",
        )
        self._last_npc_time[speaker_id] = time.monotonic()
        self.total_turns += 1

        line_evt = NPCLineEvent(
            conversation_id=conversation_id,
            turn_index=turn_index,
            npc_id=speaker_id,
            npc_name=speaker["name"],
            settlement=speaker["settlement"],
            trade=speaker["trade"],
            target_npc_id=partner_id,
            target_npc_name=partner["name"],
            say=say,
            emotion=decision.emotion,
            action=decision.action,
            target_location=decision.target_location,
            mood_score=updated["mood_score"],
            mood_delta=decision.mood_delta,
            memory_note=decision.memory_note,
            latency_ms=round(latency_ms, 1),
            used_fallback=used_fallback,
            slot_id=slot_id,
            event_context=event_desc,
        )
        if emit is not None:
            await emit(line_evt.model_dump())
        return line_evt

    async def run_conversation(
        self,
        npc_a: str,
        npc_b: str,
        event_desc: str,
        world_context: dict,
        turns: int | None = None,
        emit: EventCallback | None = None,
    ) -> dict:
        n_turns = max(1, min(self.max_turns, int(turns or self.default_turns)))
        conv_id = f"conv_{uuid.uuid4().hex[:8]}"
        self._active_npcs.add(npc_a)
        self._active_npcs.add(npc_b)
        self.active_conversations += 1

        if emit is not None:
            await emit({
                "type": "conversation_started",
                "conversation_id": conv_id,
                "participants": [npc_a, npc_b],
                "settlement": self.profiles[npc_a]["settlement"],
                "event": event_desc,
            })

        lines: list[dict] = []
        last_line = ""
        try:
            for i in range(n_turns):
                speaker_id = npc_a if i % 2 == 0 else npc_b
                partner_id = npc_b if i % 2 == 0 else npc_a
                evt = await self.run_turn(
                    speaker_id=speaker_id,
                    partner_id=partner_id,
                    event_desc=event_desc,
                    world_context=world_context,
                    conversation_id=conv_id,
                    turn_index=i,
                    last_partner_line=last_line,
                    emit=emit,
                )
                lines.append(evt.model_dump())
                last_line = evt.say
        finally:
            self._active_npcs.discard(npc_a)
            self._active_npcs.discard(npc_b)
            self.active_conversations = max(0, self.active_conversations - 1)
            if emit is not None:
                await emit({
                    "type": "conversation_ended",
                    "conversation_id": conv_id,
                    "turns": len(lines),
                })

        return {"conversation_id": conv_id, "participants": [npc_a, npc_b], "lines": lines}

    async def dispatch_world_event(
        self,
        payload: WorldEventPayload,
        emit: EventCallback | None = None,
    ) -> dict:
        """Fan out parallel NPC pair conversations across affected settlements simultaneously."""
        event_desc = payload.event
        if payload.user_said_summary:
            event_desc = f"{payload.event} (overheard: {payload.user_said_summary})"
        world_ctx = {
            "weather": payload.weather,
            "hour": payload.hour,
            "season": payload.season,
            "mood_score": payload.mood_score,
            "trigger_source": payload.trigger_source,
        }
        pairs = self.pick_pairs_for_event(payload)
        if not pairs:
            return {"event": event_desc, "conversations": [], "skipped": "All eligible NPCs busy or on cooldown"}

        tasks = [
            self.run_conversation(a, b, event_desc, world_ctx, turns=payload.turns, emit=emit)
            for a, b in pairs
        ]
        # True parallel execution across shared LLM slots
        results = await asyncio.gather(*tasks)
        return {"event": event_desc, "pairs": [list(p) for p in pairs], "conversations": results}
