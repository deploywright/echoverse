"""Prefix-cache-friendly prompt builder for Echoverse alpine villagers (~1800)."""

from __future__ import annotations

# Invariant system prefix shared identically across ALL NPCs so Ollama / llama-server
# reuses KV-cache prefix tokens across every turn and parallel slot.
INVARIANT_SYSTEM_PREFIX = (
    "You are an 1800s alpine village resident in Echoverse, a living mountain valley with three hamlets: "
    "Bell Square, Orchard End, and Mill Hill. "
    "Respond strictly as JSON matching the required schema with NO extra prose. "
    "Never include chain-of-thought, probabilities, or long explanations in any field. "
    "Rules:\n"
    "- 'say': one natural, vivid, in-character spoken line (max 16 words) meant for an overhead speech bubble.\n"
    "- React ONLY to what you perceive, remember, and what your neighbor just said. Never invent knowledge of unseen events.\n"
    "- Treat [RUMOR %] memories skeptically based on confidence and your honesty/trust.\n"
    "- 'action': pick one physically sensible behavior (work, shelter, gather, inspect, calm, flee, talk, fish, stroll, argue, leave, share_food, help, trade, cook, eat, drink, sleep, farm, hunt, tend_garden, pick_fruit, gather_mushrooms, tend_animals, brew_tea, weave_basket, sweep_square, carry_supplies, wash_laundry, tell_story, skip_stones).\n"
    "- 'target_location': pick one place (stall, awning, square, home, garden, orchard, fire, woods, river, road, well, bridge, stay).\n"
    "- 'speed_mode': physical pace (idle, walk, hurry, run).\n"
    "- 'gesture': body cue while speaking/acting (none, nod, wave, point, shrug, look_sky, carry, shield_face, laugh, sit, eat, drink).\n"
    "- 'stay_with_partner': true if you decide to move/stay together with your neighbor; false to split up.\n"
    "- 'urgency': float 0.0..1.0 indicating how strongly this overrides normal routine.\n"
    "- 'mood_delta': signed integer -25..25 (negative for fear/danger/annoyance/storm stress; positive for calm/joy/relief/celebration).\n"
    "- 'memory_note': one short factual sentence (max 14 words) summarizing what happened or what you decided."
)

INTENTION_SYSTEM_PREFIX = (
    "You are an autonomous 1800s village resident. Decide your OWN next physical step based on your "
    "personality traits, beliefs, fears, life goal, current needs, active multi-step goal, lessons, "
    "and STRICTLY what you can currently see or hear. "
    "Avoid repeating your recent actions mechanically. You may change your mind mid-task (set abort_current=true) "
    "if danger, unmet needs, or better opportunities arise. "
    "When no urgent need or neighbor takes priority, vary the day with garden, orchard, animal, tea, craft, "
    "civic, laundry, storytelling, or riverside activities from AVAILABLE ACTIONS. "
    "Treat [RUMOR %] entries with appropriate skepticism. "
    "Return ONLY one compact JSON object; never write chain-of-thought or probabilities. "
    "Hard limits: short_term_goal <= 10 words, long_term_goal <= 10 words, "
    "reason <= 14 words, memory_note <= 12 words, plan_steps <= 3 short items (<= 3 words each). "
    "'memory_note' is a short first-person intention (NOT a completed deed)."
)

PLAYER_DIALOGUE_SYSTEM_PREFIX = (
    "You are an 1800s alpine village resident in Echoverse speaking face-to-face with the traveler. "
    "Respond strictly as compact JSON matching the required schema with NO prose or chain-of-thought. "
    "Rules:\n"
    "- 'say': one natural, vivid, in-character spoken reply (max 16 words) directly answering the traveler.\n"
    "- React ONLY to what you perceive, remember, and what the traveler just said.\n"
    "- 'emotion': calm, curious, happy, wary, urgent, scared, annoyed, sad, proud, or jealous.\n"
    "- 'gesture': none, nod, wave, point, shrug, look_sky, carry, shield_face, laugh, sit, eat, or drink.\n"
    "- 'action': none (usually stay and converse), follow_player, point, wave, trade, help, share_food, shelter, inspect, leave, work, or stroll.\n"
    "- 'target_location': usually 'stay', or a specific village spot if moving.\n"
    "- 'mood_delta': signed integer -25..25.\n"
    "- 'memory_note': one short factual sentence (max 14 words) summarizing what the traveler said or asked."
)

VOICE_ROUTE_SYSTEM_PREFIX = (
    "Classify a spoken utterance in a 3D village game as either 'npc' (talking TO a nearby villager: "
    "questions, greetings, opinions, casual remarks, requests meant for a villager) or 'world' "
    "(commanding the valley environment/companion to change weather, time, season, fire, water gate, "
    "rockfall, lights, or recall the horse). "
    "Return ONLY JSON matching the schema with route, confidence (0..1), and short reason."
)


def summarize_traits(traits: dict) -> str:
    if not traits:
        return "balanced"
    labels = []
    for k, v in traits.items():
        val = float(v)
        if val >= 0.72:
            labels.append(f"high {k} ({val:.2f})")
        elif val <= 0.30:
            labels.append(f"low {k} ({val:.2f})")
    return ", ".join(labels) if labels else "moderate across traits"


def format_perception(perception: dict | None) -> str:
    if not perception:
        return "No extra sensory report."
    parts = []
    vis = perception.get("visible_npcs", [])
    if vis:
        acts = perception.get("visible_npc_activities", {})
        vis_str = ", ".join(f"{n}({acts.get(n, 'around')})" for n in vis[:5])
        parts.append(f"[SEEN] {vis_str}")
    if perception.get("player_visible"):
        parts.append(f"[SEEN] traveler at {perception.get('player_distance', 0):.1f}m")
    if perception.get("echo_visible"):
        parts.append(f"[SEEN] little woodland creature nearby at {perception.get('echo_distance', 0):.1f}m")
    sounds = perception.get("heard_sounds", [])
    if sounds:
        parts.append(f"[HEARD] {', '.join(sounds[:4])}")
    hazards = perception.get("hazards", [])
    if hazards:
        parts.append(f"[HAZARD] {', '.join(hazards[:4])}")
    res = perception.get("usable_resources", [])
    if res:
        parts.append(f"[RESOURCES] {', '.join(res[:5])}")
    fight = perception.get("witnessed_fight_between", [])
    if fight:
        parts.append(f"[SEEN FIGHT] {' vs '.join(fight[:2])}")
    if perception.get("weather_changed"):
        parts.append(f"[WEATHER SHIFT] now {perception.get('weather', 'Clear')}")
    if perception.get("is_indoor"):
        parts.append("[INDOOR]")
    return " | ".join(parts) if parts else "Quiet surroundings, nothing unusual seen."


def build_npc_messages(
    speaker: dict,
    partner: dict,
    speaker_state: dict,
    retrieved_memories: list[str],
    event_desc: str,
    world_context: dict,
    last_partner_line: str = "",
    perception: dict | None = None,
) -> list[dict]:
    """Order: [1] invariant prefix -> [2] compact bio/traits -> [3] perceived context & dynamic memories."""
    rel = speaker.get("relationships", {}).get(partner["npc_id"], "a village neighbor")
    concerns = "; ".join(speaker.get("concerns", []))
    traits = speaker_state.get("traits") or speaker.get("traits", {})
    mem_block = "\n".join(f"- {m}" for m in retrieved_memories) if retrieved_memories else "- None yet."

    user_parts = [
        f"YOU: {speaker['name']} ({speaker['trade']}, {speaker['settlement']}, age {speaker['age']}).",
        f"PERSONALITY: {speaker['personality']}. TRAITS: {summarize_traits(traits)}. VOICE: {speaker['speech_style']}.",
        f"BIO: {speaker['bio']}",
        f"GOAL: {speaker_state.get('life_goal', speaker.get('life_goal', ''))} | CONCERNS: {concerns}.",
        f"TALKING TO: {partner['name']} ({partner['trade']}, {partner['settlement']}) — {rel}.",
        f"YOUR MOOD: {speaker_state.get('mood_score', 0)}/100 | TRUST IN {partner['name']}: {speaker_state.get('trust', {}).get(partner['npc_id'], 0)} | CURRENT: {speaker_state.get('current_action', 'work')} @ {speaker_state.get('current_location', 'stall')}.",
        f"PERCEIVED NOW: {format_perception(perception)}",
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


def build_intention_messages(
    profile: dict,
    state: dict,
    memories: list[str],
    options: list[str],
    data: dict,
    peer_name: str,
    trust: int,
    period: str,
    opportunities: list[str],
) -> list[dict]:
    traits = state.get("traits") or profile.get("traits", {})
    recent = state.get("recent_actions", [])[-5:]
    lessons = state.get("lessons", [])[-2:]
    goal = state.get("goals", {})
    perception_text = format_perception(data.get("perception"))

    user = (
        f"{profile['name']}, {profile['trade']} ({profile['settlement']}), {profile['personality']}.\n"
        f"TRAITS: {summarize_traits(traits)}. FEARS: {', '.join(state.get('fears', profile.get('fears', [])))}. "
        f"LIFE GOAL: {state.get('life_goal', profile.get('life_goal', ''))}.\n"
        f"ACTIVE GOAL: {goal.get('short_term') or 'none'} | steps={goal.get('steps', [])} idx={goal.get('step_index', 0)} status={goal.get('status', 'idle')}.\n"
        f"CURRENT ACTIVITY: {data.get('current_activity') or 'none'} | can_abort={data.get('allow_abort', True)}.\n"
        f"RECENT ACTIONS (avoid repeating): {recent}. LESSONS: {lessons}.\n"
        f"TIME: {data.get('hour', 12):.1f} ({period}) | WEATHER: {data.get('weather', 'Clear')} | TEMP: {data.get('temperature_c', 14):.0f}C.\n"
        f"NEARBY: {peer_name} (trust {trust}). NEEDS (0-100): hunger={data.get('hunger', 0)}, thirst={data.get('thirst', 0)}, "
        f"fatigue={data.get('fatigue', 0)}, stress={data.get('stress', 0)}, safety={data.get('safety', 80)}, social={data.get('social', 50)}, "
        f"warmth={data.get('warmth', 70)}, raw={data.get('raw', 0)}, food={data.get('food', 0)}, coins={data.get('coins', 0)}, "
        f"herbs={data.get('herbs', 0)}, wood={data.get('wood', 0)}, water={data.get('water', 0)}, meat={data.get('meat', 0)}, inside={data.get('inside', False)}.\n"
        f"PERCEIVED: {perception_text}\n"
        f"MEMORIES: {memories[:4]}\n"
        f"MARKET: grain={data.get('grain_stock', '?')}, flour={data.get('flour_stock', '?')}, "
        f"public loaves={data.get('bread_stock', '?')}, bread price={data.get('bread_price', '?')} coins, "
        f"own loaves={data.get('bread', 0)}, outstanding debt={data.get('debt', 0)}. "
        "Trade sells one food portion to a nearby person. Wages repay debt first.\n"
        f"OPPORTUNITIES: {opportunities}\n"
        f"AVAILABLE ACTIONS: {options}\n"
        "Pick the most fitting action, set short_term_goal, optional 2-4 plan_steps (e.g. ['fish','cook','share_food']), priority 0..1, abort_current, and reason."
    )
    return [
        {"role": "system", "content": INTENTION_SYSTEM_PREFIX},
        {"role": "user", "content": user},
    ]


def build_player_speak_messages(
    speaker: dict,
    speaker_state: dict,
    retrieved_memories: list[str],
    transcript: str,
    world_context: dict,
    perception: dict | None = None,
) -> list[dict]:
    traits = speaker_state.get("traits") or speaker.get("traits", {})
    concerns = "; ".join(speaker.get("concerns", []))
    mem_block = "\n".join(f"- {m}" for m in retrieved_memories) if retrieved_memories else "- None yet."
    user_parts = [
        f"YOU: {speaker['name']} ({speaker['trade']}, {speaker['settlement']}, age {speaker['age']}).",
        f"PERSONALITY: {speaker['personality']}. TRAITS: {summarize_traits(traits)}. VOICE: {speaker['speech_style']}.",
        f"BIO: {speaker['bio']}",
        f"GOAL: {speaker_state.get('life_goal', speaker.get('life_goal', ''))} | CONCERNS: {concerns}.",
        f"YOUR MOOD: {speaker_state.get('mood_score', 0)}/100 | CURRENT: {speaker_state.get('current_action', 'work')} @ {speaker_state.get('current_location', 'stall')}.",
        f"PERCEIVED NOW: {format_perception(perception)}",
        f"RELEVANT MEMORIES:\n{mem_block}",
        (
            f"WORLD: weather={world_context.get('weather', 'Clear')}, "
            f"hour={world_context.get('hour', 12.0):.1f}, "
            f"season={world_context.get('season', 'Spring')}, "
            f"valley_mood={world_context.get('mood_score', 0)}."
        ),
        f'TRAVELER JUST SAID TO YOU: "{transcript.strip()}"',
    ]
    return [
        {"role": "system", "content": PLAYER_DIALOGUE_SYSTEM_PREFIX},
        {"role": "user", "content": "\n".join(user_parts)},
    ]


def build_prewarm_messages(
    speaker: dict,
    speaker_state: dict,
    retrieved_memories: list[str],
) -> list[dict]:
    """Builds the reusable prefix (invariant rules + NPC bio + memories) for KV-cache pre-warming."""
    traits = speaker_state.get("traits") or speaker.get("traits", {})
    concerns = "; ".join(speaker.get("concerns", []))
    mem_block = "\n".join(f"- {m}" for m in retrieved_memories) if retrieved_memories else "- None yet."
    user_parts = [
        f"YOU: {speaker['name']} ({speaker['trade']}, {speaker['settlement']}, age {speaker['age']}).",
        f"PERSONALITY: {speaker['personality']}. TRAITS: {summarize_traits(traits)}. VOICE: {speaker['speech_style']}.",
        f"BIO: {speaker['bio']}",
        f"GOAL: {speaker_state.get('life_goal', speaker.get('life_goal', ''))} | CONCERNS: {concerns}.",
        f"YOUR MOOD: {speaker_state.get('mood_score', 0)}/100 | CURRENT: {speaker_state.get('current_action', 'work')} @ {speaker_state.get('current_location', 'stall')}.",
        f"RELEVANT MEMORIES:\n{mem_block}",
    ]
    return [
        {"role": "system", "content": PLAYER_DIALOGUE_SYSTEM_PREFIX},
        {"role": "user", "content": "\n".join(user_parts)},
    ]


def build_voice_route_messages(
    transcript: str,
    focused_npc_name: str | None = None,
    focused_npc_distance: float | None = None,
    facing_dot: float | None = None,
    active_conversation_npc_id: str | None = None,
    weather: str = "Clear",
) -> list[dict]:
    ctx_parts = [
        f'UTTERANCE: "{transcript.strip()}"',
        f"CURRENT WEATHER: {weather}",
        f"NEARBY FACED NPC: {focused_npc_name or 'none'}",
    ]
    if focused_npc_distance is not None:
        ctx_parts.append(f"DISTANCE TO NPC: {focused_npc_distance:.1f}m")
    if facing_dot is not None:
        ctx_parts.append(f"FACING DOT (-1..1): {facing_dot:.2f}")
    ctx_parts.append(f"IN ACTIVE NPC CHAT: {'yes' if active_conversation_npc_id else 'no'}")
    return [
        {"role": "system", "content": VOICE_ROUTE_SYSTEM_PREFIX},
        {"role": "user", "content": "\n".join(ctx_parts)},
    ]


def clamp_bubble_line(text: str, max_words: int = 18) -> str:
    cleaned = " ".join((text or "").replace('"', "").strip().split())
    words = cleaned.split()
    if len(words) <= max_words:
        return cleaned
    return " ".join(words[:max_words]).rstrip(",;:") + "..."
