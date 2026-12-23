"""Pydantic schemas and strict JSON schemas for NPC dialogue, autonomy, perception, and outcomes."""

from __future__ import annotations

from typing import Literal
from pydantic import BaseModel, Field

EmotionType = Literal["calm", "curious", "happy", "wary", "urgent", "scared", "annoyed", "sad", "proud", "jealous"]
ActionType = Literal[
    "work", "shelter", "gather", "inspect", "calm", "flee", "talk", "fish", "stroll",
    "argue", "leave", "wave", "wait", "watch", "rest", "browse", "stretch", "visit_well",
    "survey", "farm", "hunt", "cook", "eat", "drink", "sleep", "home", "trade", "fight",
    "gossip", "befriend", "help", "avoid", "intervene", "return", "woodcut", "fetch_water",
    "forage_herbs", "repair", "bake", "mill_grain", "carpentry", "blacksmith", "tend_horse",
    "boat", "guard", "sit_river", "watch_sunset", "campfire", "play_music", "share_food",
    "tend_garden", "pick_fruit", "gather_mushrooms", "tend_animals", "brew_tea",
    "weave_basket", "sweep_square", "carry_supplies", "wash_laundry", "tell_story", "skip_stones",
    "cancel", "reconsider",
]
TargetLocationType = Literal[
    "stall", "awning", "square", "home", "windmill", "orchard", "well", "bridge",
    "stay", "river", "road", "garden", "fire", "woods", "inn", "forge", "bakery", "dock",
]
SpeedModeType = Literal["idle", "walk", "hurry", "run"]
GestureType = Literal["none", "nod", "wave", "point", "shrug", "look_sky", "carry", "shield_face", "laugh", "sit", "eat", "drink"]
MemorySourceType = Literal[
    "seed", "direct_observation", "rumor", "conversation", "player_action",
    "natural_event", "outcome", "lesson", "encounter", "overheard", "player_dialogue",
]

ALL_ACTIONS: list[str] = [
    "work", "shelter", "gather", "inspect", "calm", "flee", "talk", "fish", "stroll",
    "argue", "leave", "wave", "wait", "watch", "rest", "browse", "stretch", "visit_well",
    "survey", "farm", "hunt", "cook", "eat", "drink", "sleep", "home", "trade", "fight",
    "gossip", "befriend", "help", "avoid", "intervene", "return", "woodcut", "fetch_water",
    "forage_herbs", "repair", "bake", "mill_grain", "carpentry", "blacksmith", "tend_horse",
    "boat", "guard", "sit_river", "watch_sunset", "campfire", "play_music", "share_food",
    "tend_garden", "pick_fruit", "gather_mushrooms", "tend_animals", "brew_tea",
    "weave_basket", "sweep_square", "carry_supplies", "wash_laundry", "tell_story", "skip_stones",
    "cancel", "reconsider",
]

TRAIT_KEYS: tuple[str, ...] = (
    "bravery", "honesty", "jealousy", "greed", "kindness", "anger", "curiosity", "cooperation",
)

NPC_TURN_JSON_SCHEMA: dict = {
    "type": "object",
    "additionalProperties": False,
    "properties": {
        "say": {"type": "string", "maxLength": 140},
        "emotion": {
            "type": "string",
            "enum": ["calm", "curious", "happy", "wary", "urgent", "scared", "annoyed", "sad", "proud", "jealous"],
        },
        "action": {
            "type": "string",
            "enum": [
                "work", "shelter", "gather", "inspect", "calm", "flee", "talk", "fish", "stroll",
                "argue", "leave", "wave", "wait", "watch", "rest", "browse", "stretch", "visit_well",
                "survey", "farm", "hunt", "cook", "eat", "drink", "sleep", "home", "trade", "fight",
                "gossip", "befriend", "help", "avoid", "intervene", "return", "woodcut", "fetch_water",
                "forage_herbs", "repair", "bake", "mill_grain", "carpentry", "blacksmith", "tend_horse",
                "boat", "guard", "sit_river", "watch_sunset", "campfire", "play_music", "share_food",
                "tend_garden", "pick_fruit", "gather_mushrooms", "tend_animals", "brew_tea",
                "weave_basket", "sweep_square", "carry_supplies", "wash_laundry", "tell_story", "skip_stones",
            ],
        },
        "target_location": {
            "type": "string",
            "enum": [
                "stall", "awning", "square", "home", "windmill", "orchard", "well", "bridge",
                "stay", "river", "road", "garden", "fire", "woods", "inn", "forge", "bakery", "dock",
            ],
        },
        "speed_mode": {"type": "string", "enum": ["idle", "walk", "hurry", "run"]},
        "gesture": {
            "type": "string",
            "enum": ["none", "nod", "wave", "point", "shrug", "look_sky", "carry", "shield_face", "laugh", "sit", "eat", "drink"],
        },
        "stay_with_partner": {"type": "boolean"},
        "urgency": {"type": "number", "minimum": 0.0, "maximum": 1.0},
        "mood_delta": {"type": "integer", "minimum": -25, "maximum": 25},
        "memory_note": {"type": "string", "maxLength": 110},
    },
    "required": [
        "say", "emotion", "action", "target_location", "speed_mode",
        "gesture", "stay_with_partner", "urgency", "mood_delta", "memory_note",
    ],
}


def build_intention_schema(choices: list[str]) -> dict:
    return {
        "type": "object",
        "additionalProperties": False,
        "properties": {
            "action": {"type": "string", "enum": choices},
            "short_term_goal": {"type": "string", "maxLength": 90},
            "long_term_goal": {"type": "string", "maxLength": 90},
            "plan_steps": {
                "type": "array",
                "items": {"type": "string", "maxLength": 24},
                "maxItems": 4,
            },
            "priority": {"type": "number", "minimum": 0.0, "maximum": 1.0},
            "abort_current": {"type": "boolean"},
            "reason": {"type": "string", "maxLength": 140},
            "memory_note": {"type": "string", "maxLength": 110},
        },
        "required": ["action", "memory_note"],
    }


class PerceptionSnapshot(BaseModel):
    """Strict sensory snapshot computed in Unity: NPC only knows what it can see or hear."""
    visible_npcs: list[str] = Field(default_factory=list)
    visible_npc_activities: dict[str, str] = Field(default_factory=dict)
    heard_sounds: list[str] = Field(default_factory=list)
    obstacles: list[str] = Field(default_factory=list)
    hazards: list[str] = Field(default_factory=list)
    weather: str = "Clear"
    weather_changed: bool = False
    usable_resources: list[str] = Field(default_factory=list)
    player_visible: bool = False
    player_distance: float = -1.0
    echo_visible: bool = False
    echo_distance: float = -1.0
    witnessed_fight_between: list[str] = Field(default_factory=list)
    is_indoor: bool = False
    temperature_c: float = 14.0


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
    free_steering: bool = True  # Unity owns left/right avoidance & stepping
    reason: str = ""
    plan_steps: list[str] = Field(default_factory=list)
    abort_current: bool = False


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


class ActionOutcomeReport(BaseModel):
    """Sent by Unity ONLY after an action actually finishes, fails, or is canceled."""
    npc_id: str
    request_id: str | None = None
    action: str
    status: Literal["completed", "failed", "aborted", "blocked"]
    detail: str = ""
    partner_id: str | None = None
    location: str = "stay"
    valence: float = Field(default=0.0, ge=-1.0, le=1.0)
    importance: float = Field(default=0.45, ge=0.0, le=1.0)
    emotion: EmotionType = "calm"
    mood_delta: int = Field(default=0, ge=-25, le=25)
    lesson: str = ""
    witnesses: list[str] = Field(default_factory=list)
    trait_shifts: dict[str, float] = Field(default_factory=dict)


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
    perceived_by: list[str] | None = None  # Strict isolation: if set, only these NPCs perceive it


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
    short_term_goal: str = ""
    long_term_goal: str = ""
    plan_steps: list[str] = Field(default_factory=list)
    priority: float = Field(default=0.5, ge=0.0, le=1.0)
    abort_current: bool = False
    reason: str = ""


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


PlayerActionType = Literal[
    "none", "follow_player", "point", "wave", "trade", "help",
    "share_food", "shelter", "inspect", "leave", "work", "stroll",
]

PLAYER_REPLY_JSON_SCHEMA: dict = {
    "type": "object",
    "additionalProperties": False,
    "properties": {
        "say": {"type": "string", "maxLength": 140},
        "emotion": {
            "type": "string",
            "enum": ["calm", "curious", "happy", "wary", "urgent", "scared", "annoyed", "sad", "proud", "jealous"],
        },
        "gesture": {
            "type": "string",
            "enum": ["none", "nod", "wave", "point", "shrug", "look_sky", "carry", "shield_face", "laugh", "sit", "eat", "drink"],
        },
        "action": {
            "type": "string",
            "enum": [
                "none", "follow_player", "point", "wave", "trade", "help",
                "share_food", "shelter", "inspect", "leave", "work", "stroll",
            ],
        },
        "target_location": {
            "type": "string",
            "enum": [
                "stall", "awning", "square", "home", "windmill", "orchard", "well", "bridge",
                "stay", "river", "road", "garden", "fire", "woods", "inn", "forge", "bakery", "dock",
            ],
        },
        "mood_delta": {"type": "integer", "minimum": -25, "maximum": 25},
        "memory_note": {"type": "string", "maxLength": 110},
    },
    "required": ["say", "emotion", "gesture", "action", "target_location", "mood_delta", "memory_note"],
}

VOICE_ROUTE_JSON_SCHEMA: dict = {
    "type": "object",
    "additionalProperties": False,
    "properties": {
        "route": {"type": "string", "enum": ["npc", "world"]},
        "confidence": {"type": "number", "minimum": 0.0, "maximum": 1.0},
        "reason": {"type": "string", "maxLength": 90},
    },
    "required": ["route", "confidence", "reason"],
}


class PlayerSpatialTelemetry(BaseModel):
    current_settlement: str | None = None
    approaching_settlement: str | None = None
    nearby_npc_ids: list[str] = Field(default_factory=list)
    focused_npc_id: str | None = None
    position: list[float] | None = None
    forward: list[float] | None = None


class PlayerSpeakRequest(BaseModel):
    npc_id: str
    transcript: str
    conversation_id: str | None = None
    weather: str = "Clear"
    hour: float = 12.0
    season: str = "Spring"
    mood_score: int = 0
    perception: dict | None = None
    overhearing_npc_ids: list[str] = Field(default_factory=list)


class PlayerReplyDecision(BaseModel):
    say: str = ""
    emotion: EmotionType = "calm"
    gesture: GestureType = "nod"
    action: PlayerActionType = "none"
    target_location: TargetLocationType = "stay"
    mood_delta: int = Field(default=0, ge=-25, le=25)
    memory_note: str = ""


class PlayerReplyEvent(BaseModel):
    type: Literal["player_reply"] = "player_reply"
    conversation_id: str
    npc_id: str
    npc_name: str
    settlement: str
    trade: str
    transcript: str
    say: str
    emotion: EmotionType = "calm"
    gesture: GestureType = "nod"
    action: PlayerActionType = "none"
    target_location: TargetLocationType = "stay"
    mood_score: int = 0
    mood_delta: int = 0
    memory_note: str = ""
    overheard_by: list[str] = Field(default_factory=list)
    latency_ms: float = 0.0
    used_fallback: bool = False
    slot_id: int = 0


class VoiceRouteRequest(BaseModel):
    transcript: str
    focused_npc_id: str | None = None
    focused_npc_name: str | None = None
    focused_npc_distance: float | None = None
    facing_dot: float | None = None
    active_conversation_npc_id: str | None = None
    locked_npc_id: str | None = None
    weather: str = "Clear"


class VoiceRouteDecision(BaseModel):
    route: Literal["npc", "world"]
    confidence: float = Field(default=0.75, ge=0.0, le=1.0)
    reason: str = ""
    target_npc_id: str | None = None
    latency_ms: float = 0.0
    used_fallback: bool = False
