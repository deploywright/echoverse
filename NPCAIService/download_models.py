"""Download zero-VRAM CPU embedding model (all-MiniLM-L6-v2 quantized ONNX) for NPC memory retrieval."""

from __future__ import annotations

import os
import shutil
from pathlib import Path
import requests

ROOT = Path(__file__).resolve().parent
MODELS_DIR = ROOT / "models" / "minilm"
REPO_ROOT = ROOT.parent
AUDIO_MINILM_DIR = REPO_ROOT / "AudioAIService" / "models" / "minilm"

FILES = [
    ("onnx/model_quantized.onnx", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/onnx/model_quantized.onnx"),
    ("tokenizer.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/tokenizer.json"),
    ("config.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/config.json"),
    ("special_tokens_map.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/special_tokens_map.json"),
]


def ensure_file(rel: str, url: str) -> None:
    dest = MODELS_DIR / rel
    os.makedirs(dest.parent, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 1000:
        print(f"  [SKIP] {rel} ({dest.stat().st_size / 1024:.0f} KB)")
        return

    sibling = AUDIO_MINILM_DIR / rel
    if sibling.exists() and sibling.stat().st_size > 1000:
        shutil.copy2(sibling, dest)
        print(f"  [COPY] {rel} from sibling cache ({dest.stat().st_size / 1024:.0f} KB)")
        return

    print(f"  [GET]  {rel} ...")
    tmp = dest.with_suffix(dest.suffix + ".part")
    with requests.get(url, stream=True, timeout=60, headers={"User-Agent": "EchoverseNPCAI/1.0"}) as r:
        r.raise_for_status()
        with open(tmp, "wb") as f:
            for chunk in r.iter_content(chunk_size=1024 * 256):
                if chunk:
                    f.write(chunk)
    tmp.replace(dest)
    print(f"  [OK]   {rel} ({dest.stat().st_size / 1024 / 1024:.2f} MB)")


def main() -> None:
    for rel, url in FILES:
        ensure_file(rel, url)
    print("NPCAIService MiniLM ONNX ready.")


if __name__ == "__main__":
    main()
