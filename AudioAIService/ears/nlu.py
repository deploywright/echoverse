"""Advanced bilingual (English + Persian) semantic NLU: indirect phrasing, multi-command, context follow-ups, and emotion."""

from __future__ import annotations

import re
from dataclasses import dataclass, field


@dataclass
class NLUResult:
    intents: list[str] = field(default_factory=list)
    actions: list[dict] = field(default_factory=list)
    emotion: str = "neutral"  # neutral | excited | angry | sad | amused | calm
    delivery: str = "normal"  # normal | whisper | shout
    language: str = "en"
    is_followup: bool = False
    negated: bool = False
    conversational: bool = False
    clear_command: bool = False
    ambiguous: bool = False
    mood_delta: int = 0
    reason: str = ""


PERSIAN_CHAR_RE = re.compile(r"[\u0600-\u06FF]")

_POLITE_PREFIX_RE = re.compile(r"^\s*(?:echo[, ]+)?(?:please\s+|could you\s+|can you\s+|would you\s+)?", re.IGNORECASE)
_CLEAR_WORLD_CMD_RE = re.compile(
    r"^(?:make it|turn it|set the|bring(?:\s+back|\s+a|\s+the)?|summon|unleash|start\s+(?:a|the)|stop\s+the|"
    r"clear\s+the\s+sky|open\s+the\s+\w*\s*gate|close\s+the\s+\w*\s*gate|shut\s+the\s+\w*\s*gate|"
    r"light\s+the\s+(?:camp)?fire|ignite|put\s+out\s+the\s+(?:camp)?fire|extinguish|"
    r"trigger\s+(?:a|the)|launch\s+fireworks|release\s+the\s+.*(?:lantern|dam|water)|"
    r"cut\s+the\s+village\s+lights|call\s+my\s+horse|switch\s+to|let\s+it\s+(?:drizzle|rain|snow|pour))\b",
    re.IGNORECASE,
)
_CLEAR_WORLD_CMD_FA_RE = re.compile(
    r"(بارون\s*ببار|باران\s*ببار|رعد\s*و\s*برق\s*بزن|روشن\s*کن|خاموش\s*کن|ببند|باز\s*کن|قطع\s*کن)",
)
_QUESTION_START_RE = re.compile(
    r"^\s*(?:how|how's|what|what's|who|who's|where|where's|when|why|is|are|do|does|did|will|have|has|tell me)\b",
    re.IGNORECASE,
)
_POLITE_WORLD_REQUEST_RE = re.compile(
    r"^\s*(?:can|could|would)\s+you\s+(?:please\s+)?(?:make it|turn it|set the|bring|summon|unleash|start a|stop the|clear the|open the|close the|shut the|light the|ignite|put out|extinguish|trigger|launch|release|cut the|call my horse|switch to|let it)\b",
    re.IGNORECASE,
)
_SMALL_TALK_RE = re.compile(
    r"\b(?:nice weather|lovely weather|beautiful day|fine weather|great weather|awful weather|bad weather|"
    r"good morning|good afternoon|good evening|good day|good night|"
    r"hello|hi there|hey there|greetings|thank you|thanks|goodbye|bye|see you|"
    r"how(?:'s| is)\s+the\s+weather|what(?:'s| is)\s+the\s+weather|"
    r"is it going to (?:rain|snow|storm)|looks like (?:rain|snow|a storm)|might rain|going to rain)\b|"
    r"^\s*(?:hi|hey|hello|yo)\b[!. ,]*$",
    re.IGNORECASE,
)


def is_clear_world_command(text: str) -> bool:
    """True for explicit imperative world commands (even if preceded by 'Echo,' or 'can you')."""
    raw = (text or "").strip()
    if not raw:
        return False
    if _POLITE_WORLD_REQUEST_RE.search(raw):
        return True
    stripped = _POLITE_PREFIX_RE.sub("", raw)
    if _CLEAR_WORLD_CMD_RE.search(stripped):
        return True
    if _CLEAR_WORLD_CMD_FA_RE.search(raw):
        return True
    if re.match(r"^\s*echo[,:]\s+\S+", raw, re.IGNORECASE):
        return True
    return False


def is_conversational_utterance(text: str) -> bool:
    """True for questions, greetings, and small-talk that must NOT accidentally trigger world effects."""
    raw = (text or "").strip()
    if not raw:
        return False
    if _POLITE_WORLD_REQUEST_RE.search(raw):
        return False
    if _SMALL_TALK_RE.search(raw):
        return True
    if "?" in raw:
        return True
    if _QUESTION_START_RE.search(raw):
        return True
    return False

# Bilingual indirect & direct command rules -> mapped cleanly to WorldEngineHub allowlisted actions
RULE_PATTERNS: list[tuple[str, list[str], list[dict], int]] = [
    ("weather_rain", [
        r"\b(rain|drizzle|pour|shower|wet|monsoon|umbrella|soak)\b",
        r"(بارون|باران|ببار|نم\s?نم|خیس)",
    ], [
        {"CapabilityId": "weather.set_preset", "Option": "HeavyRain"},
        {"CapabilityId": "weather.set_rain", "Value": 0.78},
    ], -4),
    ("weather_thunder", [
        r"\b(thunder|lightning|storm|tempest|bolt|electric sky)\b",
        r"(رعد|برق|طوفان|توفان|صاعقه)",
    ], [
        {"CapabilityId": "weather.set_preset", "Option": "Thunderstorm"},
        {"CapabilityId": "weather.trigger_lightning"},
    ], -10),
    ("weather_snow", [
        r"\b(snow|blizzard|frost|freeze|freezing|winter cold|icy)\b",
        r"(برف|یخ|سرد|زمستون|زمستان)",
    ], [
        {"CapabilityId": "weather.set_preset", "Option": "Snowfall"},
        {"CapabilityId": "weather.set_snow", "Value": 0.75},
    ], -2),
    ("weather_clear", [
        r"\b(clear|sunny|sunshine|calm down|stop the rain|dry up|blue sky|nice weather|stop the storm|peaceful)\b",
        r"(آفتاب|صاف|آروم|آرام|قطع\s?کن|بارون\s?رو\s?ببند|هوای\s?خوب)",
    ], [
        {"CapabilityId": "weather.set_preset", "Option": "Clear"},
        {"CapabilityId": "weather.set_rain", "Value": 0.0},
        {"CapabilityId": "weather.set_wind", "Value": 0.16},
    ], 10),
    ("weather_fog", [
        r"\b(fog|mist|hazy|misty|can'?t see far)\b",
        r"(مه|غبار|ابری)",
    ], [
        {"CapabilityId": "weather.set_fog", "Value": 0.65},
    ], -1),
    ("weather_wind", [
        r"\b(wind|gale|gust|breeze|blow hard|boiling hot|too hot|stuffy)\b",
        r"(باد|نسیم|خیلی\s?گرمه|گرمه|طوفانی)",
    ], [
        {"CapabilityId": "weather.set_wind", "Value": 0.78},
    ], -2),
    ("time_night", [
        r"\b(night|midnight|darkness|moonlight|go to sleep|make it dark)\b",
        r"(شب|تاریک|نیمه\s?شب|ماه)",
    ], [
        {"CapabilityId": "time.set_preset", "Option": "Midnight"},
    ], -2),
    ("time_dawn", [
        r"\b(dawn|sunrise|morning|wake up|i can'?t see anything|too dark|bring the sun)\b",
        r"(صبح|طلوع|روشن|خورشید|نمی\s?بینم)",
    ], [
        {"CapabilityId": "time.set_preset", "Option": "Sunrise"},
    ], 8),
    ("time_sunset", [
        r"\b(sunset|dusk|golden hour|evening|twilight)\b",
        r"(غروب|عصر|شفق)",
    ], [
        {"CapabilityId": "time.set_preset", "Option": "Sunset"},
    ], 6),
    ("hydro_open_gate", [
        r"\b(open.{0,12}gate|release.{0,12}water|unleash.{0,12}river|flood)\b",
        r"(دریچه|سد|آب\s?رو\s?باز|سیل)",
    ], [
        {"CapabilityId": "hydrology.set_water_gate", "Value": 1.0},
    ], -4),
    ("hydro_close_gate", [
        r"\b(close.{0,12}gate|shut.{0,12}gate|stop.{0,12}flood|hold.{0,12}water)\b",
        r"(سد\s?رو\s?ببند|دریچه\s?رو\s?ببند|آب\s?رو\s?ببند)",
    ], [
        {"CapabilityId": "hydrology.set_water_gate", "Value": 0.0},
    ], 4),
    ("fire_ignite", [
        r"\b(light.{0,12}fire|ignite|campfire|bonfire|warm me up|freezing here)\b",
        r"(آتش|آتیش|روشن\s?کن|سرمام|سردمه)",
    ], [
        {"CapabilityId": "fire.set_state", "Flag": True},
        {"CapabilityId": "fire.refuel", "Value": 0.8},
    ], 6),
    ("fire_extinguish", [
        r"\b(extinguish|put out.{0,12}fire|douse)\b",
        r"(خاموش\s?کن|آتیش\s?رو\s?خاموش|آتش\s?رو\s?خاموش)",
    ], [
        {"CapabilityId": "fire.set_state", "Flag": False},
    ], 0),
    ("event_aurora", [
        r"\b(aurora|northern lights|magic sky|festival|lanterns|celebrate|party)\b",
        r"(شفق\s?قطبی|جشن|فانوس|نور\s?شمال)",
    ], [
        {"CapabilityId": "events.trigger", "Option": "Aurora", "Flag": True, "Value": 18},
    ], 14),
    ("rockfall", [
        r"\b(rockfall|landslide|avalanche|earthquake|shake the mountain)\b",
        r"(ریزش\s?سنگ|زلزله|بهمن)",
    ], [
        {"CapabilityId": "physics.trigger_rockfall", "Flag": True},
    ], -12),
    ("horse_recall", [
        r"\b(call.{0,8}horse|my horse|come horse|steed|mount)\b",
        r"(اسبم|اسب\s?رو\s?صدا|بیا\s?اسب)",
    ], [
        {"CapabilityId": "horse.recall"},
    ], 5),
]

EMOTION_LEXICON = {
    "amused": [r"\b(haha|hehe|lol|joke|funny|kidding|laugh)\b", r"(شوخی|خنده|هههه|بامزه|مسخره)"],
    "angry": [r"\b(angry|furious|hate|damn|stupid|destroy|mad|enough)\b", r"(عصبانی|متنفر|بسه|لعنتی|خراب)"],
    "sad": [r"\b(sad|lonely|cry|sorry|miss|depressed|heartbroken|gloomy)\b", r"(ناراحت|غمگین|تنها|گریه|دلتنگ)"],
    "excited": [r"\b(awesome|amazing|wow|yes|hurray|fantastic|brilliant|love this)\b", r"(عالی|واو|فوق\s?العاده|ایول|آفرین|عشق)"],
    "calm": [r"\b(calm|relax|gentle|quiet|soft|peace|breathe)\b", r"(آروم|آرام|سکوت|نرم|صلح)"],
}


def detect_language(text: str) -> str:
    return "fa" if PERSIAN_CHAR_RE.search(text or "") else "en"


def analyze_emotion(text: str, tone: dict | None = None) -> tuple[str, str]:
    low = (text or "").lower()
    tone = tone or {}
    delivery = str(tone.get("loudness", "normal"))
    if delivery not in ("whisper", "shout", "normal"):
        delivery = "normal"

    for emo, patterns in EMOTION_LEXICON.items():
        for pat in patterns:
            if re.search(pat, low):
                return emo, delivery

    if delivery == "shout":
        return "angry", delivery
    if delivery == "whisper":
        return "calm", delivery
    return "neutral", delivery


class SemanticNLU:
    """Stateful bilingual NLU supporting multi-command utterances and follow-ups."""

    def __init__(self, allowlist: set[str] | None = None) -> None:
        self.allowlist = set(allowlist) if allowlist else None
        self.last_intent: str | None = None
        self.last_actions: list[dict] = []
        self.last_intensity: float = 0.7

    def parse(self, text: str, tone: dict | None = None, conversational_guard: bool = True) -> NLUResult:
        clean = (text or "").strip()
        if not clean:
            return NLUResult()

        lang = detect_language(clean)
        emotion, delivery = analyze_emotion(clean, tone)
        low = clean.lower()
        clear_cmd = is_clear_world_command(clean)
        conv = is_conversational_utterance(clean) and not clear_cmd

        # Check context-dependent follow-ups first ("more", "stronger", "stop it", "بیشتر", "کمتر", "بسه")
        if self.last_intent and self.last_actions:
            if re.search(r"\b(more|harder|stronger|heavier|again|louder)\b|(بیشتر|شدیدتر|دوباره|قوی\s?تر)", low):
                self.last_intensity = min(1.0, self.last_intensity + 0.22)
                scaled = []
                for a in self.last_actions:
                    b = dict(a)
                    if "Value" in b and isinstance(b["Value"], (int, float)):
                        b["Value"] = round(min(1.0, float(b["Value"]) + 0.2), 2)
                    scaled.append(b)
                return NLUResult(
                    intents=[self.last_intent],
                    actions=scaled,
                    emotion=emotion,
                    delivery=delivery,
                    language=lang,
                    is_followup=True,
                    mood_delta=-2 if emotion == "angry" else 2,
                    reason=f"Follow-up intensification of '{self.last_intent}'",
                )
            if re.search(r"\b(stop it|undo|cancel|never ?mind|enough of that|less)\b|(کمتر|ولش|بسه|لغو|کافیه)", low):
                return NLUResult(
                    intents=["weather_clear"],
                    actions=[
                        {"CapabilityId": "weather.set_preset", "Option": "Clear"},
                        {"CapabilityId": "weather.set_rain", "Value": 0.0},
                        {"CapabilityId": "weather.set_wind", "Value": 0.14},
                    ],
                    emotion="calm",
                    delivery=delivery,
                    language=lang,
                    is_followup=True,
                    mood_delta=6,
                    reason="Context follow-up: reverting last world change",
                )

        # Jokes should NOT accidentally trigger destructive weather commands!
        if emotion == "amused" and re.search(r"\b(just kidding|jk|only joking|joke)\b|(شوخی کردم|شوخی بود)", low):
            return NLUResult(
                intents=["ignore_joke"],
                actions=[],
                emotion="amused",
                delivery=delivery,
                language=lang,
                mood_delta=4,
                reason="Detected playful joke — no destructive action taken",
            )

        # Conversational guard: questions and small-talk ("How's the weather?", "Nice weather!") must NOT change world state.
        if conversational_guard and conv:
            return NLUResult(
                intents=[],
                actions=[],
                emotion=emotion,
                delivery=delivery,
                language=lang,
                conversational=True,
                clear_command=False,
                ambiguous=False,
                reason="Conversational question or small-talk — not a world command",
            )

        matched_intents: list[str] = []
        matched_actions: list[dict] = []
        seen_caps: set[str] = set()
        mood_sum = 0

        for intent_key, pats, actions, delta in RULE_PATTERNS:
            if any(re.search(pat, low) for pat in pats):
                # Guard negation ("don't make it rain", "do not rain", "بارون نیاد")
                if intent_key == "weather_rain" and re.search(r"\b(don'?t|do\s+not|never|no|stop)\b.{0,14}\b(rain|drizzle|pour|storm)\b|(بارون\s?نیاد|باران\s?نیاد)", low):
                    return NLUResult(
                        intents=["negated_rain"],
                        actions=[],
                        emotion=emotion,
                        delivery=delivery,
                        language=lang,
                        negated=True,
                        reason="Negated rain command — no action taken",
                    )
                matched_intents.append(intent_key)
                mood_sum += delta
                for a in actions:
                    cap = a.get("CapabilityId", "")
                    if self.allowlist and cap not in self.allowlist:
                        continue
                    key = f"{cap}:{a.get('Option', '')}"
                    if key not in seen_caps:
                        seen_caps.add(key)
                        matched_actions.append(dict(a))

        if delivery == "shout":
            mood_sum -= 5
        elif delivery == "whisper":
            mood_sum += 2
        if emotion == "angry":
            mood_sum -= 4
        elif emotion == "excited":
            mood_sum += 5
        elif emotion == "sad":
            mood_sum -= 4

        if matched_intents:
            self.last_intent = matched_intents[0]
            self.last_actions = list(matched_actions)
            self.last_intensity = 0.72

        return NLUResult(
            intents=matched_intents,
            actions=matched_actions,
            emotion=emotion,
            delivery=delivery,
            language=lang,
            conversational=False,
            clear_command=clear_cmd,
            ambiguous=bool(matched_intents and not clear_cmd),
            mood_delta=max(-25, min(25, mood_sum)),
            reason=(
                f"Multi-command ({len(matched_intents)}): {', '.join(matched_intents)}"
                if len(matched_intents) > 1
                else (f"Matched '{matched_intents[0]}'" if matched_intents else "No direct NLU rule match")
            ),
        )
