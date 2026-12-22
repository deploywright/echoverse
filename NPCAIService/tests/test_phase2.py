"""Phase 2 tests: deep personality, trait drift, forgetting, rumor provenance, perception isolation, outcomes, group chats, snapshots."""

from __future__ import annotations

import asyncio
from pathlib import Path
from fastapi.testclient import TestClient

from engine.memory_store import NPCMemoryStore, mutate_rumor
from engine.schemas import ActionOutcomeReport, NPCTurnDecision, TRAIT_KEYS, WorldEventPayload
from engine.scheduler import ParallelConversationScheduler
from server import create_app, load_config, load_profiles


def test_deep_personality_traits_and_drift(tmp_path: Path) -> None:
    profiles = load_profiles()
    for p in profiles:
        assert "traits" in p
        for k in TRAIT_KEYS:
            assert 0.0 <= p["traits"][k] <= 1.0
        assert p.get("beliefs") and p.get("fears") and p.get("interests") and p.get("life_goal")
        assert p.get("home_id") and p.get("gender") in ("male", "female")

    store = NPCMemoryStore(profiles, tmp_path / "mem")
    before = store.load("bell_porter_1")["traits"]["bravery"]
    after = store.apply_trait_drift("bell_porter_1", "bravery", 0.05, "saved neighbor")
    assert round(after - before, 3) == 0.05
    # Clamping prevents sudden personality teleportation
    capped = store.apply_trait_drift("bell_porter_1", "bravery", 0.99, "huge jump")
    assert round(capped - after, 3) == 0.08


def test_forgetting_keeps_important_and_lessons(tmp_path: Path) -> None:
    profiles = load_profiles()
    store = NPCMemoryStore(profiles, tmp_path / "mem", max_memories=10)
    store.append_memory("bell_vendor_1", "A critical lesson about wet ladders.", emotion="wary", source="lesson", source_type="lesson", importance=0.95, valence=-0.8)
    for i in range(15):
        store.append_memory("bell_vendor_1", f"Trivial dust sweep #{i}", emotion="calm", source="direct_observation", importance=0.1, valence=0.0)
    dropped = store.prune_and_decay("bell_vendor_1")
    texts = [m["text"] for m in store.load("bell_vendor_1")["memories"]]
    assert dropped >= 0
    assert len(texts) <= 10
    assert any("critical lesson" in t for t in texts)


def test_rumor_provenance_and_mutation(tmp_path: Path) -> None:
    profiles = load_profiles()
    store = NPCMemoryStore(profiles, tmp_path / "mem")
    store.append_memory("bell_vendor_1", "Jakob lost an apple near the well.", source="direct_observation", importance=0.6)
    store.encounter("bell_vendor_1", "bell_buyer_1", "gossip")
    rumor_mem = store.load("bell_buyer_1")["memories"][-1]
    assert rumor_mem["source_type"] == "rumor"
    assert rumor_mem["hop_count"] == 1
    assert 0.15 <= rumor_mem["confidence"] <= 0.95
    # Pass again -> hop 2 mutates wording
    store.encounter("bell_buyer_1", "bell_vendor_2", "gossip")
    hop2 = store.load("bell_vendor_2")["memories"][-1]
    assert hop2["hop_count"] == 2
    assert "RUMOR" in store.retrieve("bell_vendor_2", "apple well", top_k=4)[-1]
    assert mutate_rumor("Saw a small disagreement by the gate", 3).startswith("They say")


def test_unexecuted_intention_never_logged_as_fact(tmp_path: Path) -> None:
    class GoalDecider:
        async def generate_turn(self, messages, choices=None):
            return NPCTurnDecision(
                action="fish",
                short_term_goal="Catch dinner at the river",
                plan_steps=["fish", "cook", "share_food"],
                priority=0.82,
                abort_current=True,
                reason="Hungry and river is calm",
                memory_note="I plan to catch a trout.",
            ), 5.0

    async def _run() -> None:
        profiles = load_profiles()
        store = NPCMemoryStore(profiles, tmp_path / "mem")
        sched = ParallelConversationScheduler(profiles, store, GoalDecider(), load_config())
        events = []

        async def emit(ev):
            events.append(ev)

        await sched.consider({"npc_id": "bell_vendor_1", "request": "req1", "hunger": 72}, emit)
        st_before = store.load("bell_vendor_1")
        # Crucial invariant: intention MUST NOT be in factual memories yet!
        assert all("trout" not in m["text"].lower() and "considered" not in m["text"].lower() for m in st_before["memories"])
        assert "req1" in st_before["pending_intentions"]
        assert st_before["goals"]["steps"] == ["fish", "cook", "share_food"]

        # Now Unity reports actual completion with witness
        sched.report_action_outcome(ActionOutcomeReport(
            npc_id="bell_vendor_1",
            request_id="req1",
            action="fish",
            status="completed",
            detail="Caught a river trout.",
            location="river",
            valence=0.7,
            importance=0.65,
            witnesses=["bell_porter_1"],
        ))
        st_after = store.load("bell_vendor_1")
        assert "req1" not in st_after["pending_intentions"]
        assert any("Caught a river trout" in m["text"] for m in st_after["memories"])
        assert st_after["goals"]["step_index"] == 1
        # Witness saw it; uninvolved Mill Hill NPC did NOT!
        assert any("river trout" in m["text"] for m in store.load("bell_porter_1")["memories"])
        assert all("river trout" not in m["text"] for m in store.load("mill_vendor_1")["memories"])

    asyncio.run(_run())


def test_perception_isolation_and_anti_repetition(tmp_path: Path) -> None:
    profiles = load_profiles()
    store = NPCMemoryStore(profiles, tmp_path / "mem")
    for _ in range(3):
        store.confirm_outcome("bell_vendor_1", "work", "completed", "Tended stall")

    class StubLLM:
        async def generate_turn(self, messages, choices=None):
            return NPCTurnDecision(action=choices[0], memory_note="ok"), 1.0

    sched = ParallelConversationScheduler(profiles, store, StubLLM(), load_config())
    opts = sched._compute_options("bell_vendor_1", "bell_porter_1", {"witness": False, "perception": {}}, store.load("bell_vendor_1"))
    assert "work" not in opts  # anti-repetition removed 3x repeated action
    assert "intervene" not in opts  # cannot intervene without witnessing a fight

    # Event strictly perceived by only Orchard End pair excludes Bell Square & Mill Hill
    pairs = sched.pick_pairs_for_event(WorldEventPayload(
        event="Quiet deer crossing",
        perceived_by=["orchard_vendor_1", "orchard_porter_1"],
    ))
    assert pairs == [("orchard_vendor_1", "orchard_porter_1")]


def test_group_conversation_and_snapshot_api(tmp_path: Path) -> None:
    cfg = load_config()
    cfg["llm"]["base_url"] = "http://127.0.0.1:19999"
    cfg["llm"]["timeout_sec"] = 0.2
    app = create_app(cfg, memory_dir=tmp_path / "mem")
    with TestClient(app) as client:
        # 3-person group chat
        resp = client.post("/converse", json={
            "npc_a": "bell_vendor_1",
            "npc_b": "bell_porter_1",
            "participants": ["bell_vendor_1", "bell_porter_1", "bell_buyer_1"],
            "event": "Market lantern celebration!",
            "weather": "Clear",
            "turns": 3,
        })
        assert resp.status_code == 200
        body = resp.json()
        assert len(body["participants"]) == 3
        assert len(body["lines"]) == 3
        assert len({ln["npc_id"] for ln in body["lines"]}) == 3

        # Inspector endpoint
        insp = client.get("/npcs/bell_vendor_1/inspector")
        assert insp.status_code == 200
        assert "traits" in insp.json()["state"]

        # Metrics + snapshot export/restore
        assert client.get("/metrics").status_code == 200
        snap = client.get("/snapshot").json()
        assert len(snap["npcs"]) == 12
        client.post("/reset_memories")
        rest = client.post("/snapshot/restore", json=snap).json()
        assert rest["restored"] == 12


def test_restore_rejects_mixed_rosters_and_recovers_after_crash(tmp_path, monkeypatch):
    import pytest
    profiles = load_profiles()
    store = NPCMemoryStore(profiles, tmp_path)
    before = store.export_snapshot()
    incoming = store.export_snapshot()
    first, second = list(incoming)[:2]
    incoming[first]["mood_score"] = 42
    with pytest.raises(ValueError):
        store.import_snapshot({first: incoming[first]})
    with pytest.raises(ValueError):
        store.import_snapshot({**incoming, second: incoming[first]})
    assert store.export_snapshot() == before

    save = store._save

    def crash(nid, data):
        if nid == second:
            raise SystemExit()
        save(nid, data)

    monkeypatch.setattr(store, "_save", crash)
    with pytest.raises(SystemExit):
        store.import_snapshot(incoming)
    assert NPCMemoryStore(profiles, tmp_path).export_snapshot() == before
