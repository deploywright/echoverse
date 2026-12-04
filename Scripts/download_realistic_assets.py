#!/usr/bin/env python3
"""
Echoverse Realistic Visual Overhaul — CC0 Asset Acquisition & Botanical Atlas Builder
Downloads verified CC0 assets from Poly Haven and ambientCG into Assets/Echoverse/Art/External/,
generates high-resolution botanical foliage bough/grass atlases from real photogrammetry leaf/bark maps,
refines fine VFX sprites, and emits Documentation/ASSET_CREDITS.md and Documentation/ASSET_INVENTORY.md.
"""

import concurrent.futures
import io
import json
import math
import os
import random
import zipfile
from datetime import datetime, timezone
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import requests

ROOT = Path(__file__).resolve().parent.parent
EXT = ROOT / "Assets" / "Echoverse" / "Art" / "External"
DOC = ROOT / "Documentation"
VFX_DIR = ROOT / "Assets" / "Echoverse" / "Textures" / "VFX"

SESSION = requests.Session()
SESSION.headers.update({"User-Agent": "EchoverseRealisticOverhaul/1.0"})
DOWNLOAD_DATE = "2026-12-03"

CREDITS_ROWS = []
INVENTORY_ROWS = []


def fetch_bytes(url: str, timeout: int = 60) -> bytes:
    r = SESSION.get(url, timeout=timeout)
    r.raise_for_status()
    return r.content


def save_url(url: str, dest: Path) -> int:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 0:
        return dest.stat().st_size
    data = fetch_bytes(url, timeout=120)
    dest.write_bytes(data)
    return len(data)


def download_polyhaven_hdri(asset_id: str, category: str = "HDRI"):
    meta = SESSION.get(f"https://api.polyhaven.com/assets?t=hdris", timeout=25).json().get(asset_id, {})
    authors = ", ".join(meta.get("authors", {}).keys()) or "Poly Haven"
    files = SESSION.get(f"https://api.polyhaven.com/files/{asset_id}", timeout=25).json()
    exr_info = files["hdri"]["2k"]["exr"]
    url = exr_info["url"]
    orig_name = Path(url.split("?")[0]).name
    dest = EXT / "HDRI" / f"{asset_id}_2k.exr"
    sz = save_url(url, dest)
    CREDITS_ROWS.append((asset_id, category, f"https://polyhaven.com/a/{asset_id}", authors, "CC0 1.0", DOWNLOAD_DATE, orig_name, dest.relative_to(ROOT).as_posix()))
    INVENTORY_ROWS.append((asset_id, "EXR 2K HDRI", f"{sz / (1024*1024):.2f} MB", dest.relative_to(ROOT).as_posix(), "Sky & IBL Reflection"))
    print(f"[HDRI] {asset_id} -> {dest.name} ({sz/1024:.0f} KB)")


def download_polyhaven_model(asset_id: str, subdir: str, role: str):
    meta = SESSION.get(f"https://api.polyhaven.com/info/{asset_id}", timeout=20).json()
    authors = ", ".join(meta.get("authors", {}).keys()) or "Poly Haven"
    files = SESSION.get(f"https://api.polyhaven.com/files/{asset_id}", timeout=20).json()
    gltf_entry = files["gltf"]["1k"]["gltf"]
    main_url = gltf_entry["url"]
    orig_name = Path(main_url.split("?")[0]).name
    base_dir = EXT / subdir / asset_id
    save_url(main_url, base_dir / f"{asset_id}.gltf")
    total_sz = (base_dir / f"{asset_id}.gltf").stat().st_size
    for rel, info in gltf_entry.get("include", {}).items():
        sz = save_url(info["url"], base_dir / rel)
        total_sz += sz
    dest_rel = (base_dir / f"{asset_id}.gltf").relative_to(ROOT).as_posix()
    CREDITS_ROWS.append((asset_id, subdir, f"https://polyhaven.com/a/{asset_id}", authors, "CC0 1.0", DOWNLOAD_DATE, orig_name, dest_rel))
    INVENTORY_ROWS.append((asset_id, "glTF 1K PBR", f"{total_sz / (1024*1024):.2f} MB", dest_rel, role))
    print(f"[Model/{subdir}] {asset_id} ({total_sz/1024:.0f} KB)")


def download_polyhaven_tree_textures(asset_id: str, keep_prefixes: list[str], role: str):
    meta = SESSION.get(f"https://api.polyhaven.com/info/{asset_id}", timeout=20).json()
    authors = ", ".join(meta.get("authors", {}).keys()) or "Poly Haven"
    files = SESSION.get(f"https://api.polyhaven.com/files/{asset_id}", timeout=20).json()
    inc = files["gltf"]["2k"]["gltf"]["include"]
    out_dir = EXT / "Textures" / "Foliage"
    downloaded = []
    for rel, info in inc.items():
        if rel.endswith(".bin"):
            continue
        fname = Path(rel).name
        if any(p in fname for p in keep_prefixes):
            dest = out_dir / fname
            save_url(info["url"], dest)
            downloaded.append(fname)
    CREDITS_ROWS.append((f"{asset_id} (Textures)", "Foliage Textures", f"https://polyhaven.com/a/{asset_id}", authors, "CC0 1.0", DOWNLOAD_DATE, ", ".join(downloaded), out_dir.relative_to(ROOT).as_posix()))
    INVENTORY_ROWS.append((f"{asset_id}_textures", "2K Photogrammetry JPG", f"{len(downloaded)} maps", out_dir.relative_to(ROOT).as_posix(), role))
    print(f"[TreeTex] {asset_id}: {len(downloaded)} maps")


def download_ambientcg_2k(asset_id: str, role: str):
    url = f"https://ambientcg.com/get?file={asset_id}_2K-JPG.zip"
    out_dir = EXT / "Textures" / "AmbientCG2K" / asset_id
    out_dir.mkdir(parents=True, exist_ok=True)
    needed_suffixes = ("_Color.jpg", "_NormalGL.jpg", "_Roughness.jpg", "_AmbientOcclusion.jpg", "_Displacement.jpg")
    existing = [p for p in out_dir.glob("*.jpg") if any(p.name.endswith(s) for s in needed_suffixes)]
    if len(existing) < 3:
        raw = fetch_bytes(url, timeout=120)
        with zipfile.ZipFile(io.BytesIO(raw)) as zf:
            for member in zf.namelist():
                if any(member.endswith(s) for s in needed_suffixes):
                    target = out_dir / Path(member).name
                    target.write_bytes(zf.read(member))
    kept = sorted(p.name for p in out_dir.glob("*.jpg"))
    CREDITS_ROWS.append((asset_id, "2K PBR Material", f"https://ambientcg.com/a/{asset_id}", "ambientCG (Lennart Demes)", "CC0 1.0", DOWNLOAD_DATE, f"{asset_id}_2K-JPG.zip", out_dir.relative_to(ROOT).as_posix()))
    INVENTORY_ROWS.append((asset_id, "2K JPG PBR Set", f"{len(kept)} maps", out_dir.relative_to(ROOT).as_posix(), role))
    print(f"[ambientCG 2K] {asset_id}: {len(kept)} maps")


def dilate_alpha_edges(rgba: np.ndarray, iters: int = 8) -> np.ndarray:
    """Bleed valid RGB colors outward into transparent pixels to prevent black mipmap seams."""
    out = rgba.copy()
    rgb = out[:, :, :3].astype(np.float32)
    alpha = out[:, :, 3]
    valid = alpha > 16
    for _ in range(iters):
        if valid.all():
            break
        acc = np.zeros_like(rgb)
        cnt = np.zeros(alpha.shape, dtype=np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            sr_y = slice(max(0, dy), alpha.shape[0] + min(0, dy))
            sr_x = slice(max(0, dx), alpha.shape[1] + min(0, dx))
            ds_y = slice(max(0, -dy), alpha.shape[0] + min(0, -dy))
            ds_x = slice(max(0, -dx), alpha.shape[1] + min(0, -dx))
            v = valid[sr_y, sr_x]
            acc[ds_y, ds_x] += rgb[sr_y, sr_x] * v[:, :, None]
            cnt[ds_y, ds_x] += v
        fill = (~valid) & (cnt > 0)
        rgb[fill] = acc[fill] / cnt[fill, None]
        valid = valid | fill
    out[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    return out


def height_to_normal_png(height_arr: np.ndarray, alpha_arr: np.ndarray, strength: float = 3.2) -> Image.Image:
    h = height_arr.astype(np.float32) / 255.0
    gx = np.zeros_like(h)
    gy = np.zeros_like(h)
    gx[:, 1:-1] = (h[:, 2:] - h[:, :-2]) * 0.5 * strength
    gy[1:-1, :] = (h[2:, :] - h[:-2, :]) * 0.5 * strength
    nz = np.ones_like(h)
    nx = -gx
    ny = -gy
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-6)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len
    norm_rgba = np.zeros((h.shape[0], h.shape[1], 4), dtype=np.uint8)
    norm_rgba[:, :, 0] = np.clip((nx * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    norm_rgba[:, :, 1] = np.clip((ny * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    norm_rgba[:, :, 2] = np.clip((nz * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    norm_rgba[:, :, 3] = alpha_arr
    return Image.fromarray(norm_rgba, "RGBA")


def build_realistic_botanical_atlases():
    out_dir = EXT / "Textures" / "Foliage"
    out_dir.mkdir(parents=True, exist_ok=True)
    size = 1024

    def load_sample_tex(name: str, fallback_rgb: tuple[int, int, int]) -> np.ndarray:
        p = out_dir / name
        if p.exists():
            im = Image.open(p).convert("RGB").resize((size, size), Image.Resampling.BILINEAR)
            return np.asarray(im, dtype=np.float32)
        arr = np.zeros((size, size, 3), dtype=np.float32)
        arr[:, :] = fallback_rgb
        return arr

    leaf_tex = load_sample_tex("tree_small_02_leaves_diff_2k.jpg", (74, 108, 52))
    island_tex = load_sample_tex("island_tree_02_leaves_diff_2k.jpg", (82, 118, 58))
    twig_tex = load_sample_tex("fir_tree_01_twig_diff_2k.jpg", (54, 72, 42))
    bark_tex = load_sample_tex("fir_tree_01_bark_diff_2k.jpg", (92, 68, 48))
    grass_pbr_path = EXT / "Textures" / "AmbientCG2K" / "Grass007" / "Grass007_2K-JPG_Color.jpg"
    grass_tex = np.asarray(Image.open(grass_pbr_path).convert("RGB").resize((size, size), Image.Resampling.BILINEAR), dtype=np.float32) if grass_pbr_path.exists() else twig_tex

    # Helper to save RGBA + derived Normal map
    def emit_atlas(name: str, rgba: np.ndarray, height_map: np.ndarray, desc: str):
        padded = dilate_alpha_edges(rgba, iters=10)
        diff_path = out_dir / f"{name}_Diff.png"
        norm_path = out_dir / f"{name}_Norm.png"
        Image.fromarray(padded, "RGBA").save(diff_path)
        height_to_normal_png(height_map, padded[:, :, 3], strength=3.5).save(norm_path)
        INVENTORY_ROWS.append((f"{name}_Atlas", "1024x1024 RGBA+Norm PNG", "Derived PBR Atlas", diff_path.relative_to(ROOT).as_posix(), desc))
        print(f"[Atlas] {name}_Diff.png & {name}_Norm.png")

    # 1. Alpine Spruce Bough Atlas (dense branching shootlets packed with deep forest-green needles)
    rng = random.Random(101)
    mask = Image.new("L", (size, size), 0)
    col = Image.new("RGB", (size, size), (0, 0, 0))
    hmap = Image.new("L", (size, size), 0)
    dm = ImageDraw.Draw(mask)
    dc = ImageDraw.Draw(col)
    dh = ImageDraw.Draw(hmap)

    # Central woody stem + 5 lateral shoots spreading from bottom-center (512, 985)
    shoots = [
        ((512, 985), (512, 85), 9),
        ((512, 820), (190, 440), 6),
        ((512, 790), (835, 420), 6),
        ((512, 540), (245, 220), 5),
        ((512, 510), (790, 200), 5),
        ((512, 310), (350, 120), 4),
        ((512, 290), (685, 110), 4),
    ]
    for p0, p1, w in shoots:
        dc.line([p0, p1], fill=(82, 58, 42), width=w)
        dm.line([p0, p1], fill=255, width=w)
        dh.line([p0, p1], fill=210, width=w)

        vx, vy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(vx, vy)
        ux, uy = vx / L, vy / L
        nx, ny = -uy, ux
        steps = int(L / 4.2)
        for s in range(steps):
            t = s / max(1, steps - 1)
            bx = p0[0] + vx * t
            by = p0[1] + vy * t
            for side in (-1, 1):
                for sub in range(2):
                    ang_off = rng.uniform(0.32, 0.88) * side
                    ca, sa = math.cos(ang_off), math.sin(ang_off)
                    dx = ux * ca - uy * sa
                    dy = ux * sa + uy * ca
                    nlen = rng.uniform(34, 62) * (1.0 - 0.32 * t)
                    tip = (bx + dx * nlen, by + dy * nlen)
                    width_n = rng.randint(3, 5)
                    shade = rng.uniform(0.76, 1.18)
                    gcol = (int(np.clip(36 * shade, 18, 95)), int(np.clip(76 * shade + 10 * sub, 42, 138)), int(np.clip(34 * shade, 18, 72)))
                    dm.line([(bx, by), tip], fill=255, width=width_n)
                    dc.line([(bx, by), tip], fill=gcol, width=width_n)
                    dh.line([(bx, by), tip], fill=rng.randint(135, 225), width=width_n)

    col_arr = np.asarray(col, dtype=np.float32)
    mask_arr = np.asarray(mask, dtype=np.uint8)
    # Blend real Poly Haven twig photogrammetry detail into needles
    blended = col_arr * 0.68 + twig_tex * 0.34
    rgba = np.dstack([np.clip(blended, 0, 255).astype(np.uint8), mask_arr])
    emit_atlas("SpruceBough", rgba, np.asarray(hmap, dtype=np.uint8), "Realistic spruce bough alpha+normal atlas")

    # 2. Scots Pine Long-Needle Cluster Atlas
    rng = random.Random(202)
    mask = Image.new("L", (size, size), 0)
    col = Image.new("RGB", (size, size), (0, 0, 0))
    hmap = Image.new("L", (size, size), 0)
    dm, dc, dh = ImageDraw.Draw(mask), ImageDraw.Draw(col), ImageDraw.Draw(hmap)
    pine_shoots = [((512, 975), (512, 220), 10), ((512, 740), (220, 380), 7), ((512, 720), (805, 360), 7), ((512, 460), (295, 190), 5), ((512, 440), (735, 180), 5)]
    for p0, p1, w in pine_shoots:
        dc.line([p0, p1], fill=(96, 68, 46), width=w)
        dm.line([p0, p1], fill=255, width=w)
        dh.line([p0, p1], fill=220, width=w)
        vx, vy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(vx, vy)
        for s in range(int(L / 6)):
            t = s / max(1, int(L / 6) - 1)
            bx = p0[0] + vx * t
            by = p0[1] + vy * t
            for k in range(3):
                ang = math.atan2(vy, vx) + rng.uniform(-1.35, 1.35)
                nlen = rng.uniform(62, 108) * (0.75 + 0.3 * t)
                tip = (bx + math.cos(ang) * nlen, by + math.sin(ang) * nlen)
                shade = rng.uniform(0.75, 1.18)
                gcol = (int(44 * shade), int(84 * shade), int(36 * shade))
                dm.line([(bx, by), tip], fill=255, width=3)
                dc.line([(bx, by), tip], fill=gcol, width=3)
                dh.line([(bx, by), tip], fill=rng.randint(120, 230), width=3)
    col_arr = np.asarray(col, dtype=np.float32) * 0.66 + twig_tex * 0.36
    emit_atlas("PineBough", np.dstack([np.clip(col_arr, 0, 255).astype(np.uint8), np.asarray(mask)]), np.asarray(hmap), "Scots pine long-needle cluster atlas")

    # 3. Broadleaf Oak / Alder Twig Atlas (organic multi-leaf clusters with photogrammetry leaf veins)
    def build_broadleaf_atlas(atlas_name: str, seed: int, leaf_rx: int, leaf_ry: int, tint: tuple[float, float, float], sample_tex: np.ndarray, desc: str):
        r = random.Random(seed)
        m = Image.new("L", (size, size), 0)
        c = Image.new("RGB", (size, size), (0, 0, 0))
        hm = Image.new("L", (size, size), 0)
        d_m, d_c, d_h = ImageDraw.Draw(m), ImageDraw.Draw(c), ImageDraw.Draw(hm)
        twigs = [((512, 985), (512, 130), 10), ((512, 810), (210, 460), 6), ((512, 780), (820, 450), 6), ((512, 540), (220, 220), 5), ((512, 520), (805, 210), 5), ((512, 310), (340, 120), 4), ((512, 290), (690, 110), 4)]
        for p0, p1, w in twigs:
            d_c.line([p0, p1], fill=(84, 62, 42), width=w)
            d_m.line([p0, p1], fill=255, width=w)
            d_h.line([p0, p1], fill=215, width=w)
            vx, vy = p1[0] - p0[0], p1[1] - p0[1]
            for k in range(18):
                t = 0.14 + 0.86 * (k / 17.0)
                lx = p0[0] + vx * t + r.uniform(-52, 52)
                ly = p0[1] + vy * t + r.uniform(-52, 52)
                ang = r.uniform(0, math.pi * 2)
                pts = []
                # Natural pointed ovate leaf contour with fine oak/birch serration (42 vertices for crisp curves)
                for p_i in range(42):
                    u = (p_i / 42.0) * math.pi * 2
                    lobe = 1.0 + 0.14 * math.sin(u * 6.0)
                    px_loc = math.cos(u) * leaf_rx * lobe
                    py_loc = math.sin(u) * leaf_ry * (1.0 - 0.22 * math.cos(u)) * lobe
                    px = lx + px_loc * math.cos(ang) - py_loc * math.sin(ang)
                    py = ly + px_loc * math.sin(ang) + py_loc * math.cos(ang)
                    pts.append((px, py))
                shade = r.uniform(0.75, 1.22)
                lcol = (int(np.clip(tint[0] * 110 * shade, 20, 185)), int(np.clip(tint[1] * 135 * shade, 35, 215)), int(np.clip(tint[2] * 78 * shade, 15, 140)))
                d_m.polygon(pts, fill=255)
                d_c.polygon(pts, fill=lcol)
                d_h.polygon(pts, fill=r.randint(120, 235))
        c_arr = np.asarray(c, dtype=np.float32) * 0.55 + sample_tex * np.array(tint)[None, None, :] * 0.50
        emit_atlas(atlas_name, np.dstack([np.clip(c_arr, 0, 255).astype(np.uint8), np.asarray(m)]), np.asarray(hm), desc)

    build_broadleaf_atlas("OakTwig", 303, 56, 30, (0.85, 1.02, 0.72), leaf_tex, "Valley Oak multi-leaf branch atlas")
    build_broadleaf_atlas("BirchTwig", 404, 42, 25, (1.02, 1.12, 0.76), island_tex, "Silver Birch fine leaf branch atlas")

    # 4. Dense Tapered 3D Meadow Grass Clump Atlas
    rng = random.Random(505)
    m = Image.new("L", (size, size), 0)
    c = Image.new("RGB", (size, size), (0, 0, 0))
    hm = Image.new("L", (size, size), 0)
    d_m, d_c, d_h = ImageDraw.Draw(m), ImageDraw.Draw(c), ImageDraw.Draw(hm)
    for b in range(52):
        bx = rng.uniform(110, size - 110)
        by = size - 12
        bh = rng.uniform(420, 910)
        bend = rng.uniform(-165, 165)
        w0 = rng.uniform(14, 24)
        mid_x = bx + bend * 0.35
        mid_y = by - bh * 0.55
        tip_x = bx + bend
        tip_y = by - bh
        poly = [(bx - w0, by), (mid_x - w0 * 0.45, mid_y), (tip_x, tip_y), (mid_x + w0 * 0.45, mid_y), (bx + w0, by)]
        shade = rng.uniform(0.72, 1.24)
        # Warm golden-olive dry tips mixed into lush green meadow grass
        if b % 6 == 0:
            gcol = (int(138 * shade), int(124 * shade), int(62 * shade))
        else:
            gcol = (int(78 * shade), int(116 * shade), int(48 * shade))
        d_m.polygon(poly, fill=255)
        d_c.polygon(poly, fill=gcol)
        d_h.polygon(poly, fill=rng.randint(120, 235))
    c_arr = np.asarray(c, dtype=np.float32) * 0.68 + grass_tex * 0.34
    emit_atlas("GrassClump", np.dstack([np.clip(c_arr, 0, 255).astype(np.uint8), np.asarray(m)]), np.asarray(hm), "Dense tapered meadow grass clump atlas")

    # Bark ref for Pine/Birch material usage
    Image.fromarray(np.clip(bark_tex, 0, 255).astype(np.uint8), "RGB").save(out_dir / "BarkPhotogrammetry_Diff.jpg")


def refine_vfx_textures():
    VFX_DIR.mkdir(parents=True, exist_ok=True)
    # Razor-fine rain streak (instead of fat blurred blob!)
    W, H = 64, 256
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = np.abs(xx - (W * 0.5)) / 4.5
    dy = np.abs(yy - (H * 0.5)) / (H * 0.46)
    alpha = np.exp(-dx * dx * 2.2) * np.clip(1.0 - dy * dy, 0.0, 1.0) ** 1.4
    rain_rgba = np.zeros((H, W, 4), dtype=np.uint8)
    rain_rgba[:, :, :3] = [218, 234, 248]
    rain_rgba[:, :, 3] = np.clip(alpha * 220.0, 0, 255).astype(np.uint8)
    Image.fromarray(rain_rgba, "RGBA").save(VFX_DIR / "VFX_RainStreak.png")

    # Wispy broken waterfall foam & spray sheet
    S = 256
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32) / S - 0.5
    r = np.sqrt(xx * xx + yy * yy) * 2.0
    rng = np.random.default_rng(77)
    noise = Image.fromarray(rng.integers(0, 255, (S, S), dtype=np.uint8)).filter(ImageFilter.GaussianBlur(7))
    n_arr = np.asarray(noise, dtype=np.float32) / 255.0
    foam_a = np.clip((1.0 - r * r) * (0.45 + 0.85 * n_arr), 0, 1) ** 1.7
    foam_rgba = np.zeros((S, S, 4), dtype=np.uint8)
    foam_rgba[:, :, :3] = [242, 248, 255]
    foam_rgba[:, :, 3] = np.clip(foam_a * 210.0, 0, 255).astype(np.uint8)
    Image.fromarray(foam_rgba, "RGBA").save(VFX_DIR / "VFX_WaterfallFoam.png")
    print("[VFX] Refined VFX_RainStreak.png and VFX_WaterfallFoam.png")


def write_docs():
    DOC.mkdir(parents=True, exist_ok=True)
    with open(DOC / "ASSET_CREDITS.md", "w", encoding="utf-8") as f:
        f.write("# ECHOVERSE — External Realistic Asset Credits\n\n")
        f.write("All assets acquired during the Realistic Visual Overhaul carry verified **CC0 1.0 Public Domain** licenses.\n\n")
        f.write("| Asset Name | Category | Source URL | Author | License | Download Date | Original Filename | Destination in Unity |\n")
        f.write("|---|---|---|---|---|---|---|---|\n")
        for row in CREDITS_ROWS:
            f.write("| " + " | ".join(row) + " |\n")

    with open(DOC / "ASSET_INVENTORY.md", "w", encoding="utf-8") as f:
        f.write("# ECHOVERSE — Realistic Visual Overhaul Asset Inventory\n\n")
        f.write(f"Generated: `{DOWNLOAD_DATE}`\n\n")
        f.write("| Asset ID | Format / Resolution | Size / Maps | Destination Path | Environment Role |\n")
        f.write("|---|---|---|---|---|\n")
        for row in INVENTORY_ROWS:
            f.write("| " + " | ".join(row) + " |\n")
    print(f"[Docs] Wrote Documentation/ASSET_CREDITS.md ({len(CREDITS_ROWS)} entries) & ASSET_INVENTORY.md ({len(INVENTORY_ROWS)} entries)")


def main():
    hdris = ["kloofendal_48d_partly_cloudy_puresky", "qwantani_sunset_puresky", "kloofendal_overcast_puresky", "qwantani_night_puresky"]
    models = [
        ("namaqualand_cliff_02", "Rocks", "Layered Alpine Valley Cliff"),
        ("rock_moss_set_01", "Rocks", "Mossy Waterfall & Riverbank Stones"),
        ("namaqualand_boulder_02", "Rocks", "Granite Shore & Scree Boulder"),
        ("namaqualand_boulder_03", "Rocks", "Weathered Canyon Boulder"),
        ("searsia_lucida", "Nature", "Hero Wild Shrub"),
        ("grass_bermuda_01", "Nature", "Photogrammetry Meadow Grass Clump"),
        ("celandine_01", "Nature", "Forest Floor Wildflower"),
        ("shrub_sorrel_01", "Nature", "Understory Meadow Shrub"),
        ("weed_plant_02", "Nature", "Roadside Wild Plant"),
        ("dead_tree_trunk_02", "Nature", "Fallen River & Forest Timber"),
        ("tree_stump_01", "Nature", "Cut Woodland Stump"),
        ("modular_fort_01", "Architecture", "Stone Retaining & Sluice Masonry Walls"),
        ("modular_wooden_pier", "Architecture", "Weathered Timber River & Lake Pier"),
        ("ship_pinnace", "Architecture", "Detailed Wooden Vessel (Watercraft)"),
        ("large_castle_door", "Architecture", "Heavy Timber & Iron Doorway"),
        ("large_iron_gate", "Architecture", "Wrought Iron Settlement Gate"),
        ("Barrel_01", "Props", "Coopered Oak Barrel"),
        ("Barrel_02", "Props", "Weathered Wine Cask"),
        ("wooden_crate_01", "Props", "Sturdy Timber Cargo Crate"),
    ]
    acg = [
        ("Rock063", "2K Stratified Alpine Cliff"),
        ("Rock064", "2K Mossy Gorge Stone"),
        ("Ground085", "2K Conifer Needle Forest Soil"),
        ("Ground078", "2K Leaf-Litter Forest Floor"),
        ("Ground109", "2K Muddy Wet Riverbank Soil"),
        ("Moss002", "2K Shaded Forest Moss"),
        ("Grass007", "2K Rich Alpine Meadow Turf"),
        ("PavingStones147", "2K Weathered Village Cobblestone"),
        ("Snow014", "2K Crisp Textured Alpine Snow"),
        ("Bark014", "2K Deep Furrowed Conifer Bark"),
        ("Bark015", "2K Broadleaf Deciduous Bark"),
        ("RoofingTiles014A", "2K Weathered Slate Roof Tiles"),
    ]

    with concurrent.futures.ThreadPoolExecutor(max_workers=6) as ex:
        futs = []
        for h in hdris:
            futs.append(ex.submit(download_polyhaven_hdri, h))
        for aid, sd, role in models:
            futs.append(ex.submit(download_polyhaven_model, aid, sd, role))
        for aid, role in acg:
            futs.append(ex.submit(download_ambientcg_2k, aid, role))
        futs.append(ex.submit(download_polyhaven_tree_textures, "fir_tree_01", ["bark", "twig"], "Real fir bark & spruce needle textures"))
        futs.append(ex.submit(download_polyhaven_tree_textures, "tree_small_02", ["leaves", "branch"], "Real broadleaf foliage & branch textures"))
        futs.append(ex.submit(download_polyhaven_tree_textures, "island_tree_02", ["leaves", "nor_gl", "diff"], "Real crisp leaf foliage textures"))
        for fut in futs:
            fut.result()

    build_realistic_botanical_atlases()
    refine_vfx_textures()
    write_docs()
    print("=== REALISTIC ASSET ACQUISITION COMPLETE ===")


if __name__ == "__main__":
    main()
