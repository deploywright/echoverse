"""Pydantic schemas and strict JSON schema for NPC dialogue and action decisions."""

from __future__ import annotations

from typing import Literal
from pydantic import BaseModel, Field

EmotionType = Literal["calm", "curious", "happy", "wary", "urgent", "scared", "annoyed"]
ActionType = Literal["work", "shelter", "gather", "inspect", "calm", "flee", "talk", "fish", "stroll", "argue", "leave", "wave", "wait", "watch", "rest", "browse", "stretch", "visit_well", "survey", "farm", "hunt", "cook", "eat", "sleep", "home", "trade", "fight", "gossip", "befriend", "help", "avoid", "intervene", "return"]
TargetLocationType = Literal["stall", "awning", "square", "home", "windmill", "orchard", "well", "bridge", "stay", "river", "road"]
SpeedModeType = Literal["idle", "walk", "hurry", "run"]
GestureType = Literal["none", "nod", "wave", "point", "shrug", "look_sky", "carry", "shield_face"]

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
            "enum": ["work", "shelter", "gather", "inspect", "calm", "flee", "talk", "fish", "stroll", "argue", "leave", "wave", "wait", "watch", "rest", "browse", "stretch", "visit_well", "survey", "farm", "hunt", "cook", "eat", "sleep", "home", "trade", "fight", "gossip", "befriend", "help", "avoid", "intervene", "return"],
        },
        "target_location": {
            "type": "string",
            "enum": ["stall", "awning", "square", "home", "windmill", "orchard", "well", "bridge", "stay", "river", "road"],
        },
        "speed_mode": {
            "type": "string",
            "enum": ["idle", "walk", "hurry", "run"],
        },
        "gesture": {
            "type": "string",
            "enum": ["none", "nod", "wave", "point", "shrug", "look_sky", "carry", "shield_face"],
        },
        "stay_with_partner": {"type": "boolean"},
        "urgency": {"type": "number", "minimum": 0.0, "maximum": 1.0},
        "mood_delta": {"type": "integer", "minimum": -25, "maximum": 25},
        "memory_note": {"type": "string"},
    },
    "required": [
        "say",
        "emotion",
        "action",
        "target_location",
        "speed_mode",
        "gesture",
        "stay_with_partner",
        "urgency",
        "mood_delta",
        "memory_note",
    ],
}


class MovementDirective(BaseModel):
    """High-level physical directive for Unity locomotion (Unity keeps micro left/right steering)."""
    npc_id: str
    action: ActionType
    target_location: TargetLocationType
    speed_mode: SpeedModeType = "walk"
    gesture: GestureType = "none"
    look_at_npc_id: str | None = None
    follow_npc_id: str | None = None
    urgency: float = Field(default=0.35, ge=0.0, le=1.0)
    duration_sec: float = 12.0
    free_steering: bool = True  # Always true: Unity owns left/right avoidance & stepping
    reason: str = ""


class ConversationOutcomeEvent(BaseModel):
    """Dedicated post-conversation consensus driving physical NPC movement separately from dialogue."""
    type: Literal["conversation_outcome"] = "conversation_outcome"
    conversation_id: str
    settlement: str
    participants: list[str]
    agreed_plan: str
    mood_shift: int = 0
    event_context: str = ""
    directives: list[MovementDirective]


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
    speed_mode: SpeedModeType = "walk"
    gesture: GestureType = "none"
    stay_with_partner: bool = False
    urgency: float = Field(default=0.35, ge=0.0, le=1.0)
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
    speed_mode: SpeedModeType = "walk"
    gesture: GestureType = "none"
    stay_with_partner: bool = False
    urgency: float = 0.35
    mood_score: int
    mood_delta: int
    memory_note: str
    directive: MovementDirective | None = None
    latency_ms: float
    used_fallback: bool = False
    slot_id: int = 0
    event_context: str = ""
