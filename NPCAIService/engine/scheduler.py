"""Parallel slot scheduler allowing multiple independent NPC pairs to converse concurrently."""

from __future__ import annotations

import asyncio
import logging
import time
import uuid
from typing import Awaitable, Callable

from engine.llm_client import LLMClient, deterministic_fallback_turn
from engine.memory_store import NPCMemoryStore
from engine.prompt_builder import build_npc_messages, clamp_bubble_line
from engine.schemas import ConversationOutcomeEvent, MovementDirective, NPCLineEvent, WorldEventPayload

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
                # Stable ties retain stall order, but later events include quieter residents.
                members.sort(key=lambda nid: self._last_npc_time.get(nid, -1.0))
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
        query = f"{partner['name']} {event_desc} {last_partner_line}".strip()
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
            except Exception as exc:
                logging.getLogger(__name__).warning("Fallback for %s (%s)", speaker_id, type(exc).__name__)
                decision = deterministic_fallback_turn(speaker, event_desc, str(world_context.get("weather", "")))
                latency_ms = (time.perf_counter() - t0) * 1000.0
                used_fallback = True
                self.fallback_turns += 1
        finally:
            self._slot_pool.put_nowait(slot_id)

        # Prevent small models from emitting positive mood deltas for negative emotions (e.g., scared/annoyed)
        mood_delta = int(decision.mood_delta)
        if decision.emotion in ("scared", "annoyed", "wary", "urgent") and mood_delta > 0:
            mood_delta = -min(mood_delta, 15)
        elif decision.emotion == "happy" and mood_delta < 0:
            mood_delta = abs(mood_delta)

        say = clamp_bubble_line(decision.say, max_words=self.max_say_words)
        updated = self.memory.append_memory(
            npc_id=speaker_id,
            text=decision.memory_note or f"Told {partner['name']}: {say}",
            emotion=decision.emotion,
            action=decision.action,
            location=decision.target_location,
            mood_delta=mood_delta,
            partner_id=partner_id,
            source="conversation",
        )
        self._last_npc_time[speaker_id] = time.monotonic()
        self.total_turns += 1

        duration_sec = round(8.0 + float(decision.urgency) * 22.0, 1)
        directive = MovementDirective(
            npc_id=speaker_id,
            action=decision.action,
            target_location=decision.target_location,
            speed_mode=decision.speed_mode,
            gesture=decision.gesture,
            look_at_npc_id=partner_id,
            follow_npc_id=partner_id if decision.stay_with_partner else None,
            urgency=round(float(decision.urgency), 2),
            duration_sec=duration_sec,
            free_steering=True,
            reason=decision.memory_note or f"{decision.action} -> {decision.target_location}",
        )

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
            speed_mode=decision.speed_mode,
            gesture=decision.gesture,
            stay_with_partner=decision.stay_with_partner,
            urgency=round(float(decision.urgency), 2),
            mood_score=updated["mood_score"],
            mood_delta=mood_delta,
            memory_note=decision.memory_note,
            directive=directive,
            latency_ms=round(latency_ms, 1),
            used_fallback=used_fallback,
            slot_id=slot_id,
            event_context=event_desc,
        )
        if emit is not None:
            await emit(line_evt.model_dump())
        return line_evt

    async def consider(self, data: dict, emit: EventCallback):
        """Choose an intention. No scripted substitute on inference failure."""
        data = {**data, **{k:v for k,v in (data.get("needs") or {}).items() if k in ("hunger","fatigue","raw","food","coins","inside","witness")}}
        who = data.get("npc_id")
        if who not in self.profiles or who in self._active_npcs or self._slot_pool.empty():
            return
        peer = data.get("peer")
        if peer not in self.profiles or peer == who or peer in self._active_npcs:
            peer = None
        self._active_npcs.add(who)
        slot = self._slot_pool.get_nowait()
        try:
            profile = self.profiles[who]
            state = self.memory.load(who)
            nearby = self.profiles[peer]["name"] if peer else "nobody"
            memories = self.memory.retrieve(who, nearby + " " + profile["trade"], top_k=4)
            options = ["farm","hunt","cook","eat","home","sleep","wait", "work", "shelter", "rest", "watch", "stretch", "browse",
                       "stroll", "fish", "visit_well", "survey", "gather"]
            if peer:
                options.extend(["trade","fight","gossip","befriend","help","talk", "argue", "wave", "leave"])
            if profile["settlement"] != "Bell Square":
                options.remove("visit_well")
            if data.get("walking"):
                options = [a for a in options if a in ("wave","talk","argue","leave","wait","return")]
            if data.get("sheltered"):
                options = [a for a in options if a in ("home","sleep","eat","rest","wait","watch","stretch","talk","wave","argue","return")]
            if data.get("witness"):
                options.extend(["avoid","intervene"])
            if not data.get("food",1):
                options = [a for a in options if a not in ("eat","trade","help")]
            if not data.get("raw",1):
                options = [a for a in options if a != "cook"]
            if data.get("inside"):
                options = ["return","sleep","rest","wait"] + (["eat"] if data.get("food") else [])
            trust = state.get("trust",{}).get(peer,0)
            period = "morning" if 5 <= data.get("hour",12)<11 else "midday" if 11<=data.get("hour",12)<16 else "evening" if 16<=data.get("hour",12)<21 else "night"
            if trust > -5 and "fight" in options:
                options.remove("fight")
            plan = state.get("day_plan",{})
            opportunities = []
            if data.get("hunger",0) >= 55:
                opportunities.append("hungry: eat, or cook for later")
            if data.get("fatigue",0) >= 70 or period == "night":
                opportunities.append("tired: go home or sleep")
            if peer:
                opportunities.append(f"meet {nearby}: share gossip, befriend, trade, argue or help")
            if not data.get("walking"):
                opportunities.append("ripe wheat in your garden, a cooking fire and nearby game")
            if data.get("witness"):
                opportunities.append("fight happening now: intervene or flee")
            messages = [
                {"role":"system","content":"You are an independent village resident. Form a concrete personal goal for this part of the day in memory_note. Choose the next physical step towards it. Your trade is not your whole life. Give priority to immediate opportunities and unmet needs over habitual waiting. Choose your own next action from the available actions, or wait. Do not repeat a routine mechanically. Consider memories, work, weather, mood, leisure and relationships. Only talk if you want to approach the nearby person. Plan your day: get ingredients by farming, fishing or hunting, cook raw food before eating, trade meals for coins, help friends. High hunger needs food, high fatigue needs sleep at home. Return leaves home or ends a trip. Gossip spreads news. Fight is physical and exceptional; only fight hostile rivals. If witnessing a fight, choose to intervene or avoid it. Return JSON; memory_note is a short first-person intention, not a completed deed. No dialogue yet."},
                {"role":"user","content":f"{profile['name']}, {profile['trade']}, {profile['personality']}. Previous plan: {plan}. Relationship: {profile.get('relationships',{}).get(peer,'neighbour')}.\nTime {data.get('hour')}, weather {data.get('weather')}, nearby: {nearby} trust {trust} (-100 enemy to +100 friend). {period}, needs 0-100: hunger {data.get('hunger')}, fatigue {data.get('fatigue')}, ingredients {data.get('raw')}, meals {data.get('food')}, coins {data.get('coins')}, inside {data.get('inside')}, witness to fight {data.get('witness')}. Mood {state.get('mood_score')}. Recent intent {state.get('current_action')}. Memories {memories[:2]}. Available actions: {options}. Current opportunities: {opportunities}. Do not assume you are on duty. Pick a meaningful action you have not recently tried when possible."}]
            choice, _ = await self.llm.generate_turn(messages, choices=options)
            if choice.action not in options:
                return
            self.memory.remember_plan(who,period,choice.memory_note)
            self.memory.append_memory(npc_id=who, text=f"Considered {choice.action}: {choice.memory_note}",
                emotion=choice.emotion, action=choice.action, location=state.get("current_location","stall"),
                mood_delta=0, partner_id=None, source="intention")
            await emit({"type":"intention", "npc_id":who, "peer":peer, "action":choice.action,
                        "reason":choice.memory_note, "request":data.get("request")})
        except Exception:
            logging.getLogger(__name__).exception("No intention for %s", who)
        finally:
            self._active_npcs.discard(who)
            self._slot_pool.put_nowait(slot)
            await emit({"type":"considered", "npc_id":who,"request":data.get("request")})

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
        outcome_payload: dict | None = None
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
                if evt.action == "leave":
                    break

            # Build post-conversation consensus directives (separate from speech bubbles)
            # Latest turn per participant represents their final decided physical intent.
            latest_by_npc: dict[str, dict] = {}
            total_mood_shift = 0
            for ln in lines:
                latest_by_npc[ln["npc_id"]] = ln
                total_mood_shift += int(ln.get("mood_delta", 0))

            directives: list[MovementDirective] = []
            plan_parts: list[str] = []
            parsed_dirs: dict[str, MovementDirective] = {}
            for pid in (npc_a, npc_b):
                ln = latest_by_npc.get(pid)
                if ln and ln.get("directive"):
                    parsed_dirs[pid] = MovementDirective.model_validate(ln["directive"])

            # Converge shared destination cleanly (never cross-swap targets when both stay together!)
            da, db = parsed_dirs.get(npc_a), parsed_dirs.get(npc_b)
            if da and db and da.follow_npc_id == npc_b and db.follow_npc_id == npc_a:
                safe_locs = {"awning", "home", "well", "square"}
                if da.target_location in safe_locs and db.target_location not in safe_locs:
                    shared_loc = da.target_location
                elif db.target_location in safe_locs and da.target_location not in safe_locs:
                    shared_loc = db.target_location
                else:
                    # Pick the higher-urgency speaker's non-'stay' destination (tie-break: initiator npc_a)
                    lead = db if db.urgency > da.urgency else da
                    other = da if lead is db else db
                    shared_loc = lead.target_location if lead.target_location != "stay" else other.target_location
                da.target_location = shared_loc
                db.target_location = shared_loc
                # One leads and one follows cleanly (prevents mutual follow deadlock in Unity!)
                if db.urgency > da.urgency:
                    db.follow_npc_id = None
                else:
                    da.follow_npc_id = None
            elif da and db and da.follow_npc_id == npc_b and db.target_location != "stay":
                da.target_location = db.target_location
            elif da and db and db.follow_npc_id == npc_a and da.target_location != "stay":
                db.target_location = da.target_location

            for pid in (npc_a, npc_b):
                d = parsed_dirs.get(pid)
                if not d:
                    continue
                directives.append(d)
                plan_parts.append(f"{self.profiles[pid]['name']}: {d.action}->{d.target_location} ({d.speed_mode})")

            outcome = ConversationOutcomeEvent(
                conversation_id=conv_id,
                settlement=self.profiles[npc_a]["settlement"],
                participants=[npc_a, npc_b],
                agreed_plan="; ".join(plan_parts),
                mood_shift=total_mood_shift,
                event_context=event_desc,
                directives=directives,
            )
            outcome_payload = outcome.model_dump()

            # Save the agreed physical outcome briefly into both participants' memories
            if outcome.agreed_plan:
                for pid in (npc_a, npc_b):
                    self.memory.append_memory(
                        npc_id=pid,
                        text=f"Agreed plan: {outcome.agreed_plan}",
                        emotion="calm",
                        action=latest_by_npc[pid]["action"] if pid in latest_by_npc else "talk",
                        location=latest_by_npc[pid]["target_location"] if pid in latest_by_npc else "stay",
                        mood_delta=0,
                        source="outcome",
                    )

            if emit is not None:
                await emit(outcome_payload)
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

        return {
            "conversation_id": conv_id,
            "participants": [npc_a, npc_b],
            "lines": lines,
            "outcome": outcome_payload,
        }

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
