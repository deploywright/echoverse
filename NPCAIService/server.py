"""Local FastAPI + WebSocket server for Echoverse NPCAIService (127.0.0.1:8766)."""

from __future__ import annotations

import asyncio
import json
from contextlib import asynccontextmanager
from pathlib import Path
from typing import Any

import uvicorn
from fastapi import FastAPI, HTTPException, WebSocket, WebSocketDisconnect
from fastapi.responses import Response
from pydantic import BaseModel

from engine.llama_manager import LlamaServerManager
from engine.llm_client import LLMClient
from engine.memory_store import MiniLMCPUEmbedder, NPCMemoryStore, OllamaEmbedder
from engine.schemas import (
    ActionOutcomeReport,
    PlayerSpatialTelemetry,
    PlayerSpeakRequest,
    VoiceRouteRequest,
    WorldEventPayload,
)
from engine.scheduler import ParallelConversationScheduler
from engine.tts_engine import PiperTTSEngine

ROOT = Path(__file__).resolve().parent


def load_config(path: Path | None = None) -> dict:
    with open(path or (ROOT / "config.json"), "r", encoding="utf-8") as f:
        return json.load(f)


def load_profiles(path: Path | None = None) -> list[dict]:
    with open(path or (ROOT / "data" / "npcs.json"), "r", encoding="utf-8") as f:
        return json.load(f)


def build_embedder(config: dict):
    mem_cfg = config.get("memory", {})
    mode = str(mem_cfg.get("embedder", "minilm_onnx")).lower()
    if mode == "minilm_onnx":
        try:
            return MiniLMCPUEmbedder(ROOT / mem_cfg["minilm_onnx"], ROOT / mem_cfg["minilm_tokenizer"])
        except Exception:
            return None
    if mode == "ollama":
        llm_cfg = config.get("llm", {})
        return OllamaEmbedder(llm_cfg.get("base_url", "http://127.0.0.1:11434"), mem_cfg.get("ollama_embedding_model", "qwen3-embedding:0.6b"))
    return None


class ConverseRequest(BaseModel):
    npc_a: str
    npc_b: str
    participants: list[str] | None = None
    event: str = "Quiet afternoon market chatter."
    weather: str = "Clear"
    hour: float = 12.0
    season: str = "Spring"
    mood_score: int = 0
    turns: int = 2


class TurnRequest(BaseModel):
    npc_id: str
    target_npc_id: str
    event: str
    last_partner_line: str = ""
    weather: str = "Clear"
    hour: float = 12.0
    season: str = "Spring"
    mood_score: int = 0


class ModelSwitchRequest(BaseModel):
    model: str
    fast_model: str | None = None


def create_app(config: dict | None = None, memory_dir: Path | None = None) -> FastAPI:
    cfg = config or load_config()
    profiles = load_profiles()
    embedder = build_embedder(cfg)
    mem_dir = memory_dir or (ROOT / cfg.get("memory", {}).get("dir", "memory"))
    memory = NPCMemoryStore(
        profiles=profiles,
        memory_dir=mem_dir,
        max_memories=int(cfg.get("memory", {}).get("max_memories_per_npc", 60)),
        embedder=embedder,
    )
    llm = LLMClient(cfg.get("llm", {}))
    llama_manager = LlamaServerManager(cfg.get("llm", {}), root_dir=ROOT)
    tts_engine = PiperTTSEngine(cfg.get("tts", {}), root_dir=ROOT)
    scheduler = ParallelConversationScheduler(profiles=profiles, memory=memory, llm=llm, config=cfg)
    clients: set[WebSocket] = set()

    async def broadcast(payload: dict) -> None:
        if not clients:
            return
        msg = json.dumps(payload, ensure_ascii=False)
        dead: list[WebSocket] = []
        for ws in list(clients):
            try:
                await ws.send_text(msg)
            except Exception:
                dead.append(ws)
        for ws in dead:
            clients.discard(ws)

    @asynccontextmanager
    async def lifespan(_app: FastAPI):
        if llama_manager.is_managed_target and llama_manager.managed_lifecycle == "always":
            await llama_manager.start()
        try:
            yield
        finally:
            await llama_manager.stop()
            await llm.aclose()

    app = FastAPI(title="Echoverse NPCAIService", lifespan=lifespan)
    app.state.memory = memory
    app.state.llm = llm
    app.state.llama_manager = llama_manager
    app.state.tts_engine = tts_engine
    app.state.scheduler = scheduler
    app.state.profiles = profiles

    @app.get("/health")
    async def health() -> dict[str, Any]:
        llm_health = await llm.health()
        return {
            "type": "service_status",
            "ready": True,
            "traveler_decisions": True,
            "player_dialogue": True,
            "npc_count": len(profiles),
            "embedder": type(embedder).__name__ if embedder else "lexical_fallback",
            "llm": llm_health,
            "engine": llama_manager.status(),
            "tts": tts_engine.status(),
            "scheduler": scheduler.stats(),
        }

    @app.get("/metrics")
    async def metrics() -> dict[str, Any]:
        return {
            "llm": llm.metrics(),
            "engine": llama_manager.status(),
            "slots": await llm.slots_status(),
            "tts": tts_engine.status(),
            "scheduler": scheduler.stats(),
            "npc_count": len(profiles),
        }

    @app.get("/engine/status")
    async def engine_status() -> dict[str, Any]:
        return {
            "engine": llama_manager.status(),
            "slots": await llm.slots_status(),
            "llm": await llm.health(),
        }

    @app.post("/engine/start")
    async def engine_start() -> dict[str, Any]:
        return await llama_manager.start()

    @app.post("/engine/stop")
    async def engine_stop() -> dict[str, Any]:
        return await llama_manager.stop()

    @app.post("/config/model")
    def switch_model(req: ModelSwitchRequest) -> dict[str, Any]:
        llm.set_model(req.model, req.fast_model)
        return {"model": llm.model, "fast_model": llm.fast_model}

    @app.get("/npcs")
    def list_npcs() -> list[dict]:
        out = []
        for p in profiles:
            st = memory.load(p["npc_id"])
            out.append({
                "npc_id": p["npc_id"],
                "name": p["name"],
                "settlement": p["settlement"],
                "trade": p["trade"],
                "age": p.get("age"),
                "gender": p.get("gender", ""),
                "home_id": p.get("home_id", ""),
                "mood_score": st["mood_score"],
                "reputation": st.get("reputation", 0),
                "current_action": st["current_action"],
                "current_location": st["current_location"],
                "memory_count": len(st.get("memories", [])),
                "short_term_goal": st.get("goals", {}).get("short_term", ""),
            })
        return out

    @app.get("/npcs/{npc_id}/inspector")
    def inspect_npc(npc_id: str) -> dict:
        if npc_id not in memory.profiles:
            raise HTTPException(status_code=404, detail=f"Unknown NPC '{npc_id}'")
        prof = memory.profiles[npc_id]
        st = memory.load(npc_id)
        friends = [k for k, v in st.get("trust", {}).items() if v >= 15]
        enemies = [k for k, v in st.get("trust", {}).items() if v <= -10]
        return {
            "profile": prof,
            "state": st,
            "friends": friends,
            "enemies": enemies,
        }

    @app.get("/npcs/{npc_id}/memory")
    def get_memory(npc_id: str) -> dict:
        if npc_id not in memory.profiles:
            raise HTTPException(status_code=404, detail=f"Unknown NPC '{npc_id}'")
        return memory.load(npc_id)

    @app.post("/npcs/{npc_id}/outcome")
    def post_outcome(npc_id: str, report: ActionOutcomeReport) -> dict:
        if npc_id not in memory.profiles:
            raise HTTPException(status_code=404, detail=f"Unknown NPC '{npc_id}'")
        report.npc_id = npc_id
        res = scheduler.report_action_outcome(report)
        return {"ok": res is not None, "memory_count": len(res.get("memories", [])) if res else 0}

    @app.post("/npcs/{npc_id}/reset_memory")
    def reset_npc_memory(npc_id: str) -> dict:
        if npc_id not in memory.profiles:
            raise HTTPException(status_code=404, detail=f"Unknown NPC '{npc_id}'")
        return memory.reset_npc(npc_id)

    @app.post("/reset_memories")
    def reset_all_memories() -> dict:
        return {"reset_count": memory.reset_all()}

    @app.get("/snapshot")
    def export_snapshot() -> dict:
        return {"version": 2, "npcs": memory.export_snapshot()}

    @app.post("/snapshot/restore")
    def restore_snapshot(payload: dict) -> dict:
        npcs = payload.get("npcs", payload)
        if not isinstance(npcs, dict):
            raise HTTPException(status_code=400, detail="Snapshot must contain an 'npcs' dictionary")
        if payload.get("version", 2) not in (1, 2):
            raise HTTPException(status_code=400, detail="Unsupported snapshot version")
        try:
            return {"restored": memory.import_snapshot(npcs)}
        except (ValueError, TypeError, AttributeError, KeyError) as exc:
            raise HTTPException(status_code=400, detail="Invalid resident snapshot") from exc

    @app.post("/tts/warmup")
    async def post_tts_warmup() -> dict:
        warmed = await asyncio.to_thread(tts_engine.warmup)
        return {"warmed": warmed, "tts": tts_engine.status()}

    @app.post("/tts")
    async def post_tts(request: dict) -> Response:
        text = str(request.get("text", "")).strip()
        npc_id = str(request.get("npc_id", "")).strip()
        emotion = str(request.get("emotion", "calm")).strip().lower()
        if not text:
            raise HTTPException(status_code=400, detail="Missing text")
        if len(text) > 260:
            text = text[:260]

        prof = scheduler.profiles.get(npc_id)
        gender = ((prof.get("gender") if isinstance(prof, dict) else getattr(prof, "gender", "")) or "male").lower()
        try:
            wav_bytes, voice, latency_ms, cache_hit, engine_used = await asyncio.to_thread(
                tts_engine.synthesize, text, gender, emotion
            )
        except Exception as exc:
            raise HTTPException(status_code=503, detail=f"Local English TTS unavailable: {exc}")

        return Response(
            content=wav_bytes,
            media_type="audio/wav",
            headers={
                "X-TTS-Voice": voice,
                "X-TTS-Cache": "hit" if cache_hit else "miss",
                "X-TTS-Engine": engine_used,
                "X-TTS-Latency-Ms": str(latency_ms),
            },
        )

    @app.post("/player/speak")
    async def post_player_speak(req: PlayerSpeakRequest) -> dict:
        if req.npc_id not in scheduler.profiles:
            raise HTTPException(status_code=404, detail=f"Unknown npc_id '{req.npc_id}'")
        evt = await scheduler.run_player_turn(req, emit=broadcast)
        return evt.model_dump()

    @app.post("/player/end_conversation")
    def post_player_end_conversation(payload: dict | None = None) -> dict:
        npc_id = (payload or {}).get("npc_id")
        return scheduler.end_player_conversation(npc_id)

    @app.post("/player/spatial")
    def post_player_spatial(telemetry: PlayerSpatialTelemetry) -> dict:
        return scheduler.update_player_spatial(telemetry)

    @app.post("/route/classify")
    async def post_route_classify(req: VoiceRouteRequest) -> dict:
        decision = await scheduler.classify_voice_route(req)
        return decision.model_dump()

    @app.post("/event")
    async def post_event(payload: WorldEventPayload) -> dict:
        return await scheduler.dispatch_world_event(payload, emit=broadcast)

    @app.post("/converse")
    async def post_converse(req: ConverseRequest) -> dict:
        if req.npc_a not in scheduler.profiles or req.npc_b not in scheduler.profiles:
            raise HTTPException(status_code=404, detail="Unknown npc_a or npc_b")
        world_ctx = {"weather": req.weather, "hour": req.hour, "season": req.season, "mood_score": req.mood_score}
        return await scheduler.run_conversation(
            req.npc_a, req.npc_b, req.event, world_ctx, turns=req.turns, emit=broadcast, participants=req.participants
        )

    @app.post("/turn")
    async def post_turn(req: TurnRequest) -> dict:
        if req.npc_id not in scheduler.profiles or req.target_npc_id not in scheduler.profiles:
            raise HTTPException(status_code=404, detail="Unknown npc_id or target_npc_id")
        world_ctx = {"weather": req.weather, "hour": req.hour, "season": req.season, "mood_score": req.mood_score}
        evt = await scheduler.run_turn(
            speaker_id=req.npc_id,
            partner_id=req.target_npc_id,
            event_desc=req.event,
            world_context=world_ctx,
            conversation_id="single_turn",
            turn_index=0,
            last_partner_line=req.last_partner_line,
            emit=broadcast,
        )
        return evt.model_dump()

    @app.websocket("/ws")
    async def ws_endpoint(ws: WebSocket) -> None:
        await ws.accept()
        clients.add(ws)
        asyncio.create_task(llama_manager.on_ws_connect())
        if llama_manager.is_managed_target and cfg.get("tts", {}).get("warmup_on_start", True) and not tts_engine._voices:
            asyncio.create_task(asyncio.to_thread(tts_engine.warmup))
        await ws.send_text(json.dumps(await health(), ensure_ascii=False))
        try:
            while True:
                raw = await ws.receive_text()
                data = json.loads(raw)
                msg_type = data.get("type", "")
                if msg_type == "world_event":
                    payload = WorldEventPayload.model_validate(data.get("payload", data))
                    asyncio.create_task(scheduler.dispatch_world_event(payload, emit=broadcast))
                elif msg_type == "encounter":
                    if data.get("who") in scheduler.profiles and data.get("other") in scheduler.profiles:
                        memory.encounter(data["who"], data["other"], data.get("action"))
                elif msg_type == "action_outcome":
                    try:
                        report = ActionOutcomeReport.model_validate(data.get("payload", data))
                        scheduler.report_action_outcome(report)
                    except Exception:
                        pass
                elif msg_type == "player_speak":
                    try:
                        req = PlayerSpeakRequest.model_validate(data.get("payload", data))
                        asyncio.create_task(scheduler.run_player_turn(req, emit=broadcast))
                    except Exception as exc:
                        await ws.send_json({"type": "error", "source": "player_speak", "detail": str(exc)})
                elif msg_type == "player_end_conversation":
                    res = scheduler.end_player_conversation(data.get("npc_id"))
                    await ws.send_json({"type": "player_conversation_ended", **res})
                elif msg_type == "player_spatial":
                    try:
                        tel = PlayerSpatialTelemetry.model_validate(data.get("payload", data))
                        scheduler.update_player_spatial(tel)
                    except Exception:
                        pass
                elif msg_type == "route_classify":
                    try:
                        req = VoiceRouteRequest.model_validate(data.get("payload", data))
                        async def _reply_route(r=req):
                            dec = await scheduler.classify_voice_route(r)
                            try:
                                await ws.send_json({"type": "route_decision", "request_id": data.get("request_id"), **dec.model_dump()})
                            except Exception:
                                pass
                        asyncio.create_task(_reply_route())
                    except Exception as exc:
                        await ws.send_json({"type": "error", "source": "route_classify", "detail": str(exc)})
                elif msg_type == "engine_start":
                    st = await llama_manager.start()
                    await ws.send_json({"type": "engine_status", "engine": st})
                elif msg_type == "engine_stop":
                    st = await llama_manager.stop()
                    await ws.send_json({"type": "engine_status", "engine": st})
                elif msg_type in ("consider","travel_decision"):
                    async def reply(message):
                        try:
                            await ws.send_json(message)
                        except Exception:
                            pass
                    handler = scheduler.consider if msg_type == "consider" else scheduler.travel_decision
                    asyncio.create_task(handler(data, reply))
                elif msg_type in ("converse", "converse_group"):
                    req = ConverseRequest.model_validate(data)
                    world_ctx = {"weather": req.weather, "hour": req.hour, "season": req.season, "mood_score": req.mood_score}
                    asyncio.create_task(
                        scheduler.run_conversation(
                            req.npc_a, req.npc_b, req.event, world_ctx,
                            turns=req.turns, emit=broadcast, participants=req.participants,
                        )
                    )
                elif msg_type == "ping":
                    await ws.send_text(json.dumps({"type": "pong", "stats": scheduler.stats()}))
                elif msg_type == "reset_memories":
                    count = memory.reset_all()
                    await ws.send_text(json.dumps({"type": "memories_reset", "count": count}))
        except WebSocketDisconnect:
            pass
        finally:
            clients.discard(ws)
            llama_manager.on_ws_disconnect(len(clients))

    return app


def main() -> None:
    cfg = load_config()
    srv = cfg.get("server", {})
    app = create_app(cfg)
    uvicorn.run(app, host=srv.get("host", "127.0.0.1"), port=int(srv.get("port", 8766)))


if __name__ == "__main__":
    main()
