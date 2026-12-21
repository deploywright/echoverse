"""Prefix-cache-friendly prompt builder for Echoverse alpine villagers (~1800)."""

from __future__ import annotations

# Invariant system prefix shared identically across ALL 12 NPCs so Ollama / llama-server
# reuses KV-cache prefix tokens across every turn and parallel slot.
INVARIANT_SYSTEM_PREFIX = (
    "You are an 1800s alpine village resident in Echoverse, a living mountain valley with three hamlets: "
    "Bell Square, Orchard End, and Mill Hill. "
    "Respond strictly as JSON matching the required schema with NO extra prose. "
    "Rules:\n"
    "- 'say': one natural, vivid, in-character spoken line (max 16 words) meant for an overhead speech bubble.\n"
    "- React directly to the event, weather, and what your neighbor just said.\n"
    "- 'action': pick one physically sensible behavior (work, shelter, gather, inspect, calm, flee, talk, fish, stroll, argue, leave). Choose fish for river fishing, stroll for a road walk, argue for verbal disputes, leave to end this encounter immediately.\n"
    "- 'target_location': pick one place (stall, awning, square, stay, river for fishing, road for strolling or leaving).\n"
    "- 'speed_mode': physical pace (idle, walk, hurry, run).\n"
    "- 'gesture': body cue while speaking/acting (none, nod, wave, point, shrug, look_sky, carry, shield_face).\n"
    "- 'stay_with_partner': true if you decide to move/stay together with your neighbor; false to split up.\n"
    "- 'urgency': float 0.0..1.0 indicating how strongly this overrides normal routine.\n"
    "- 'mood_delta': signed integer -25..25 (negative for fear/danger/annoyance/storm stress; positive for calm/joy/relief/celebration).\n"
    "- 'memory_note': one short factual sentence (max 14 words) summarizing what you decided to remember later."
)


def build_npc_messages(
    speaker: dict,
    partner: dict,
    speaker_state: dict,
    retrieved_memories: list[str],
    event_desc: str,
    world_context: dict,
    last_partner_line: str = "",
) -> list[dict]:
    """Order: [1] invariant prefix -> [2] compact bio -> [3] dynamic memories & event."""
    rel = speaker.get("relationships", {}).get(partner["npc_id"], "a village neighbor")
    concerns = "; ".join(speaker.get("concerns", []))
    mem_block = "\n".join(f"- {m}" for m in retrieved_memories) if retrieved_memories else "- None yet."

    user_parts = [
        f"YOU: {speaker['name']} ({speaker['trade']}, {speaker['settlement']}, age {speaker['age']}).",
        f"PERSONALITY: {speaker['personality']}. VOICE: {speaker['speech_style']}.",
        f"BIO: {speaker['bio']}",
        f"CONCERNS: {concerns}.",
        f"TALKING TO: {partner['name']} ({partner['trade']}, {partner['settlement']}) — {rel}.",
        f"YOUR MOOD: {speaker_state.get('mood_score', 0)}/100 | CURRENT: {speaker_state.get('current_action', 'work')} @ {speaker_state.get('current_location', 'stall')}.",
        f"RELEVANT MEMORIES:\n{mem_block}",
        (
            f"WORLD: weather={world_context.get('weather', 'Clear')}, "
            f"hour={world_context.get('hour', 12.0):.1f}, "
            f"season={world_context.get('season', 'Spring')}, "
            f"valley_mood={world_context.get('mood_score', 0)}."
        ),
        f"EVENT: {event_desc}",
    ]
    if last_partner_line:
        user_parts.append(f"{partner['name']} JUST SAID: \"{last_partner_line}\"")
    else:
        user_parts.append("Start the brief exchange with your neighbor.")

    return [
        {"role": "system", "content": INVARIANT_SYSTEM_PREFIX},
        {"role": "user", "content": "\n".join(user_parts)},
    ]


def clamp_bubble_line(text: str, max_words: int = 18) -> str:
    cleaned = " ".join((text or "").replace('"', "").strip().split())
    words = cleaned.split()
    if len(words) <= max_words:
        return cleaned
    return " ".join(words[:max_words]).rstrip(",;:") + "..."
