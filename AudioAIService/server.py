"""Local FastAPI + WebSocket server for Echoverse AudioAIService (127.0.0.1:8765)."""

from __future__ import annotations

import asyncio
import json
import time
from contextlib import asynccontextmanager
from pathlib import Path
from typing import Any

import numpy as np
import uvicorn
from fastapi import FastAPI, HTTPException, WebSocket, WebSocketDisconnect
from pydantic import BaseModel

from ears.audio_ingest import MicrophoneStream, list_input_devices, load_audio_file, play_audio_async
from ears.dsp_features import EnergyVAD, compute_level, detect_fast_cue, estimate_tone
from ears.nonverbal_tagger import YAMNetTagger
from ears.router import DecisionRouter, SoundDecision, VoiceContext
from ears.speech_intent import MiniLMIntentMatcher, WhisperSTT

ROOT = Path(__file__).resolve().parent


def load_config(path: Path | None = None) -> dict:
    cfg_path = path or (ROOT / "config.json")
    with open(cfg_path, "r", encoding="utf-8") as f:
        return json.load(f)


class AudioAIEngine:
    """Unified analyzer handling Live Mic, uploaded audio files, and built-in presets."""

    def __init__(self, config: dict, load_models: bool = True) -> None:
        self.config = config
        self.sr = int(config["server"].get("sample_rate", 16000))
        self.router = DecisionRouter(config)
        vad_cfg = config.get("vad", {})
        self.vad = EnergyVAD(
            sample_rate=self.sr,
            frame_ms=int(vad_cfg.get("frame_ms", 30)),
            rms_threshold=float(vad_cfg.get("rms_threshold", 0.018)),
            min_speech_ms=int(vad_cfg.get("min_speech_ms", 240)),
            silence_hangover_ms=int(vad_cfg.get("silence_hangover_ms", 550)),
            max_utterance_sec=float(vad_cfg.get("max_utterance_sec", 8.0)),
            long_silence_sec=float(vad_cfg.get("long_silence_sec", 20.0)),
        )
        self.vad.echo_guard_margin = float(config.get("routing", {}).get("echo_guard_margin", 0.14))

        self.mode = "muted"  # muted | mic_vad | mic_ptt
        self.ptt_active = False
        self.presets_dir = ROOT / "presets"

        self.yamnet: YAMNetTagger | None = None
        self.intent_matcher: MiniLMIntentMatcher | None = None
        self.whisper: WhisperSTT | None = None
        self.model_errors: dict[str, str] = {}

        if load_models:
            self._init_models()

    def _init_models(self) -> None:
        m = self.config.get("models", {})
        try:
            self.yamnet = YAMNetTagger(ROOT / m["yamnet_onnx"], ROOT / m["yamnet_classes"])
        except Exception as ex:
            self.model_errors["yamnet"] = str(ex)

        try:
            self.intent_matcher = MiniLMIntentMatcher(
                ROOT / m["minilm_onnx"],
                ROOT / m["minilm_tokenizer"],
                self.config.get("speech_intents", {}),
            )
        except Exception as ex:
            self.model_errors["minilm"] = str(ex)

        try:
            self.whisper = WhisperSTT(
                model_size=m.get("whisper_model", "base.en"),
                device=m.get("whisper_device", "auto"),
                compute_type=m.get("whisper_compute_type", "int8_float16"),
            )
        except Exception as ex:
            self.model_errors["whisper"] = str(ex)

    def status_dict(self) -> dict:
        return {
            "type": "service_status",
            "ready": True,
            "mode": self.mode,
            "mood_score": self.router.mood_score,
            "models": {
                "yamnet": self.yamnet is not None,
                "minilm": self.intent_matcher is not None,
                "whisper": self.whisper is not None,
                "whisper_device": self.whisper.device_used if self.whisper else None,
            },
            "model_errors": self.model_errors,
            "voice_context": self.router.get_voice_context(),
            "presets": self.list_presets(),
        }

    def list_presets(self) -> list[dict]:
        if not self.presets_dir.exists():
            return []
        items = []
        for p in sorted(self.presets_dir.glob("*.wav")):
            items.append({"clip_id": p.stem, "filename": p.name, "path": str(p)})
        return items

    def analyze_segment(
        self,
        audio_16k: np.ndarray,
        source: str = "file",
        allow_speech: bool = True,
        now: float | None = None,
    ) -> SoundDecision:
        t_start = time.perf_counter()
        x = np.asarray(audio_16k, dtype=np.float32).reshape(-1)
        if x.size == 0:
            return SoundDecision(source=source, reason="Empty audio")

        tone = estimate_tone(x, self.sr)
        dsp_cue = detect_fast_cue(x, self.sr)

        tags: list[dict] = []
        nv_ms = 0.0
        if self.yamnet is not None:
            tags, nv_ms = self.yamnet.tag(x, self.sr, top_k=8)

        # Decide whether this segment is strongly speech-like
        speech_score = sum(float(t["score"]) for t in tags if t["label"].lower() in {
            "speech", "male speech, man speaking", "female speech, woman speaking",
            "child speech, kid speaking", "narration, monologue", "conversation",
        })
        strong_nv_first = False
        if tags:
            nv_decision_preview = self.router.route_nonverbal(
                tags, source=source, latency_ms=nv_ms, tone=tone, dsp_cue=dsp_cue, now=-1e8
            )
            # If a real non-verbal event wins cleanly AND speech probability is low, take fast path!
            if nv_decision_preview.label in self.router.nonverbal_mappings and nv_decision_preview.confidence >= 0.30 and speech_score < 0.45:
                strong_nv_first = True

        # Check fast non-verbal path first when clearly non-speech
        if strong_nv_first or not allow_speech or self.whisper is None or self.intent_matcher is None:
            decision = self.router.route_nonverbal(tags, source=source, latency_ms=nv_ms, tone=tone, dsp_cue=dsp_cue, now=now)
            decision.latency_ms = (time.perf_counter() - t_start) * 1000.0
            return decision

        # Speech path: only transcribe if YAMNet thinks speech OR tags are unavailable
        if (not tags) or speech_score >= 0.25 or tone.get("duration_sec", 0.0) >= 0.65:
            transcript, det_lang, _stt_ms = self.whisper.transcribe_with_lang(x)
            if transcript:
                intent_key, conf, _top, _im_ms = self.intent_matcher.match(transcript)
                sp_dec = self.router.route_speech(
                    transcript=transcript,
                    intent_key=intent_key,
                    confidence=conf,
                    source=source,
                    latency_ms=(time.perf_counter() - t_start) * 1000.0,
                    tone=tone,
                    top_tags=tags,
                    now=now,
                    language=det_lang,
                )
                # If speech matcher ignored it, still check non-verbal cues (e.g., loud clap/laugh with speech)
                if sp_dec.applied or sp_dec.route == "npc" or sp_dec.label != "ignore_chatter":
                    return sp_dec

        decision = self.router.route_nonverbal(tags, source=source, latency_ms=nv_ms, tone=tone, dsp_cue=dsp_cue, now=now)
        decision.latency_ms = (time.perf_counter() - t_start) * 1000.0
        return decision

    def analyze_file(self, path: str | Path, play_audio: bool = False, source: str = "file") -> dict:
        audio = load_audio_file(path, self.sr)
        if play_audio:
            play_audio_async(audio, self.sr)
        level = compute_level(audio[: min(len(audio), 4096)], self.sr).to_dict(source=source)
        decision = self.analyze_segment(audio, source=source, allow_speech=True)
        return {"level": level, "event": decision.to_dict()}


class AnalyzeFileRequest(BaseModel):
    path: str
    play_audio: bool = False


class VoiceContextRequest(BaseModel):
    focused_npc_id: str | None = None
    focused_npc_name: str | None = None
    focused_npc_distance: float | None = None
    facing_dot: float | None = None
    active_conversation_npc_id: str | None = None
    locked_npc_id: str | None = None
    weather: str = "Clear"


class AnalyzeTextRequest(BaseModel):
    text: str
    loudness: str = "normal"
    voice_context: VoiceContextRequest | None = None


class SensitivityRequest(BaseModel):
    sensitivity: float


class DeviceRequest(BaseModel):
    device_id: int | None = None


def create_app(config: dict | None = None, load_models: bool = True) -> FastAPI:
    cfg = config or load_config()
    engine = AudioAIEngine(cfg, load_models=load_models)
    clients: set[WebSocket] = set()
    mic = MicrophoneStream(sample_rate=engine.sr, frame_ms=int(cfg["vad"].get("frame_ms", 30)))
    stop_event = asyncio.Event()
    owner = None
    generation = 0

    def mute():
        nonlocal owner, generation
        owner = None
        generation += 1
        engine.mode = "muted"
        engine.ptt_active = False
        mic.stop()
        engine.vad.discard_pending()
        while not mic.frames.empty():
            mic.frames.get_nowait()

    async def broadcast(payload: dict) -> None:
        if not clients:
            return
        msg = json.dumps(payload)
        dead: list[WebSocket] = []
        for ws in list(clients):
            try:
                await ws.send_text(msg)
            except Exception:
                dead.append(ws)
        for ws in dead:
            clients.discard(ws)

    async def mic_loop() -> None:
        emit_interval = 1.0 / max(5.0, float(cfg["server"].get("level_emit_hz", 24)))
        last_emit = 0.0
        while not stop_event.is_set():
            if engine.mode == "muted":
                if mic.running:
                    mic.stop()
                await asyncio.sleep(0.05)
                continue

            if not mic.running:
                try:
                    mic.start()
                except Exception:
                    await asyncio.sleep(0.5)
                    continue

            try:
                frame = mic.frames.get_nowait()
            except Exception:
                await asyncio.sleep(0.01)
                continue

            if engine.mode == "mic_ptt" and not engine.ptt_active:
                continue

            session = generation
            now = time.monotonic()
            if now - last_emit >= emit_interval:
                last_emit = now
                lvl = compute_level(frame, engine.sr)
                await broadcast(lvl.to_dict(source="mic"))

            if session != generation:
                continue
            event_kind, seg = engine.vad.push_frame(frame)
            if event_kind == "long_silence":
                dec = engine.router.route_long_silence(source="mic")
                await broadcast(dec.to_dict())
            elif event_kind == "segment" and seg is not None:
                dec = await asyncio.to_thread(engine.analyze_segment, seg, "mic", True)
                if session == generation:
                    await broadcast(dec.to_dict())

    @asynccontextmanager
    async def lifespan(_app: FastAPI):
        task = asyncio.create_task(mic_loop())
        try:
            yield
        finally:
            stop_event.set()
            mic.stop()
            task.cancel()
            try:
                await task
            except (asyncio.CancelledError, Exception):
                pass

    app = FastAPI(title="Echoverse AudioAIService", lifespan=lifespan)
    app.state.engine = engine

    @app.get("/health")
    def health() -> dict[str, Any]:
        return engine.status_dict()

    @app.get("/presets")
    def presets() -> list[dict]:
        return engine.list_presets()

    @app.get("/devices")
    def devices() -> dict[str, Any]:
        return {"devices": list_input_devices(), "selected": mic.device}

    @app.post("/device")
    def set_device(req: DeviceRequest) -> dict[str, Any]:
        was_running = mic.running
        mic.stop()
        mic.device = req.device_id
        if was_running:
            try:
                mic.start()
            except Exception:
                pass
        return {"selected": mic.device}

    @app.post("/sensitivity")
    def set_sensitivity(req: SensitivityRequest) -> dict[str, Any]:
        sens = float(np.clip(req.sensitivity, 0.05, 1.0))
        engine.vad.rms_threshold = float(0.055 - sens * 0.045)
        return {"sensitivity": round(sens, 2), "rms_threshold": round(engine.vad.rms_threshold, 4)}

    @app.get("/metrics")
    def metrics() -> dict[str, Any]:
        return {
            "mode": engine.mode,
            "mood_score": engine.router.mood_score,
            "rms_threshold": round(engine.vad.rms_threshold, 4),
            "whisper_model": cfg.get("models", {}).get("whisper_model", "base.en"),
            "whisper_device": getattr(engine.whisper, "device_used", "none") if engine.whisper else "none",
            "selected_device": mic.device,
            "voice_context": engine.router.get_voice_context(),
            "clients": len(clients),
        }

    @app.get("/voice_context")
    def get_voice_context() -> dict[str, Any]:
        return engine.router.get_voice_context()

    @app.post("/voice_context")
    def post_voice_context(req: VoiceContextRequest) -> dict[str, Any]:
        return engine.router.set_voice_context(req.model_dump())

    @app.post("/analyze_text")
    async def analyze_text_endpoint(req: AnalyzeTextRequest) -> dict[str, Any]:
        t0 = time.perf_counter()
        intent_key, conf = ("ignore_chatter", 0.0)
        if engine.intent_matcher is not None:
            intent_key, conf, _top, _ms = await asyncio.to_thread(engine.intent_matcher.match, req.text)
        vc = VoiceContext(**req.voice_context.model_dump()) if req.voice_context is not None else None
        dec = await asyncio.to_thread(
            engine.router.route_speech,
            transcript=req.text,
            intent_key=intent_key,
            confidence=conf,
            source="text",
            latency_ms=(time.perf_counter() - t0) * 1000.0,
            tone={"loudness": req.loudness},
            voice_context=vc,
        )
        await broadcast(dec.to_dict())
        return dec.to_dict()

    @app.post("/analyze_file")
    async def analyze_file_endpoint(req: AnalyzeFileRequest) -> dict[str, Any]:
        try:
            res = await asyncio.to_thread(engine.analyze_file, req.path, req.play_audio, "file")
        except FileNotFoundError as ex:
            raise HTTPException(status_code=404, detail=str(ex)) from ex
        await broadcast(res["level"])
        await broadcast(res["event"])
        return res

    @app.websocket("/ws")
    async def ws_endpoint(ws: WebSocket) -> None:
        nonlocal owner
        await ws.accept()
        clients.add(ws)
        await ws.send_text(json.dumps(engine.status_dict()))
        try:
            while True:
                raw = await ws.receive_text()
                data = json.loads(raw)
                msg_type = data.get("type", "")
                if msg_type == "set_mode":
                    mode = str(data.get("mode", "muted"))
                    if mode == "muted":
                        mute()
                    elif mode in ("mic_vad", "mic_ptt"):
                        if owner is not None and owner is not ws:
                            await ws.send_json({"type": "error", "message": "Microphone in use"})
                            continue
                        owner = ws
                        engine.mode = mode
                    if "sensitivity" in data:
                        sens = float(np.clip(float(data["sensitivity"]), 0.05, 1.0))
                        engine.vad.rms_threshold = float(0.055 - sens * 0.045)
                    if "ducking_level" in data:
                        engine.vad.game_audio_level = float(np.clip(float(data["ducking_level"]), 0.0, 1.0))
                    if "ptt_active" in data:
                        engine.ptt_active = bool(data["ptt_active"])
                    await ws.send_text(json.dumps(engine.status_dict()))
                elif msg_type == "analyze_file":
                    path = data.get("path", "")
                    play = bool(data.get("play_audio", False))
                    res = await asyncio.to_thread(engine.analyze_file, path, play, "file")
                    await broadcast(res["level"])
                    await broadcast(res["event"])
                elif msg_type == "play_preset":
                    clip_id = str(data.get("clip_id", ""))
                    target = engine.presets_dir / f"{clip_id}.wav"
                    if target.exists():
                        res = await asyncio.to_thread(engine.analyze_file, target, bool(data.get("play_audio", True)), "preset")
                        await broadcast(res["level"])
                        await broadcast(res["event"])
                    else:
                        await ws.send_text(json.dumps({"type": "error", "message": f"Unknown preset '{clip_id}'"}))
                elif msg_type == "set_voice_context":
                    updated = engine.router.set_voice_context(data.get("payload", data))
                    if data.get("ack"):
                        await ws.send_json({"type": "voice_context_updated", "voice_context": updated})
                elif msg_type == "ping":
                    await ws.send_text(json.dumps({"type": "pong", "mood_score": engine.router.mood_score}))
        except WebSocketDisconnect:
            pass
        finally:
            clients.discard(ws)
            if owner is ws:
                mute()

    return app


def main() -> None:
    cfg = load_config()
    srv = cfg.get("server", {})
    app = create_app(cfg, load_models=True)
    uvicorn.run(app, host=srv.get("host", "127.0.0.1"), port=int(srv.get("port", 8765)))


if __name__ == "__main__":
    main()
