"""Local Uvicorn host with a private shutdown signal per launcher invocation."""
import asyncio
import os
from pathlib import Path
import sys
import uvicorn


async def run(folder, token):
    if folder not in ("AudioAIService", "NPCAIService"):
        raise ValueError("Unknown service")
    if len(token) != 32 or any(x not in "0123456789abcdef" for x in token):
        raise ValueError("Invalid launch identifier")
    directory = Path(__file__).resolve().parents[1] / folder
    if Path.cwd().resolve() != directory:
        raise RuntimeError("Incorrect working directory")
    sys.path.insert(0, str(directory))
    import server

    port = 8765 if folder == "AudioAIService" else 8766
    cfg = server.load_config()
    if cfg["server"]["port"] != port:
        raise ValueError("Port mismatch with Unity")
    app = server.create_app(cfg, load_models=True) if port == 8765 else server.create_app(cfg)
    instance = uvicorn.Server(uvicorn.Config(app, host="127.0.0.1", port=port,
                                             timeout_graceful_shutdown=10))
    signal = Path(os.environ["LOCALAPPDATA"]) / "Echoverse" / "Owned" / (token + ".stop")

    async def monitor():
        while not signal.exists():
            await asyncio.sleep(.25)
        instance.should_exit = True

    watcher = asyncio.create_task(monitor())
    try:
        await instance.serve()
    finally:
        watcher.cancel()
        await asyncio.gather(watcher, return_exceptions=True)


if __name__ == "__main__":
    asyncio.run(run(*sys.argv[1:]))
