import os
import numpy as np
from PIL import Image

SOURCES = [
    ("Temp/RawPolyHavenTrees/Trees/fir_sapling/textures/fir_sapling_twigs_diff_1k.jpg", "fir_sapling_twigs_rgba.png"),
    ("Temp/RawPolyHavenTrees/Trees/fir_sapling_medium/textures/fir_sapling_medium_twigs_diff_1k.jpg", "fir_sapling_medium_twigs_rgba.png"),
    ("Temp/RawPolyHavenTrees/Trees/island_tree_01/textures/island_tree_01_leaves_diff_1k.jpg", "island_tree_01_leaves_rgba.png"),
    ("Temp/RawPolyHavenTrees/Trees/island_tree_02/textures/island_tree_02_leaves_diff_1k.jpg", "island_tree_02_leaves_rgba.png"),
    ("Temp/RawPolyHavenTrees/Trees/pine_sapling_small/textures/pine_sapling_small_twig_diff_1k.jpg", "pine_sapling_small_twig_rgba.png"),
    ("Temp/RawPolyHavenTrees/Trees/wild_rooibos_bush/textures/wild_rooibos_bush_diff_1k.jpg", "wild_rooibos_bush_rgba.png"),
    ("Assets/Echoverse/Art/External/Nature/searsia_lucida/textures/searsia_lucida_diff_1k.jpg", "searsia_lucida_rgba.png"),
]

OUT_DIR = "Assets/Echoverse/Art/Immersive/TreesLOD/Textures"
os.makedirs(OUT_DIR, exist_ok=True)

for src_path, out_name in SOURCES:
    img = Image.open(src_path).convert("RGB")
    arr = np.asarray(img, dtype=np.uint8)
    max_c = arr.max(axis=2).astype(np.float32)

    # Smooth alpha ramp 10..22 so JPEG compression fringes vanish cleanly on black background
    alpha = np.clip((max_c - 10.0) / 12.0, 0.0, 1.0)
    alpha_u8 = (alpha * 255.0).astype(np.uint8)

    # Dilate opaque edge RGB pixels 4px outward so mipmaps / bilinear filter never bleed black
    rgb = arr.copy()
    mask = alpha_u8 > 24
    for _ in range(4):
        filled = mask.copy()
        new_rgb = rgb.copy()
        for dy, dx in ((-1,0),(1,0),(0,-1),(0,1),(-1,-1),(-1,1),(1,-1),(1,1)):
            shifted_m = np.roll(np.roll(mask, dy, axis=0), dx, axis=1)
            shifted_rgb = np.roll(np.roll(rgb, dy, axis=0), dx, axis=1)
            take = (~filled) & shifted_m
            new_rgb[take] = shifted_rgb[take]
            filled |= take
        rgb = new_rgb
        mask = filled

    rgba = np.dstack([rgb, alpha_u8])
    out_path = os.path.join(OUT_DIR, out_name)
    Image.fromarray(rgba, mode="RGBA").save(out_path, optimize=True)
    cov = float((alpha_u8 > 64).mean() * 100.0)
    print(f"WROTE {out_path} ({img.size[0]}x{img.size[1]}, opaque_coverage={cov:.1f}%)")
