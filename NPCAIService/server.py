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

from engine.llm_client import LLMClient
from engine.memory_store import MiniLMCPUEmbedder, NPCMemoryStore, OllamaEmbedder
from engine.schemas import ActionOutcomeReport, WorldEventPayload
from engine.scheduler import ParallelConversationScheduler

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
        try:
            yield
        finally:
            await llm.aclose()

    app = FastAPI(title="Echoverse NPCAIService", lifespan=lifespan)
    app.state.memory = memory
    app.state.llm = llm
    app.state.scheduler = scheduler
    app.state.profiles = profiles

    @app.get("/health")
    async def health() -> dict[str, Any]:
        llm_health = await llm.health()
        return {
            "type": "service_status",
            "ready": True,
            "traveler_decisions": True,
            "npc_count": len(profiles),
            "embedder": type(embedder).__name__ if embedder else "lexical_fallback",
            "llm": llm_health,
            "scheduler": scheduler.stats(),
        }

    @app.get("/metrics")
    async def metrics() -> dict[str, Any]:
        return {
            "llm": llm.metrics(),
            "scheduler": scheduler.stats(),
            "npc_count": len(profiles),
        }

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

    @app.post("/tts")
    async def post_tts(request: dict) -> Response:
        import base64
        import hashlib
        import subprocess
        from fastapi.responses import Response as _Resp

        text = str(request.get("text", "")).strip()
        npc_id = str(request.get("npc_id", "")).strip()
        emotion = str(request.get("emotion", "calm")).strip().lower()
        if not text:
            raise HTTPException(status_code=400, detail="Missing text")
        if len(text) > 260:
            text = text[:260]

        prof = scheduler.profiles.get(npc_id)
        gender = ((prof.get("gender") if isinstance(prof, dict) else getattr(prof, "gender", "")) or "").lower()
        voice = "Microsoft Zira Desktop" if gender == "female" else "Microsoft David Desktop"
        rate = {"excited": 2, "happy": 1, "angry": 1, "scared": 2, "fear": 2, "sad": -2, "tired": -2}.get(emotion, 0)

        cache_key = hashlib.sha256(f"{voice}|{rate}|{text}".encode("utf-8")).hexdigest()[:20]
        tts_cache: dict = getattr(app.state, "tts_cache", None)
        if tts_cache is None:
            tts_cache = {}
            app.state.tts_cache = tts_cache
        if cache_key in tts_cache:
            return _Resp(content=tts_cache[cache_key], media_type="audio/wav", headers={"X-TTS-Voice": voice, "X-TTS-Cache": "hit"})

        safe_b64 = base64.b64encode(text.encode("utf-8")).decode("ascii")
        ps_script = (
            "Add-Type -AssemblyName System.Speech; "
            "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; "
            f"try {{ $s.SelectVoice('{voice}') }} catch {{}}; "
            f"$s.Rate = {rate}; "
            "$ms = New-Object System.IO.MemoryStream; "
            "$s.SetOutputToWaveStream($ms); "
            f"$t = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String('{safe_b64}')); "
            "$s.Speak($t); "
            "$s.Dispose(); "
            "[System.Convert]::ToBase64String($ms.ToArray())"
        )
        try:
            proc = await asyncio.to_thread(
                subprocess.run,
                ["powershell", "-NoProfile", "-NonInteractive", "-Command", ps_script],
                capture_output=True, text=True, timeout=15,
            )
            if proc.returncode != 0 or not proc.stdout.strip():
                raise RuntimeError(proc.stderr.strip() or "empty TTS output")
            wav_bytes = base64.b64decode(proc.stdout.strip().splitlines()[-1])
        except Exception as exc:
            raise HTTPException(status_code=503, detail=f"Local English TTS unavailable: {exc}")

        if len(tts_cache) >= 64:
            tts_cache.pop(next(iter(tts_cache)))
        tts_cache[cache_key] = wav_bytes
        return _Resp(content=wav_bytes, media_type="audio/wav", headers={"X-TTS-Voice": voice, "X-TTS-Cache": "miss"})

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
            clients.discard(ws)

    return app


def main() -> None:
    cfg = load_config()
    srv = cfg.get("server", {})
    app = create_app(cfg)
    uvicorn.run(app, host=srv.get("host", "127.0.0.1"), port=int(srv.get("port", 8766)))


if __name__ == "__main__":
    main()
