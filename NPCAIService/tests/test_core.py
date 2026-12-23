"""Fast unit tests for 12 resident profiles, memory store, prefix caching, scheduler slots, and circuit breaker."""

from __future__ import annotations

import asyncio
from pathlib import Path
from typing import get_args

from engine.llm_client import CircuitBreaker, LLMClient
from engine.memory_store import NPCMemoryStore
from engine.prompt_builder import INVARIANT_SYSTEM_PREFIX, INTENTION_SYSTEM_PREFIX, build_intention_messages, build_npc_messages, clamp_bubble_line
from engine.schemas import ALL_ACTIONS, NPC_TURN_JSON_SCHEMA, ActionType, NPCTurnDecision, WorldEventPayload
from engine.scheduler import ParallelConversationScheduler
from server import build_embedder, load_config, load_profiles

EXPANDED_ACTIVITIES = [
    "tend_garden", "pick_fruit", "gather_mushrooms", "tend_animals", "brew_tea",
    "weave_basket", "sweep_square", "carry_supplies", "wash_laundry", "tell_story", "skip_stones",
]


def test_12_resident_profiles_match_valley_hamlets() -> None:
    profiles = load_profiles()
    assert len(profiles) == 12
    ids = [p["npc_id"] for p in profiles]
    assert len(set(ids)) == 12
    counts = {}
    for p in profiles:
        counts[p["settlement"]] = counts.get(p["settlement"], 0) + 1
    assert counts == {"Bell Square": 6, "Orchard End": 3, "Mill Hill": 3}


def test_memory_persistence_and_retrieval(tmp_path: Path) -> None:
    cfg = load_config()
    profiles = load_profiles()
    embedder = build_embedder(cfg)
    store = NPCMemoryStore(profiles, tmp_path / "mem", max_memories=10, embedder=embedder)

    store.append_memory("bell_vendor_1", "Jakob dropped a crate of red apples in the heavy rain.", emotion="annoyed", action="shelter", location="awning", mood_delta=-10, partner_id="bell_porter_1")
    store.append_memory("bell_vendor_1", "Green aurora shimmered brightly over the bell tower last night.", emotion="happy", action="gather", location="square", mood_delta=12)

    hits = store.retrieve("bell_vendor_1", "northern lights aurora sky", top_k=2)
    assert any("aurora" in h.lower() for h in hits)

    # Confirm separate file persistence & isolation between NPCs
    other = store.load("mill_vendor_1")
    assert all("aurora" not in m["text"].lower() for m in other["memories"])

    # Confirm mood & trust persisted on disk
    loaded = store.load("bell_vendor_1")
    assert loaded["mood_score"] == 2
    assert loaded["trust"]["bell_porter_1"] == -1


def test_prompt_prefix_invariant_for_kv_cache() -> None:
    profiles = load_profiles()
    m1 = build_npc_messages(profiles[0], profiles[1], {"mood_score": 0}, ["mem A"], "Rain starts", {"weather": "HeavyRain"})
    m2 = build_npc_messages(profiles[9], profiles[10], {"mood_score": -15}, ["mem B"], "High wind", {"weather": "Windy"})
    assert m1[0]["content"] == INVARIANT_SYSTEM_PREFIX
    assert m2[0]["content"] == INVARIANT_SYSTEM_PREFIX
    assert len(clamp_bubble_line("word " * 30, max_words=12).split()) == 12


def test_circuit_breaker_transitions() -> None:
    cb = CircuitBreaker(failure_threshold=2, reset_sec=5.0)
    assert cb.allow(now=0.0)
    cb.record_failure(now=1.0)
    assert cb.allow(now=2.0)
    cb.record_failure(now=3.0)
    assert not cb.allow(now=4.0)
    assert cb.allow(now=9.0)  # half-open probe
    cb.record_success()
    assert cb.allow(now=9.5)


class FakeParallelLLM(LLMClient):
    def __init__(self, delay_sec: float = 0.08) -> None:
        super().__init__({"max_parallel_slots": 3})
        self.delay_sec = delay_sec
        self.in_flight = 0
        self.peak_in_flight = 0

    async def generate_turn(self, messages: list[dict]) -> tuple[NPCTurnDecision, float]:
        self.in_flight += 1
        self.peak_in_flight = max(self.peak_in_flight, self.in_flight)
        try:
            await asyncio.sleep(self.delay_sec)
            return NPCTurnDecision(
                say="Quick, get the apples under cover before the rain hits!",
                emotion="urgent",
                action="shelter",
                target_location="awning",
                speed_mode="run",
                gesture="carry",
                stay_with_partner=True,
                urgency=0.88,
                mood_delta=-6,
                memory_note="Moved apples beneath awning as rain started.",
            ), self.delay_sec * 1000.0
        finally:
            self.in_flight -= 1


def test_scheduler_runs_3_settlements_in_parallel(tmp_path: Path) -> None:
    async def _run() -> None:
        cfg = load_config()
        profiles = load_profiles()
        store = NPCMemoryStore(profiles, tmp_path / "mem")
        fake = FakeParallelLLM(delay_sec=0.08)
        sched = ParallelConversationScheduler(profiles, store, fake, cfg)
        try:
            res = await sched.dispatch_world_event(WorldEventPayload(event="Sudden storm hits valley", weather="Thunderstorm", turns=2))
            assert len(res["conversations"]) == 3
            sched.npc_cooldown_sec = 0
            following = sched.pick_pairs_for_event(WorldEventPayload(event="Second visit"))
            assert following[0][0] == "bell_buyer_1"
            assert "orchard_buyer_1" in following[1]
            assert "mill_buyer_1" in following[2]
            assert fake.peak_in_flight == 3  # All 3 settlements executed concurrently!
            used_slots = {ln["slot_id"] for conv in res["conversations"] for ln in conv["lines"]}
            assert used_slots == {0, 1, 2}
            for conv in res["conversations"]:
                outcome = conv["outcome"]
                assert outcome["type"] == "conversation_outcome"
                assert len(outcome["directives"]) == 2
                assert outcome["agreed_plan"]
                for d in outcome["directives"]:
                    assert d["free_steering"] is True
                    assert d["speed_mode"] == "run"
                    assert d["gesture"] == "carry"
                # Exactly one leads and one follows (no mutual follow deadlock or target swap!)
                follows = [d["follow_npc_id"] for d in outcome["directives"] if d["follow_npc_id"] is not None]
                assert len(follows) == 1
                assert len({d["target_location"] for d in outcome["directives"]}) == 1
            # Confirm agreed plan persisted to both NPC memories
            m_a = store.load("bell_vendor_1")
            assert any("Agreed plan:" in m["text"] for m in m_a["memories"])
        finally:
            await fake.aclose()
    asyncio.run(_run())


def test_scheduler_fallback_when_llm_offline(tmp_path: Path) -> None:
    async def _run() -> None:
        cfg = load_config()
        cfg["llm"]["base_url"] = "http://127.0.0.1:19999"  # guaranteed closed port
        cfg["llm"]["timeout_sec"] = 0.5
        profiles = load_profiles()
        store = NPCMemoryStore(profiles, tmp_path / "mem")
        llm = LLMClient(cfg["llm"])
        sched = ParallelConversationScheduler(profiles, store, llm, cfg)
        try:
            evt = await sched.run_turn(
                "bell_vendor_1", "bell_porter_1", "Thunderstorm struck!", {"weather": "Thunderstorm"}, "c1", 0
            )
            assert evt.used_fallback is True
            assert evt.action == "shelter"
            assert evt.target_location == "awning"
        finally:
            await llm.aclose()
    asyncio.run(_run())

def test_consider_falls_back_to_talk_with_peer_when_llm_offline(tmp_path: Path) -> None:
    async def _run() -> None:
        cfg = load_config()
        cfg["llm"]["base_url"] = "http://127.0.0.1:19999"  # guaranteed closed port
        cfg["llm"]["timeout_sec"] = 0.3
        profiles = load_profiles()
        store = NPCMemoryStore(profiles, tmp_path / "mem")
        llm = LLMClient(cfg["llm"])
        sched = ParallelConversationScheduler(profiles, store, llm, cfg)
        events = []

        async def emit(event):
            events.append(event)

        try:
            await sched.consider({
                "npc_id": "bell_vendor_1",
                "peer": "bell_porter_1",
                "request": "req-1",
                "needs": {"social": 20, "food": 2},
                "perception": {"visible_npcs": ["bell_porter_1"]},
                "hour": 12.0,
                "weather": "Clear",
            }, emit)
            intention = next(e for e in events if e["type"] == "intention")
            assert intention["action"] == "talk"
            assert intention["peer"] == "bell_porter_1"
            assert intention["request"] == "req-1"
            assert sched.stats()["total_intentions"] == 1
            assert sched.stats()["fallback_intentions"] == 1
            assert not sched.stats()["active_npcs"]

            events.clear()
            await sched.consider({"npc_id": "bell_vendor_1", "request": "req-2"}, emit)
            solo = next(e for e in events if e["type"] == "intention")
            assert solo["action"] == "wait"
            assert solo["peer"] is None

            events.clear()
            result = await sched.run_conversation(
                "bell_vendor_1", "bell_porter_1", "Share news about the weather.",
                {"weather": "Clear"}, turns=2, emit=emit,
            )
            lines = [e for e in events if e["type"] == "npc_line"]
            assert len(lines) == 2
            assert all(e["used_fallback"] is True for e in lines)
            assert events[-1]["type"] == "conversation_ended"
            assert result["outcome"] is not None
        finally:
            await llm.aclose()

    asyncio.run(_run())


def test_consider_peer_focuses_social_choices(tmp_path: Path) -> None:
    seen = []

    class Recorder:
        async def generate_turn(self, messages, choices=None):
            seen.append(list(choices or []))
            if choices:
                action = "eat" if "eat" in choices else ("talk" if "talk" in choices else "wait")
                return NPCTurnDecision(action=action, memory_note="Respond to the moment."), 1
            return NPCTurnDecision(action="leave", say="I must go."), 1

    async def run() -> None:
        profiles = load_profiles()
        sched = ParallelConversationScheduler(
            profiles, NPCMemoryStore(profiles, tmp_path / "mem"), Recorder(), load_config()
        )
        events = []

        async def emit(event):
            events.append(event)

        await sched.consider({
            "npc_id": "bell_vendor_1",
            "peer": "bell_porter_1",
            "request": "social-1",
            "needs": {"social": 55, "hunger": 20, "thirst": 20, "fatigue": 20, "warmth": 70},
            "perception": {"visible_npcs": ["bell_porter_1"]},
            "hour": 12.0,
            "weather": "Clear",
        }, emit)
        assert set(seen[0]) <= {"talk", "argue", "gossip"}
        assert "talk" in seen[0]
        assert events[0]["action"] == "talk" and events[0]["peer"] == "bell_porter_1"

        events.clear()
        await sched.consider({
            "npc_id": "bell_vendor_1",
            "peer": "bell_porter_1",
            "request": "urgent-1",
            "needs": {"social": 55, "hunger": 90, "thirst": 20, "fatigue": 20, "warmth": 70},
            "perception": {"visible_npcs": ["bell_porter_1"]},
            "hour": 12.0,
            "weather": "Clear",
        }, emit)
        assert "eat" in seen[1] and "farm" in seen[1]
        assert events[0]["action"] == "eat"

    asyncio.run(run())


def test_intentions_and_ending_a_chat(tmp_path: Path) -> None:
    class Decider:
        async def generate_turn(self, messages, choices=None):
            if choices is not None:
                assert "talk" not in choices
                assert "fish" in choices and "wait" in choices
                return NPCTurnDecision(action="wait", memory_note="I may wait."), 1
            return NPCTurnDecision(action="leave", say="I've got to go."), 1

    async def run():
        profiles = load_profiles()
        sched = ParallelConversationScheduler(profiles, NPCMemoryStore(profiles, tmp_path / "mem"),
                                              Decider(), load_config())
        events = []
        async def emit(event):
            events.append(event)
        await sched.consider({"npc_id":"bell_vendor_1","request":"q"}, emit)
        assert events[0]["action"] == "wait" and events[0]["request"] == "q"
        assert not sched.stats()["active_npcs"]
        await sched.run_conversation("bell_vendor_1", "bell_porter_1", "Chat", {}, turns=4, emit=emit)
        assert len([e for e in events if e["type"] == "npc_line"]) == 1
        assert events[-1]["type"] == "conversation_ended"
    asyncio.run(run())

def test_ties_rumour_and_plan_persist(tmp_path):
    directory = tmp_path / "households"
    store = NPCMemoryStore(load_profiles(), directory)
    a,b = "bell_vendor_1","bell_porter_1"
    store.encounter(a,b,"befriend")
    store.encounter(a,b,"fight")
    assert store.load(b)["trust"][a] == -10
    store.append_memory(a,"Miller lost his hat.")
    store.encounter(a,b,"gossip")
    store.remember_plan(a,"morning","Plant wheat")
    copy = NPCMemoryStore(load_profiles(), directory)
    assert copy.load(a)["day_plan"]["goal"] == "Plant wheat"
    assert copy.load(a)["trust"][b] == -8
    assert "hat" in copy.load(b)["memories"][-1]["text"]

def test_travel_decision_is_scoped_and_releases_slot(tmp_path):
    class Pilot:
        async def generate_turn(self, messages, choices):
            assert choices == ["stroll", "return", "rest"]
            return NPCTurnDecision(action="return"), 10

    async def run():
        profiles = load_profiles()
        scheduler = ParallelConversationScheduler(profiles, NPCMemoryStore(profiles, tmp_path), Pilot(), load_config())
        results = []
        async def emit(data):
            results.append(data)
        for actor in ["road_0", "road_1", "road_2", "road_3", "unknown"]:
            await scheduler.travel_decision({"npc_id":actor,"request":actor},emit)
        assert len(results) == 4
        assert all(r["request"] == r["npc_id"] and r["action"] == "return" for r in results)
        assert not scheduler.stats()["active_npcs"]
        assert scheduler.stats()["free_slots"] == scheduler.max_slots
    asyncio.run(run())


def test_expanded_activity_schema_matches_prompt_and_decision_model() -> None:
    assert set(EXPANDED_ACTIVITIES) <= set(ALL_ACTIONS)
    assert set(EXPANDED_ACTIVITIES) <= set(get_args(ActionType))
    schema_actions = set(NPC_TURN_JSON_SCHEMA["properties"]["action"]["enum"])
    assert set(EXPANDED_ACTIVITIES) <= schema_actions
    for action in EXPANDED_ACTIVITIES:
        decision = NPCTurnDecision(action=action, memory_note=f"Try {action}.")
        assert decision.action == action
        assert action in INVARIANT_SYSTEM_PREFIX
    assert "garden, orchard, animal, tea, craft" in INTENTION_SYSTEM_PREFIX


def test_expanded_activities_are_offered_gated_and_selectable(tmp_path: Path) -> None:
    profiles = load_profiles()
    scheduler = ParallelConversationScheduler(
        profiles, NPCMemoryStore(profiles, tmp_path / "mem"), object(), load_config()
    )
    baseline = {
        "hunger": 20, "thirst": 20, "fatigue": 15, "stress": 15, "social": 60,
        "herbs": 1, "wood": 1, "water": 1, "meat": 0, "weather": "Clear", "hour": 12.0,
    }
    state = {"traits": {}, "recent_actions": []}
    options = scheduler._compute_options("bell_vendor_1", None, baseline, state)
    assert set(EXPANDED_ACTIVITIES) <= set(options)

    dry = dict(baseline, herbs=0, water=0)
    dry_options = scheduler._compute_options("bell_vendor_1", None, dry, state)
    assert "brew_tea" not in dry_options
    assert set(EXPANDED_ACTIVITIES) - {"brew_tea"} <= set(dry_options)

    social = scheduler._compute_options("bell_vendor_1", "bell_porter_1", baseline, state)
    assert set(social) <= {"talk", "argue", "gossip"}

    prompt = build_intention_messages(
        profiles[0], state, [], options, baseline, "nobody", 0, "midday",
        ["calm time: vary chores and crafts"],
    )
    assert "herbs=1, wood=1, water=1" in prompt[1]["content"]
    assert "tend_garden" in prompt[1]["content"] and "skip_stones" in prompt[1]["content"]


def test_consider_accepts_each_expanded_activity_intention(tmp_path: Path) -> None:
    class Chooser:
        def __init__(self):
            self.action = "pick_fruit"

        async def generate_turn(self, messages, choices=None):
            assert self.action in choices
            return NPCTurnDecision(action=self.action, memory_note=f"Chose {self.action}."), 1.0

    async def run() -> None:
        profiles = load_profiles()
        chooser = Chooser()
        scheduler = ParallelConversationScheduler(
            profiles, NPCMemoryStore(profiles, tmp_path / "mem"), chooser, load_config()
        )
        for index, action in enumerate(EXPANDED_ACTIVITIES):
            chooser.action = action
            events = []

            async def emit(event):
                events.append(event)

            await scheduler.consider({
                "npc_id": "bell_vendor_1",
                "request": f"expanded-{index}",
                "needs": {"hunger": 20, "thirst": 20, "fatigue": 15, "social": 55, "herbs": 1, "wood": 1, "water": 1},
                "hour": 12.0,
                "weather": "Clear",
            }, emit)
            intention = next(e for e in events if e["type"] == "intention")
            assert intention["action"] == action
            assert intention["request"] == f"expanded-{index}"
        assert scheduler.stats()["total_intentions"] == len(EXPANDED_ACTIVITIES)
        assert scheduler.stats()["fallback_intentions"] == 0

    asyncio.run(run())
