"""Scene-bound lifecycle manager for local CUDA llama-server.exe with Ollama GGUF blob resolution."""

from __future__ import annotations

import asyncio
import json
import logging
import os
import subprocess
import sys
import time
from pathlib import Path
from typing import Any
from urllib.parse import urlparse

import httpx

from engine.prompt_builder import INVARIANT_SYSTEM_PREFIX

log = logging.getLogger(__name__)


def resolve_ollama_gguf(model_name: str, models_dir: Path | None = None) -> Path | None:
    """Resolves an Ollama model name (e.g. 'qwen3:4b-instruct') to its local GGUF blob path."""
    if not model_name:
        return None
    if models_dir is not None:
        candidate_dirs = [Path(models_dir)]
    else:
        candidate_dirs = [Path.home() / ".ollama" / "models"]
        env_dir = os.environ.get("OLLAMA_MODELS")
        if env_dir:
            env_path = Path(env_dir)
            if env_path not in candidate_dirs:
                candidate_dirs.append(env_path)

    if ":" in model_name:
        repo, tag = model_name.split(":", 1)
    else:
        repo, tag = model_name, "latest"

    for base_dir in candidate_dirs:
        if "/" not in repo:
            manifest_path = base_dir / "manifests" / "registry.ollama.ai" / "library" / repo / tag
        else:
            manifest_path = base_dir / "manifests" / "registry.ollama.ai" / repo / tag

        if not manifest_path.exists():
            continue
        try:
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            for layer in manifest.get("layers", []):
                if layer.get("mediaType") == "application/vnd.ollama.image.model":
                    digest = str(layer.get("digest", ""))
                    if not digest:
                        continue
                    blob_name = digest.replace(":", "-")
                    blob_path = base_dir / "blobs" / blob_name
                    if blob_path.exists() and blob_path.stat().st_size > 1024 * 1024:
                        return blob_path
        except Exception as exc:
            log.warning("Failed to parse Ollama manifest %s: %s", manifest_path, exc)
    return None


class LlamaServerManager:
    """Starts, warms up, tracks, and cleanly stops a local llama-server subprocess bound to scene lifetime."""

    def __init__(self, llm_cfg: dict[str, Any], root_dir: Path | None = None) -> None:
        self.cfg = dict(llm_cfg)
        self.root_dir = root_dir or Path(__file__).resolve().parents[1]
        self.provider = str(llm_cfg.get("provider", "ollama")).lower()
        self.base_url = str(llm_cfg.get("base_url", "http://127.0.0.1:8080")).rstrip("/")
        self.model = str(llm_cfg.get("model", "qwen3:4b-instruct"))
        self.gguf_path_cfg = str(llm_cfg.get("gguf_path", "") or "").strip()
        self.bin_cfg = str(llm_cfg.get("llama_server_bin", "bin/llama/llama-server.exe"))
        self.managed_lifecycle = str(llm_cfg.get("managed_lifecycle", "scene_bound")).lower()
        self.idle_shutdown_sec = float(llm_cfg.get("idle_shutdown_sec", 20.0))
        self.warmup_on_start = bool(llm_cfg.get("warmup_on_start", True))
        self.max_parallel_slots = int(llm_cfg.get("max_parallel_slots", 6))
        self.num_ctx = int(llm_cfg.get("num_ctx", 2048))
        self.n_gpu_layers = int(llm_cfg.get("n_gpu_layers", 99))
        self.kv_cache_type = str(llm_cfg.get("kv_cache_type", "q8_0"))
        self.flash_attn = bool(llm_cfg.get("flash_attn", True))
        self.reasoning_budget = int(llm_cfg.get("reasoning_budget", 0))
        self.startup_timeout_sec = float(llm_cfg.get("startup_timeout_sec", 90.0))
        self.ollama_models_dir = Path(llm_cfg["ollama_models_dir"]) if llm_cfg.get("ollama_models_dir") else None

        parsed = urlparse(self.base_url)
        self.host = parsed.hostname or "127.0.0.1"
        self.port = parsed.port or 8080

        self._proc: subprocess.Popen[bytes] | None = None
        self._lock = asyncio.Lock()
        self._idle_task: asyncio.Task[None] | None = None
        self._started_at: float | None = None
        self._warmed_up = False
        self._last_error: str = ""

    @property
    def is_managed_target(self) -> bool:
        """True only when configured for local managed llama-server (never spawns for test ports like 19999)."""
        if self.provider != "llama_server":
            return False
        if self.managed_lifecycle == "external":
            return False
        if self.host not in ("127.0.0.1", "localhost"):
            return False
        if self.port in (19999,):
            return False
        return True

    def resolve_binary(self) -> Path | None:
        raw = Path(self.bin_cfg)
        candidates = [raw] if raw.is_absolute() else [self.root_dir / raw, self.root_dir.parent / raw]
        for c in candidates:
            if c.exists():
                return c
        return None

    def resolve_gguf(self) -> Path | None:
        if self.gguf_path_cfg:
            p = Path(self.gguf_path_cfg)
            if not p.is_absolute():
                p = self.root_dir / p
            return p if p.exists() else None
        return resolve_ollama_gguf(self.model, models_dir=self.ollama_models_dir)

    def build_command(self, binary: Path, gguf: Path) -> list[str]:
        total_ctx = self.num_ctx * max(1, self.max_parallel_slots)
        cmd = [
            str(binary),
            "-m", str(gguf),
            "--host", self.host,
            "--port", str(self.port),
            "-np", str(self.max_parallel_slots),
            "-c", str(total_ctx),
            "-ngl", str(self.n_gpu_layers),
            "-fa", "on" if self.flash_attn else "off",
            "-ctk", self.kv_cache_type,
            "-ctv", self.kv_cache_type,
            "-cb",
            "--cache-prompt",
            "--slots",
            "--reasoning-budget", str(self.reasoning_budget),
        ]
        return cmd

    def _is_proc_running(self) -> bool:
        return self._proc is not None and self._proc.poll() is None

    async def _probe_health(self) -> bool:
        try:
            async with httpx.AsyncClient(timeout=2.0, trust_env=False) as client:
                r = await client.get(f"{self.base_url}/health")
                return r.status_code == 200
        except Exception:
            return False

    async def warmup(self) -> bool:
        """Runs a 1-token prompt warmup so CUDA kernels and shared system prefix KV cache are hot."""
        try:
            async with httpx.AsyncClient(timeout=45.0, trust_env=False) as client:
                r = await client.post(
                    f"{self.base_url}/v1/chat/completions",
                    json={
                        "model": self.model,
                        "messages": [
                            {"role": "system", "content": INVARIANT_SYSTEM_PREFIX},
                            {"role": "user", "content": "Ready."},
                        ],
                        "max_tokens": 1,
                        "temperature": 0.0,
                        "cache_prompt": True,
                    },
                )
                ok = r.status_code == 200
                self._warmed_up = ok
                return ok
        except Exception as exc:
            log.warning("llama-server warmup failed: %s", exc)
            return False

    async def start(self) -> dict[str, Any]:
        async with self._lock:
            self._cancel_idle_timer()
            if not self.is_managed_target:
                return self.status()
            if await self._probe_health():
                if self.warmup_on_start and not self._warmed_up:
                    await self.warmup()
                return self.status()

            binary = self.resolve_binary()
            if binary is None:
                self._last_error = f"llama-server binary not found: {self.bin_cfg}"
                log.warning(self._last_error)
                return self.status()

            gguf = self.resolve_gguf()
            if gguf is None:
                self._last_error = f"GGUF model not found for '{self.model}'"
                log.warning(self._last_error)
                return self.status()

            cmd = self.build_command(binary, gguf)
            creationflags = 0
            if sys.platform == "win32":
                creationflags = getattr(subprocess, "CREATE_NO_WINDOW", 0)

            log.info("Starting managed llama-server: %s", " ".join(cmd))
            try:
                self._proc = subprocess.Popen(
                    cmd,
                    stdout=subprocess.DEVNULL,
                    stderr=subprocess.DEVNULL,
                    creationflags=creationflags,
                )
                self._started_at = time.time()
                self._warmed_up = False
                self._last_error = ""
            except Exception as exc:
                self._last_error = str(exc)
                log.exception("Failed to spawn llama-server")
                return self.status()

            deadline = time.monotonic() + self.startup_timeout_sec
            while time.monotonic() < deadline:
                if self._proc.poll() is not None:
                    self._last_error = f"llama-server exited early with code {self._proc.returncode}"
                    self._proc = None
                    return self.status()
                if await self._probe_health():
                    if self.warmup_on_start:
                        await self.warmup()
                    return self.status()
                await asyncio.sleep(0.5)

            self._last_error = f"Timed out waiting for llama-server /health on {self.base_url}"
            return self.status()

    async def ensure_started(self) -> dict[str, Any]:
        if not self.is_managed_target:
            return self.status()
        self._cancel_idle_timer()
        if self._is_proc_running() and await self._probe_health():
            return self.status()
        return await self.start()

    async def stop(self) -> dict[str, Any]:
        async with self._lock:
            self._cancel_idle_timer()
            proc = self._proc
            self._proc = None
            self._warmed_up = False
            self._started_at = None
            if proc is not None and proc.poll() is None:
                log.info("Stopping managed llama-server (PID %s)", proc.pid)
                proc.terminate()
                try:
                    await asyncio.to_thread(proc.wait, 5.0)
                except Exception:
                    try:
                        proc.kill()
                        await asyncio.to_thread(proc.wait, 3.0)
                    except Exception:
                        pass
            return self.status()

    def _cancel_idle_timer(self) -> None:
        if self._idle_task is not None and not self._idle_task.done():
            self._idle_task.cancel()
        self._idle_task = None

    async def _idle_shutdown_coro(self) -> None:
        try:
            await asyncio.sleep(max(0.1, self.idle_shutdown_sec))
            await self.stop()
        except asyncio.CancelledError:
            pass

    async def on_ws_connect(self) -> None:
        self._cancel_idle_timer()
        if self.is_managed_target and self.managed_lifecycle in ("scene_bound", "always"):
            await self.ensure_started()

    def on_ws_disconnect(self, active_client_count: int) -> None:
        if not self.is_managed_target or self.managed_lifecycle != "scene_bound":
            return
        if active_client_count <= 0 and self._is_proc_running():
            self._cancel_idle_timer()
            try:
                loop = asyncio.get_running_loop()
                self._idle_task = loop.create_task(self._idle_shutdown_coro())
            except RuntimeError:
                pass

    def status(self) -> dict[str, Any]:
        gguf = self.resolve_gguf()
        binary = self.resolve_binary()
        return {
            "provider": self.provider,
            "managed_lifecycle": self.managed_lifecycle,
            "is_managed_target": self.is_managed_target,
            "base_url": self.base_url,
            "running": self._is_proc_running(),
            "pid": self._proc.pid if self._is_proc_running() else None,
            "warmed_up": self._warmed_up,
            "started_at": self._started_at,
            "binary_found": binary is not None,
            "binary_path": str(binary) if binary else None,
            "gguf_found": gguf is not None,
            "gguf_path": str(gguf) if gguf else None,
            "max_parallel_slots": self.max_parallel_slots,
            "num_ctx_per_slot": self.num_ctx,
            "n_gpu_layers": self.n_gpu_layers,
            "kv_cache_type": self.kv_cache_type,
            "flash_attn": self.flash_attn,
            "idle_shutdown_sec": self.idle_shutdown_sec,
            "last_error": self._last_error,
        }
