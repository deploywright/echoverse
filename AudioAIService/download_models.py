"""Download lightweight ONNX models for AudioAIService via direct HTTPS streaming."""

from __future__ import annotations

import os
from pathlib import Path
import requests

ROOT = Path(__file__).resolve().parent
MODELS_DIR = ROOT / "models"

FILES = [
    ("yamnet/yamnet.onnx", "https://huggingface.co/jafet21/yamnetonnx/resolve/main/yamnet.onnx"),
    ("yamnet/yamnet_class_map.csv", "https://huggingface.co/jafet21/yamnetonnx/resolve/main/yamnet_class_map.csv"),
    ("minilm/onnx/model_quantized.onnx", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/onnx/model_quantized.onnx"),
    ("minilm/tokenizer.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/tokenizer.json"),
    ("minilm/config.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/config.json"),
    ("minilm/special_tokens_map.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/special_tokens_map.json"),
]


def download_file(dest: Path, url: str) -> None:
    os.makedirs(dest.parent, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 1000:
        print(f"  [SKIP] {dest.name} ({dest.stat().st_size / 1024:.0f} KB)")
        return
    print(f"  [GET]  {dest} ...")
    tmp = dest.with_suffix(dest.suffix + ".part")
    with requests.get(url, stream=True, timeout=60, headers={"User-Agent": "EchoverseAudioAI/1.0"}) as r:
        r.raise_for_status()
        total = 0
        with open(tmp, "wb") as f:
            for chunk in r.iter_content(chunk_size=1024 * 256):
                if chunk:
                    f.write(chunk)
                    total += len(chunk)
    tmp.replace(dest)
    print(f"  [OK]   {dest.name} ({total / 1024 / 1024:.2f} MB)")


def download_all() -> None:
    for rel, url in FILES:
        download_file(MODELS_DIR / rel, url)
    print("All AudioAIService models ready.")


if __name__ == "__main__":
    download_all()
