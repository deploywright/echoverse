"""Parallel slot scheduler for autonomous NPC intentions, conversations (2+), perception isolation, and outcomes."""

from __future__ import annotations

import asyncio
import logging
import time
import uuid
from typing import Awaitable, Callable

from engine.llm_client import LLMClient, deterministic_fallback_turn
from engine.memory_store import NPCMemoryStore
from engine.prompt_builder import build_intention_messages, build_npc_messages, clamp_bubble_line
from engine.schemas import (
    ActionOutcomeReport,
    ConversationOutcomeEvent,
    MovementDirective,
    NPCLineEvent,
    NPCTurnDecision,
    WorldEventPayload,
)

EventCallback = Callable[[dict], Awaitable[None]]


class ParallelConversationScheduler:
    """Bounds concurrent LLM calls to max_parallel_slots with dedup, stale cancellation, and perception safety."""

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
        self.max_turns = int(conv_cfg.get("max_turns", 5))
        self.max_say_words = int(conv_cfg.get("max_say_words", 18))
        self.npc_cooldown_sec = float(conv_cfg.get("npc_cooldown_sec", 4.0))

        self._slot_pool: asyncio.Queue[int] = asyncio.Queue()
        for sid in range(self.max_slots):
            self._slot_pool.put_nowait(sid)

        self._active_npcs: set[str] = set()
        self._last_npc_time: dict[str, float] = {}
        self._latest_request: dict[str, str] = {}
        self._event_log: list[dict] = []
        self.total_turns = 0
        self.fallback_turns = 0
        self.total_intentions = 0
        self.fallback_intentions = 0
        self.stale_canceled = 0
        self.dedup_skipped = 0
        self.active_conversations = 0

    def _log_event(self, kind: str, summary: str, npc_id: str | None = None, latency_ms: float = 0.0) -> None:
        self._event_log.append({
            "ts": round(time.time(), 2),
            "kind": kind,
            "npc_id": npc_id,
            "summary": summary[:160],
            "latency_ms": round(latency_ms, 1),
        })
        self._event_log = self._event_log[-80:]

    def stats(self) -> dict:
        return {
            "max_parallel_slots": self.max_slots,
            "free_slots": self._slot_pool.qsize(),
            "active_conversations": self.active_conversations,
            "active_npcs": sorted(self._active_npcs),
            "total_turns": self.total_turns,
            "total_intentions": self.total_intentions,
            "fallback_turns": self.fallback_turns,
            "fallback_intentions": self.fallback_intentions,
            "stale_canceled": self.stale_canceled,
            "dedup_skipped": self.dedup_skipped,
            "recent_events": self._event_log[-20:],
        }

    def pick_pairs_for_event(self, payload: WorldEventPayload) -> list[tuple[str, str]]:
        """Select up to max_slots distinct NPC pairs respecting perception isolation (perceived_by)."""
        now = time.monotonic()
        allowed = set(payload.perceived_by) if payload.perceived_by is not None else None
        settlements = [payload.settlement] if payload.settlement and payload.settlement in self.by_settlement else list(self.by_settlement.keys())
        pairs: list[tuple[str, str]] = []
        used: set[str] = set(self._active_npcs)

        for st in settlements:
            members = [
                nid for nid in self.by_settlement[st]
                if nid not in used
                and (allowed is None or nid in allowed)
                and (now - self._last_npc_time.get(nid, -1e9)) >= self.npc_cooldown_sec
            ]
            if len(members) >= 2:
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
        perception: dict | None = None,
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
            perception=perception,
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

        # Sign-guard mood_delta against negative/positive emotion mismatch
        mood_delta = int(decision.mood_delta)
        if decision.emotion in ("scared", "annoyed", "wary", "urgent", "sad", "jealous") and mood_delta > 0:
            mood_delta = -min(mood_delta, 15)
        elif decision.emotion in ("happy", "proud") and mood_delta < 0:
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
            source_type="conversation",
            confidence=1.0,
            importance=0.55 if abs(mood_delta) >= 5 else 0.4,
            valence=max(-1.0, min(1.0, mood_delta / 20.0)),
            origin_npc=speaker_id,
        )
        self._last_npc_time[speaker_id] = time.monotonic()
        self.total_turns += 1
        self._log_event("turn", f"{speaker['name']} -> {partner['name']}: {decision.action}", speaker_id, latency_ms)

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

    def _fallback_intention(
        self,
        who: str,
        peer: str | None,
        options: list[str],
        data: dict,
        peer_name: str,
    ) -> NPCTurnDecision:
        """Deterministic, always-valid intention when the LLM is offline or returns malformed JSON."""
        if peer and "talk" in options:
            action = "talk"
            goal = f"Check in with {peer_name}."
            reason = f"{peer_name} is nearby and there is a calm moment for a word."
            priority = 0.55
        elif "wait" in options:
            action = "wait"
            goal = "Keep watch over the stall for now."
            reason = "No clear opening for a larger task; hold position and watch."
            priority = 0.30
        else:
            action = options[0]
            goal = f"Handle the next practical task: {action}."
            reason = "Immediate needs take priority while the reasoning model is unavailable."
            priority = 0.35
        return NPCTurnDecision(
            action=action,
            short_term_goal=goal,
            long_term_goal="Keep the village running smoothly.",
            plan_steps=[action],
            priority=priority,
            abort_current=False,
            reason=reason,
            memory_note=goal,
        )

    @staticmethod
    def _calm_enough_for_social(data: dict, perception: dict) -> bool:
        """True when a nearby neighbor should take priority over solitary tasks."""
        if data.get("inside"):
            return False
        if perception.get("hazards") or perception.get("witnessed_fight_between") or data.get("witness"):
            return False
        if float(data.get("hunger") or 0) >= 75 or float(data.get("thirst") or 0) >= 75:
            return False
        if float(data.get("fatigue") or 0) >= 85 or float(data.get("warmth", 70) or 70) < 25:
            return False
        hour = float(data.get("hour", 12.0) or 12.0)
        return 6.0 <= hour < 21.0

    def _compute_options(self, who: str, peer: str | None, data: dict, state: dict) -> list[str]:
        profile = self.profiles[who]
        perception = data.get("perception") or {}
        options = [
            "farm", "hunt", "cook", "eat", "drink", "home", "sleep", "wait", "work", "shelter",
            "rest", "watch", "stretch", "browse", "stroll", "fish", "visit_well", "survey",
            "gather", "woodcut", "fetch_water", "forage_herbs", "repair", "tend_horse",
            "sit_river", "watch_sunset", "campfire", "play_music",
            "tend_garden", "pick_fruit", "gather_mushrooms", "tend_animals",
            "weave_basket", "sweep_square", "carry_supplies", "wash_laundry",
            "tell_story", "skip_stones",
        ]
        if int(data.get("herbs") or 0) > 0 or int(data.get("water") or 0) > 0:
            options.append("brew_tea")
        trade = profile["trade"].lower()
        if "vendor" in trade or "baker" in trade:
            options.append("bake")
        if profile["settlement"] == "Mill Hill":
            options.append("mill_grain")
        if profile["settlement"] == "Bell Square":
            options.extend(["carpentry", "blacksmith", "guard"])
        else:
            if "visit_well" in options:
                options.remove("visit_well")
        if "bell" in who or "orchard" in who:
            options.append("boat")

        if peer:
            options.extend(["trade", "fight", "gossip", "befriend", "help", "share_food", "talk", "argue", "wave", "leave"])
        if data.get("walking"):
            options = [a for a in options if a in ("wave", "talk", "argue", "leave", "wait", "return", "reconsider")]
        if data.get("sheltered"):
            options = [a for a in options if a in ("home", "sleep", "eat", "drink", "rest", "wait", "watch", "stretch", "talk", "wave", "argue", "return", "campfire", "brew_tea", "weave_basket", "tend_animals")]

        # Strict perception rule: only offer intervene/avoid if NPC actually witnessed a fight
        witness = bool(data.get("witness")) or bool(perception.get("witnessed_fight_between"))
        if witness:
            options.extend(["avoid", "intervene"])
        if data.get("food", 1) <= 0:
            unavailable = {"eat", "help", "share_food"}
            if data.get("bread_stock", 0) <= 0:
                unavailable.add("trade")
            options = [a for a in options if a not in unavailable]
        if data.get("raw", 1) <= 0:
            options = [a for a in options if a != "cook"]
        if data.get("inside"):
            options = ["return", "sleep", "rest", "wait", "drink"] + (["eat"] if data.get("food", 0) > 0 else [])

        # Resident-to-resident encounters spark spontaneous conversations. When a visible,
        # free neighbor is nearby and nothing urgent is happening, keep the choice social
        # so the model picks talk/argue/gossip instead of wandering off alone.
        if peer and "talk" in options and self._calm_enough_for_social(data, perception):
            social = [a for a in ("talk", "argue", "gossip") if a in options]
            if social:
                options = social

        # Personality gate for fighting (anger vs kindness + low trust)
        trust = int(state.get("trust", {}).get(peer, 0)) if peer else 0
        anger = float(state.get("traits", {}).get("anger", 0.4))
        if "fight" in options and trust > (-5 if anger >= 0.5 else -20):
            options.remove("fight")

        # Anti-repetition: nudge out the single action repeated 3 times in a row unless essential
        recent = state.get("recent_actions", [])
        if len(recent) >= 3 and len(set(recent[-3:])) == 1 and recent[-1] not in ("sleep", "shelter", "eat", "drink", "wait"):
            if recent[-1] in options and len(options) > 3:
                options.remove(recent[-1])
        return list(dict.fromkeys(options))

    async def travel_decision(self, data: dict, emit: EventCallback) -> None:
        """Use the same bounded model pool as residents without assigning homes to visitors."""
        roles = {"road_0":"a courier who values punctuality",
                 "road_1":"a herbalist who enjoys quiet rest stops",
                 "road_2":"a wool merchant returning from the mill",
                 "road_3":"a scout checking crossings during bad weather"}
        who = data.get("npc_id")
        if who not in roles:
            return
        if who in self._active_npcs or self._slot_pool.empty():
            await emit({"type":"travel_choice","npc_id":who,"request":data.get("request"),"action":"retry"})
            return
        self._active_npcs.add(who)
        slot = self._slot_pool.get_nowait()
        try:
            options = ["stroll","return","rest"]
            context = {k:data.get(k) for k in ("hour","weather","waypoint","previous","legs","fatigue")}
            choice, latency = await self.llm.generate_turn([
                {"role":"system","content":f"You are {roles[who]}. At a trail junction decide to stroll forward, return along the previous leg, or rest. Avoid repeated reversals. Respond with a short travel intention."},
                {"role":"user","content":str(context)}], choices=options)
            if choice.action in options:
                await emit({"type":"travel_choice","npc_id":who,"request":data.get("request"),
                            "action":choice.action,"reason":choice.memory_note,"latency_ms":latency})
        except Exception:
            logging.getLogger(__name__).exception("Travel decision unavailable for %s", who)
        finally:
            self._slot_pool.put_nowait(slot)
            self._active_npcs.discard(who)

    async def consider(self, data: dict, emit: EventCallback) -> None:
        """Autonomous decision-making with anti-repetition, multi-step goals, perception isolation, and zero phantom memory."""
        needs = data.get("needs") or {}
        merged = {**data, **{k: v for k, v in needs.items() if k in (
            "hunger", "thirst", "fatigue", "stress", "safety", "social", "warmth",
            "raw", "food", "coins", "inside", "witness", "bread", "bread_stock", "bread_price", "grain_stock", "flour_stock", "debt",
            "wheat", "flour", "fish", "meat", "herbs", "wood", "water",
        )}}
        who = merged.get("npc_id")
        if who not in self.profiles:
            return
        if who in self._active_npcs or self._slot_pool.empty():
            self.dedup_skipped += 1
            return

        req_id = str(merged.get("request") or uuid.uuid4().hex[:10])
        self._latest_request[who] = req_id
        peer = merged.get("peer")
        if peer not in self.profiles or peer == who or peer in self._active_npcs:
            peer = None

        self._active_npcs.add(who)
        slot = self._slot_pool.get_nowait()
        try:
            profile = self.profiles[who]
            state = self.memory.load(who)
            nearby = self.profiles[peer]["name"] if peer else "nobody"
            perception = merged.get("perception") or {}

            # Strict perception filter: drop peer if Unity sent a perception snapshot excluding them
            if peer and perception.get("visible_npcs") and self.profiles[peer]["name"] not in perception["visible_npcs"] and peer not in perception["visible_npcs"]:
                if not merged.get("peer_override"):
                    peer = None
                    nearby = "nobody"

            memories = self.memory.retrieve(who, f"{nearby} {profile['trade']} {merged.get('weather', '')}", top_k=4)
            options = self._compute_options(who, peer, merged, state)
            trust = int(state.get("trust", {}).get(peer, 0)) if peer else 0
            hour = float(merged.get("hour", 12.0))
            period = "morning" if 5 <= hour < 11 else "midday" if 11 <= hour < 16 else "evening" if 16 <= hour < 21 else "night"

            opportunities = []
            if merged.get("bread_stock", 10) < 4:
                if merged.get("flour_stock", 0) > 0 and "bake" in options:
                    opportunities.append("bread is scarce and there is flour to bake")
                elif merged.get("grain_stock", 0) > 0 and "mill_grain" in options:
                    opportunities.append("mill stored grain to supply the bakery")
                elif "farm" in options:
                    opportunities.append("grain is needed to replenish the bakery")
            if merged.get("hunger", 0) >= 55:
                opportunities.append("hungry: eat, cook, fish, farm, or buy food")
            if merged.get("thirst", 0) >= 55:
                opportunities.append("thirsty: brew tea, drink, or fetch water")
            if float(merged.get("stress") or 0) >= 45 and int(merged.get("herbs") or 0) > 0:
                opportunities.append("stressed: brew herbal tea or take a riverside break")
            if merged.get("fatigue", 0) >= 70 or period == "night":
                opportunities.append("tired: go home and sleep")
            if merged.get("warmth", 70) < 35:
                opportunities.append("cold: light campfire or go indoors")
            if merged.get("social", 50) < 30 and peer:
                opportunities.append(f"lonely: talk, befriend, share_food, or gossip with {nearby}")
            if peer:
                opportunities.append(f"near {nearby} (trust {trust}): talk, trade, help, gossip, argue, or share_food")
            if perception.get("hazards"):
                opportunities.append(f"hazard nearby ({', '.join(perception['hazards'][:2])}): shelter, flee, or inspect")
            if perception.get("witnessed_fight_between") or merged.get("witness"):
                opportunities.append("fight witnessed: intervene or avoid")
            if not opportunities:
                opportunities.append("calm time: pursue your life goal, tend_garden, pick_fruit, tend_animals, brew_tea, weave_basket, sweep_square, tell_story, skip_stones, craft, farm, fish, or relax")

            messages = build_intention_messages(
                profile=profile,
                state=state,
                memories=memories,
                options=options,
                data=merged,
                peer_name=nearby,
                trust=trust,
                period=period,
                opportunities=opportunities,
            )

            t0 = time.perf_counter()
            try:
                choice, latency_ms = await self.llm.generate_turn(messages, choices=options)
            except Exception as exc:
                self.fallback_intentions += 1
                latency_ms = (time.perf_counter() - t0) * 1000.0
                logging.getLogger(__name__).warning(
                    "Intention fallback for %s (%s): %s", who, type(exc).__name__, exc
                )
                choice = self._fallback_intention(who, peer, options, merged, nearby)
            # Cancel stale decision if a newer request replaced this NPC's turn while inferring
            if self._latest_request.get(who) != req_id:
                self.stale_canceled += 1
                return
            if choice.action not in options:
                return

            goal_text = choice.short_term_goal or choice.memory_note
            self.memory.remember_plan(who, period, goal_text)
            if choice.plan_steps or choice.short_term_goal:
                self.memory.set_goal_chain(
                    npc_id=who,
                    short_term=goal_text,
                    long_term=choice.long_term_goal or state.get("life_goal", ""),
                    steps=choice.plan_steps or [choice.action],
                    reason=choice.reason or choice.memory_note,
                )
            # CRITICAL FIX: do NOT append unexecuted intention into factual memories!
            # Store transiently in pending_intentions until Unity confirms via action_outcome.
            self.memory.record_pending_intention(
                npc_id=who,
                request_id=req_id,
                action=choice.action,
                reason=choice.reason or choice.memory_note,
                priority=choice.priority,
                steps=choice.plan_steps or [choice.action],
            )
            self.total_intentions += 1
            self._log_event("intention", f"{profile['name']} intends {choice.action}", who, latency_ms)
            await emit({
                "type": "intention",
                "npc_id": who,
                "peer": peer,
                "action": choice.action,
                "reason": choice.reason or choice.memory_note,
                "short_term_goal": goal_text,
                "long_term_goal": choice.long_term_goal or state.get("life_goal", ""),
                "plan_steps": choice.plan_steps or [choice.action],
                "priority": round(float(choice.priority), 2),
                "abort_current": bool(choice.abort_current),
                "request": req_id,
                "latency_ms": round(latency_ms, 1),
            })
        except Exception:
            logging.getLogger(__name__).exception("No intention for %s", who)
        finally:
            self._active_npcs.discard(who)
            self._slot_pool.put_nowait(slot)
            await emit({"type": "considered", "npc_id": who, "request": req_id})

    def report_action_outcome(self, report: ActionOutcomeReport) -> dict | None:
        """Persists ONLY actions that actually executed/failed/aborted, plus optional witness observations."""
        if report.npc_id not in self.profiles:
            return None
        updated = self.memory.confirm_outcome(
            npc_id=report.npc_id,
            action=report.action,
            status=report.status,
            detail=report.detail,
            request_id=report.request_id,
            partner_id=report.partner_id,
            location=report.location,
            valence=report.valence,
            importance=report.importance,
            emotion=report.emotion,
            mood_delta=report.mood_delta,
            lesson=report.lesson,
            trait_shifts=report.trait_shifts,
        )
        # Witnesses record direct observation (strictly only listed witnesses!)
        actor_name = self.profiles[report.npc_id]["name"]
        for wit in report.witnesses:
            if wit in self.profiles and wit != report.npc_id:
                self.memory.append_memory(
                    npc_id=wit,
                    text=f"Saw {actor_name}: {report.detail or f'{report.status} {report.action}'}.",
                    emotion="curious" if report.status == "completed" else "wary",
                    action=report.action,
                    location=report.location,
                    mood_delta=0,
                    partner_id=report.npc_id,
                    source="direct_observation",
                    source_type="direct_observation",
                    confidence=1.0,
                    importance=min(0.8, max(0.3, report.importance)),
                    valence=report.valence * 0.6,
                    origin_npc=report.npc_id,
                )
        self._log_event("outcome", f"{actor_name}: {report.status} {report.action}", report.npc_id)
        return updated

    async def run_conversation(
        self,
        npc_a: str,
        npc_b: str,
        event_desc: str,
        world_context: dict,
        turns: int | None = None,
        emit: EventCallback | None = None,
        participants: list[str] | None = None,
    ) -> dict:
        """Runs 2-person OR group (3+) natural conversations with shared destination convergence."""
        group = list(dict.fromkeys(participants or [npc_a, npc_b]))
        group = [gid for gid in group if gid in self.profiles]
        if len(group) < 2:
            return {"conversation_id": "", "participants": group, "lines": [], "outcome": None}

        n_turns = max(1, min(self.max_turns, int(turns or max(self.default_turns, len(group)))))
        conv_id = f"conv_{uuid.uuid4().hex[:8]}"
        for gid in group:
            self._active_npcs.add(gid)
        self.active_conversations += 1

        if emit is not None:
            await emit({
                "type": "conversation_started",
                "conversation_id": conv_id,
                "participants": group,
                "settlement": self.profiles[group[0]]["settlement"],
                "event": event_desc,
            })

        lines: list[dict] = []
        last_line = ""
        outcome_payload: dict | None = None
        try:
            for i in range(n_turns):
                speaker_id = group[i % len(group)]
                partner_id = group[(i + 1) % len(group)]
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

            latest_by_npc: dict[str, dict] = {}
            total_mood_shift = 0
            for ln in lines:
                latest_by_npc[ln["npc_id"]] = ln
                total_mood_shift += int(ln.get("mood_delta", 0))

            directives: list[MovementDirective] = []
            plan_parts: list[str] = []
            parsed_dirs: dict[str, MovementDirective] = {}
            for pid in group:
                ln = latest_by_npc.get(pid)
                if ln and ln.get("directive"):
                    parsed_dirs[pid] = MovementDirective.model_validate(ln["directive"])

            # Clean leader/follower convergence for pairwise chats (no cross-swap or deadlock)
            if len(group) == 2:
                da, db = parsed_dirs.get(group[0]), parsed_dirs.get(group[1])
                if da and db and da.follow_npc_id == group[1] and db.follow_npc_id == group[0]:
                    safe_locs = {"awning", "home", "well", "square"}
                    if da.target_location in safe_locs and db.target_location not in safe_locs:
                        shared_loc = da.target_location
                    elif db.target_location in safe_locs and da.target_location not in safe_locs:
                        shared_loc = db.target_location
                    else:
                        lead = db if db.urgency > da.urgency else da
                        other = da if lead is db else db
                        shared_loc = lead.target_location if lead.target_location != "stay" else other.target_location
                    da.target_location = shared_loc
                    db.target_location = shared_loc
                    if db.urgency > da.urgency:
                        db.follow_npc_id = None
                    else:
                        da.follow_npc_id = None
                elif da and db and da.follow_npc_id == group[1] and db.target_location != "stay":
                    da.target_location = db.target_location
                elif da and db and db.follow_npc_id == group[0] and da.target_location != "stay":
                    db.target_location = da.target_location

            for pid in group:
                d = parsed_dirs.get(pid)
                if not d:
                    continue
                directives.append(d)
                plan_parts.append(f"{self.profiles[pid]['name']}: {d.action}->{d.target_location} ({d.speed_mode})")

            outcome = ConversationOutcomeEvent(
                conversation_id=conv_id,
                settlement=self.profiles[group[0]]["settlement"],
                participants=group,
                agreed_plan="; ".join(plan_parts),
                mood_shift=total_mood_shift,
                event_context=event_desc,
                directives=directives,
            )
            outcome_payload = outcome.model_dump()

            if outcome.agreed_plan:
                for pid in group:
                    self.memory.append_memory(
                        npc_id=pid,
                        text=f"Agreed plan: {outcome.agreed_plan}",
                        emotion="calm",
                        action=latest_by_npc[pid]["action"] if pid in latest_by_npc else "talk",
                        location=latest_by_npc[pid]["target_location"] if pid in latest_by_npc else "stay",
                        mood_delta=0,
                        source="outcome",
                        source_type="outcome",
                        confidence=1.0,
                        importance=0.55,
                    )

            if emit is not None:
                await emit(outcome_payload)
        finally:
            for gid in group:
                self._active_npcs.discard(gid)
            self.active_conversations = max(0, self.active_conversations - 1)
            if emit is not None:
                await emit({
                    "type": "conversation_ended",
                    "conversation_id": conv_id,
                    "turns": len(lines),
                })

        return {
            "conversation_id": conv_id,
            "participants": group,
            "lines": lines,
            "outcome": outcome_payload,
        }

    async def dispatch_world_event(
        self,
        payload: WorldEventPayload,
        emit: EventCallback | None = None,
    ) -> dict:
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
            return {"event": event_desc, "conversations": [], "skipped": "All eligible NPCs busy, unperceived, or on cooldown"}

        tasks = [
            self.run_conversation(a, b, event_desc, world_ctx, turns=payload.turns, emit=emit)
            for a, b in pairs
        ]
        results = await asyncio.gather(*tasks)
        return {"event": event_desc, "pairs": [list(p) for p in pairs], "conversations": results}
