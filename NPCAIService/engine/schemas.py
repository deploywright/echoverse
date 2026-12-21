"""Pydantic schemas and strict JSON schema for NPC dialogue and action decisions."""

from __future__ import annotations

from typing import Literal
from pydantic import BaseModel, Field

EmotionType = Literal["calm", "curious", "happy", "wary", "urgent", "scared", "annoyed"]
ActionType = Literal["work", "shelter", "gather", "inspect", "calm", "flee", "talk"]
TargetLocationType = Literal["stall", "awning", "square", "home", "windmill", "orchard", "well", "bridge", "stay"]

NPC_TURN_JSON_SCHEMA: dict = {
    "type": "object",
    "additionalProperties": False,
    "properties": {
        "say": {"type": "string"},
        "emotion": {
            "type": "string",
            "enum": ["calm", "curious", "happy", "wary", "urgent", "scared", "annoyed"],
        },
        "action": {
            "type": "string",
            "enum": ["work", "shelter", "gather", "inspect", "calm", "flee", "talk"],
        },
        "target_location": {
            "type": "string",
            "enum": ["stall", "awning", "square", "home", "windmill", "orchard", "well", "bridge", "stay"],
        },
        "mood_delta": {"type": "integer", "minimum": -25, "maximum": 25},
        "memory_note": {"type": "string"},
    },
    "required": ["say", "emotion", "action", "target_location", "mood_delta", "memory_note"],
}


class WorldEventPayload(BaseModel):
    event: str
    settlement: str | None = None  # None = all settlements
    weather: str = "Clear"
    hour: float = 12.0
    season: str = "Spring"
    mood_score: int = 0
    trigger_source: str = "world"  # world | voice_command | voice_mood | nonverbal | music
    user_said_summary: str = ""
    turns: int | None = None
    priority: int = 1


class NPCTurnDecision(BaseModel):
    say: str = ""
    emotion: EmotionType = "calm"
    action: ActionType = "work"
    target_location: TargetLocationType = "stay"
    mood_delta: int = Field(default=0, ge=-25, le=25)
    memory_note: str = ""


class NPCLineEvent(BaseModel):
    type: Literal["npc_line"] = "npc_line"
    conversation_id: str
    turn_index: int
    npc_id: str
    npc_name: str
    settlement: str
    trade: str
    target_npc_id: str
    target_npc_name: str
    say: str
    emotion: EmotionType
    action: ActionType
    target_location: TargetLocationType
    mood_score: int
    mood_delta: int
    memory_note: str
    latency_ms: float
    used_fallback: bool = False
    slot_id: int = 0
    event_context: str = ""
