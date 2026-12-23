"""Download zero-VRAM CPU models for NPCAIService: MiniLM ONNX embedder and Piper ONNX English voices."""

from __future__ import annotations

import os
import shutil
from pathlib import Path
import requests

ROOT = Path(__file__).resolve().parent
MODELS_DIR = ROOT / "models" / "minilm"
PIPER_DIR = ROOT / "models" / "piper"
REPO_ROOT = ROOT.parent
AUDIO_MINILM_DIR = REPO_ROOT / "AudioAIService" / "models" / "minilm"

FILES = [
    ("onnx/model_quantized.onnx", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/onnx/model_quantized.onnx"),
    ("tokenizer.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/tokenizer.json"),
    ("config.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/config.json"),
    ("special_tokens_map.json", "https://huggingface.co/Xenova/all-MiniLM-L6-v2/resolve/main/special_tokens_map.json"),
]

# Permissively licensed English Piper voices (CC0 / CC BY 4.0)
PIPER_FILES = [
    ("en_US-joe-medium.onnx", "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/joe/medium/en_US-joe-medium.onnx"),
    ("en_US-joe-medium.onnx.json", "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/joe/medium/en_US-joe-medium.onnx.json"),
    ("en_GB-alba-medium.onnx", "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_GB/alba/medium/en_GB-alba-medium.onnx"),
    ("en_GB-alba-medium.onnx.json", "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_GB/alba/medium/en_GB-alba-medium.onnx.json"),
]


def ensure_file(dest_dir: Path, rel: str, url: str, sibling_dir: Path | None = None) -> None:
    dest = dest_dir / rel
    os.makedirs(dest.parent, exist_ok=True)
    min_bytes = 100 if dest.suffix == ".json" else 1000
    if dest.exists() and dest.stat().st_size > min_bytes:
        print(f"  [SKIP] {dest.relative_to(ROOT)} ({dest.stat().st_size / 1024:.0f} KB)")
        return

    if sibling_dir is not None:
        sibling = sibling_dir / rel
        if sibling.exists() and sibling.stat().st_size > min_bytes:
            shutil.copy2(sibling, dest)
            print(f"  [COPY] {dest.relative_to(ROOT)} from sibling cache ({dest.stat().st_size / 1024:.0f} KB)")
            return

    print(f"  [GET]  {dest.relative_to(ROOT)} ...")
    tmp = dest.with_suffix(dest.suffix + ".part")
    with requests.get(url, stream=True, timeout=60, headers={"User-Agent": "EchoverseNPCAI/1.0"}) as r:
        r.raise_for_status()
        with open(tmp, "wb") as f:
            for chunk in r.iter_content(chunk_size=1024 * 256):
                if chunk:
                    f.write(chunk)
    tmp.replace(dest)
    print(f"  [OK]   {dest.relative_to(ROOT)} ({dest.stat().st_size / 1024 / 1024:.2f} MB)")


def main() -> None:
    for rel, url in FILES:
        ensure_file(MODELS_DIR, rel, url, sibling_dir=AUDIO_MINILM_DIR)
    for rel, url in PIPER_FILES:
        ensure_file(PIPER_DIR, rel, url)
    print("NPCAIService MiniLM ONNX + Piper ONNX voices ready.")


if __name__ == "__main__":
    main()
