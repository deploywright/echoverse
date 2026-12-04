import os, sys, csv, json, time, zipfile, io, math, random, subprocess
import urllib.request
from PIL import Image, ImageDraw, ImageFilter
import numpy as np

UA = "EchoverseOverhaulAssetFetcher/1.0"
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
THIRD_PARTY = os.path.join(ROOT, "Assets", "ThirdParty")
LOG_CSV = os.path.join(THIRD_PARTY, "asset_download_log.csv")

log_rows = []
if os.path.exists(LOG_CSV):
    with open(LOG_CSV, "r", encoding="utf-8", newline="") as f:
        reader = csv.reader(f)
        header = next(reader, None)
        for row in reader:
            if row:
                log_rows.append(row)

existing_keys = {(r[1], r[2]) for r in log_rows}

def record_log(cat, pub, name, src, lic, rel_path, ok):
    key = (pub, name)
    if key in existing_keys:
        for r in log_rows:
            if r[1] == pub and r[2] == name:
                r[5] = rel_path
                r[6] = str(ok)
    else:
        log_rows.append([cat, pub, name, src, lic, rel_path, str(ok)])
        existing_keys.add(key)

def fetch_bytes(url, timeout=45):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return r.read()

def download_file(url, dest):
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    if os.path.exists(dest) and os.path.getsize(dest) > 64:
        return True
    data = fetch_bytes(url)
    with open(dest, "wb") as f:
        f.write(data)
    return True

# 1. riverfjs/stylized-tree (MIT)
def fetch_riverfjs_trees():
    base_raw = "https://raw.githubusercontent.com/riverfjs/stylized-tree/main"
    species_list = ["cedar", "stone_pine", "cypress", "holm_oak", "plane"]
    dest_root = os.path.join(THIRD_PARTY, "RiverfjsTrees")
    os.makedirs(dest_root, exist_ok=True)
    download_file(f"{base_raw}/LICENSE", os.path.join(dest_root, "LICENSE.txt"))

    for sp in species_list:
        sp_dir = os.path.join(dest_root, sp)
        os.makedirs(sp_dir, exist_ok=True)
        files = [
            (f"output/{sp}/trunk.glb", "trunk.glb"),
            (f"output/{sp}/trunk_simple.glb", "trunk_simple.glb"),
            (f"output/{sp}/spawn.glb", "spawn.glb"),
            (f"output/{sp}/model.json", "model.json"),
            (f"output/{sp}/leaf.png", "leaf.png"),
            (f"photos/leaf/{sp}_leaf.png", "leaf_hi.png"),
        ]
        ok = True
        for src_rel, local_name in files:
            try:
                download_file(f"{base_raw}/{src_rel}", os.path.join(sp_dir, local_name))
            except Exception as e:
                print(f"[Riverfjs] Skip {sp}/{src_rel}: {e}")
                if local_name != "leaf_hi.png":
                    ok = False
        rel = f"Assets/ThirdParty/RiverfjsTrees/{sp}/trunk.glb"
        record_log("Vegetation/Trees", "riverfjs", sp, f"https://github.com/riverfjs/stylized-tree/tree/main/output/{sp}", "MIT License", rel, ok)
        print(f"[Riverfjs] {sp}: ok={ok}")

# 2. Poly Haven CC0 glTF 1K Models
def fetch_polyhaven_models():
    models = [
        ("Vegetation", "shrub_02"),
        ("Vegetation", "shrub_03"),
        ("Vegetation", "shrub_04"),
        ("Vegetation", "grass_medium_02"),
        ("Vegetation", "moss_01"),
        ("Vegetation", "nettle_plant"),
        ("Vegetation", "dandelion_01"),
        ("Vegetation", "flower_gazania"),
        ("Vegetation", "flower_ursinia"),
        ("Vegetation", "bark_debris_01"),
        ("Vegetation", "root_cluster_01"),
        ("Vegetation", "tree_stump_02"),
        ("Environment/Rocks", "mountainside"),
        ("Environment/Rocks", "coastal_cliff_01"),
        ("Environment/Rocks", "rock_moss_set_02"),
        ("Environment/Rocks", "rock_09"),
        ("Environment/Rocks", "stone_01"),
        ("Settlement", "street_lamp_01"),
        ("Settlement", "Lantern_01"),
        ("Settlement", "wooden_picnic_table"),
        ("InteractiveObjects", "wooden_barrels_01"),
        ("InteractiveObjects", "wooden_crate_02"),
        ("InteractiveObjects", "wooden_bucket_02"),
        ("InteractiveObjects", "wooden_axe"),
        ("InteractiveObjects", "wooden_ladder"),
    ]
    ph_root = os.path.join(THIRD_PARTY, "PolyHaven", "Models")
    for cat, m in models:
        mdir = os.path.join(ph_root, m)
        gltf_dest = os.path.join(mdir, f"{m}.gltf")
        if os.path.exists(gltf_dest) and os.path.getsize(gltf_dest) > 100:
            record_log(cat, "PolyHaven", m, f"https://polyhaven.com/a/{m}", "CC0 1.0", f"Assets/ThirdParty/PolyHaven/Models/{m}/{m}.gltf", True)
            continue
        try:
            meta = json.loads(fetch_bytes(f"https://api.polyhaven.com/files/{m}").decode())
            g_entry = meta.get("gltf", {}).get("1k", {}).get("gltf", {})
            url = g_entry.get("url")
            if not url:
                raise RuntimeError("No 1k gltf")
            download_file(url, gltf_dest)
            for inc_rel, inc_info in g_entry.get("include", {}).items():
                inc_url = inc_info.get("url")
                if inc_url:
                    download_file(inc_url, os.path.join(mdir, inc_rel.replace("/", os.sep)))
            record_log(cat, "PolyHaven", m, f"https://polyhaven.com/a/{m}", "CC0 1.0", f"Assets/ThirdParty/PolyHaven/Models/{m}/{m}.gltf", True)
            print(f"[PolyHaven] Downloaded {m}")
        except Exception as e:
            print(f"[PolyHaven] Failed {m}: {e}")
            record_log(cat, "PolyHaven", m, f"https://polyhaven.com/a/{m}", "CC0 1.0", f"FAILED:{e}", False)

# 3. ambientCG 1K-JPG Materials (CC0 1.0)
def fetch_ambientcg():
    mats = [
        "Planks040",
        "Bricks105",
        "RoofingTiles013A",
        "Plaster001",
        "PavingStones150",
        "Rock064",
        "ScatteredLeaves009",
    ]
    acg_root = os.path.join(THIRD_PARTY, "AmbientCG")
    for mat_id in mats:
        dest_dir = os.path.join(acg_root, mat_id)
        if os.path.isdir(dest_dir) and any(f.endswith("_Color.jpg") for f in os.listdir(dest_dir)):
            record_log("Materials", "ambientCG", mat_id, f"https://ambientcg.com/view?id={mat_id}", "CC0 1.0", f"Assets/ThirdParty/AmbientCG/{mat_id}/", True)
            continue
        os.makedirs(dest_dir, exist_ok=True)
        try:
            info = json.loads(fetch_bytes(f"https://ambientcg.com/api/v2/full_json?id={mat_id}&include=downloadData").decode())
            zurl = None
            for asset in info.get("foundAssets", []):
                dl = asset.get("downloadFolders", {}).get("default", {}).get("downloadFiletypeCategories", {}).get("zip", {}).get("downloads", [])
                for item in dl:
                    if item.get("attribute") == "1K-JPG":
                        zurl = item.get("downloadLink")
                        break
            if not zurl:
                zurl = f"https://ambientcg.com/get?file={mat_id}_1K-JPG.zip"
            zbytes = fetch_bytes(zurl, timeout=60)
            with zipfile.ZipFile(io.BytesIO(zbytes)) as zf:
                for member in zf.namelist():
                    if any(k in member for k in ["_Color.", "_NormalGL.", "_Roughness.", "_AmbientOcclusion."]):
                        out_p = os.path.join(dest_dir, os.path.basename(member))
                        with open(out_p, "wb") as wf:
                            wf.write(zf.read(member))
            record_log("Materials", "ambientCG", mat_id, f"https://ambientcg.com/view?id={mat_id}", "CC0 1.0", f"Assets/ThirdParty/AmbientCG/{mat_id}/", True)
            print(f"[ambientCG] Downloaded {mat_id}")
        except Exception as e:
            print(f"[ambientCG] Failed {mat_id}: {e}")

# 4. Wikimedia CC0 Audio + High-Quality Procedural Fallback WAVs
def fetch_or_build_audio():
    audio_dir = os.path.join(THIRD_PARTY, "CC0Audio")
    proc_dir = os.path.join(ROOT, "Assets", "Echoverse", "Audio", "Procedural")
    os.makedirs(audio_dir, exist_ok=True)
    os.makedirs(proc_dir, exist_ok=True)

    # Attempt genuine Wikimedia Commons CC0 audio via API search for crisp environmental SFX
    wiki_targets = [
        ("SFX_Wind.wav", "Howling wind.ogg", "CC0 1.0", "Wikimedia Commons / Howling wind.ogg"),
        ("SFX_Thunder.wav", "Thunder crack 2B.wav", "CC0 1.0", "Wikimedia Commons / Thunder crack 2B"),
        ("SFX_FireCrackle.wav", "Dry grass burning in open fireplace.ogg", "CC0 1.0", "Wikimedia Commons / Open fireplace"),
    ]
    for out_name, wiki_title, lic, author in wiki_targets:
        out_path = os.path.join(audio_dir, out_name)
        if os.path.exists(out_path) and os.path.getsize(out_path) > 4000:
            continue
        try:
            api = "https://commons.wikimedia.org/w/api.php?action=query&titles=File:" + urllib.request.quote(wiki_title) + "&prop=imageinfo&iiprop=url&format=json"
            data = json.loads(fetch_bytes(api, timeout=15).decode())
            pages = data.get("query", {}).get("pages", {})
            f_url = None
            for pid, pinfo in pages.items():
                ii = pinfo.get("imageinfo", [])
                if ii and ii[0].get("url"):
                    f_url = ii[0]["url"]
            if f_url:
                tmp_dl = os.path.join(ROOT, "Temp", wiki_title.replace(" ", "_"))
                download_file(f_url, tmp_dl)
                subprocess.run(["ffmpeg", "-y", "-i", tmp_dl, "-t", "12", "-ac", "1", "-ar", "44100", out_path], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                record_log("Audio", "WikimediaCommons", out_name, f"https://commons.wikimedia.org/wiki/File:{urllib.request.quote(wiki_title)}", lic, f"Assets/ThirdParty/CC0Audio/{out_name}", True)
                print(f"[Audio] Fetched {out_name} from Wikimedia Commons")
        except Exception as e:
            print(f"[Audio] Wikimedia {out_name} fallback to procedural: {e}")

    # Ensure every required environmental audio clip exists cleanly (procedural synthesis if remote skipped)
    sr = 44100
    import wave, struct
    def write_wav(path, samples):
        arr = np.clip(samples, -0.95, 0.95)
        pcm = (arr * 32767.0).astype(np.int16)
        with wave.open(path, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(sr)
            w.writeframes(pcm.tobytes())

    rng = np.random.default_rng(2026)

    def ensure_proc(target_name, gen_fn):
        third_p = os.path.join(audio_dir, target_name)
        proc_p = os.path.join(proc_dir, target_name)
        if os.path.exists(third_p) and os.path.getsize(third_p) > 4000:
            return
        if not os.path.exists(proc_p):
            write_wav(proc_p, gen_fn())
            print(f"[Audio] Synthesized procedural {target_name}")

    # Wind: modulated lowpass noise loop (6s seamless)
    def gen_wind():
        n = sr * 6
        t = np.linspace(0, 6, n, endpoint=False)
        noise = rng.normal(0, 1, n)
        # simple multi-stage moving average lowpass for smooth airy rush
        for k in (18, 12, 8):
            noise = np.convolve(noise, np.ones(k)/k, mode="same")
        gust = 0.55 + 0.45 * np.sin(2*np.pi*t/6.0) * np.cos(2*np.pi*2*t/6.0 + 0.5)
        return noise / (np.max(np.abs(noise)) + 1e-6) * gust * 0.65

    # Fire crackle: warm low rumble + sparse sharp pops (5s)
    def gen_fire():
        n = sr * 5
        base = rng.normal(0, 1, n)
        base = np.convolve(base, np.ones(24)/24, mode="same") * 0.25
        pops = np.zeros(n)
        for _ in range(95):
            idx = int(rng.integers(0, n - 400))
            pop = rng.normal(0, 1, 400) * np.exp(-np.linspace(0, 9, 400))
            pops[idx:idx+400] += pop * rng.uniform(0.35, 0.95)
        out = base + pops
        return out / (np.max(np.abs(out)) + 1e-6) * 0.7

    # Thunderclap: sharp crack + rolling low rumble (4.5s)
    def gen_thunder():
        n = int(sr * 4.5)
        t = np.linspace(0, 4.5, n)
        crack = rng.normal(0, 1, n) * np.exp(-t * 5.0)
        rumble = rng.normal(0, 1, n) * np.exp(-np.maximum(0, t - 0.12) * 0.95)
        rumble = np.convolve(rumble, np.ones(85)/85, mode="same") * 5.0
        out = crack * 0.35 + rumble
        return out / (np.max(np.abs(out)) + 1e-6) * 0.85

    # Birds: melodic chirps spaced naturally over 6s
    def gen_birds():
        n = sr * 6
        t = np.linspace(0, 6, n, endpoint=False)
        out = np.zeros(n)
        chirp_times = [0.4, 0.72, 1.45, 2.2, 2.48, 3.6, 4.35, 4.6, 5.2]
        for ct in chirp_times:
            start = int(ct * sr)
            dur = int(rng.uniform(0.11, 0.19) * sr)
            if start + dur >= n: continue
            lt = np.linspace(0, dur/sr, dur)
            f0 = rng.uniform(2600, 4100)
            f1 = f0 + rng.uniform(-900, 1200)
            freq = np.linspace(f0, f1, dur) + 280 * np.sin(2*np.pi*35*lt)
            phase = 2 * np.pi * np.cumsum(freq) / sr
            env = np.sin(np.pi * lt / (dur/sr)) ** 1.4
            out[start:start+dur] += np.sin(phase) * env * 0.45
        return out

    # Heavy Rockfall / Treefall impact thud (1.8s)
    def gen_impact():
        n = int(sr * 1.8)
        t = np.linspace(0, 1.8, n)
        thud = np.sin(2 * np.pi * (85 * np.exp(-t * 4.5) + 32) * t) * np.exp(-t * 5.2)
        grit = np.convolve(rng.normal(0, 1, n), np.ones(16)/16, mode="same") * np.exp(-t * 6.5) * 2.2
        out = thud * 0.8 + grit * 0.5
        return out / (np.max(np.abs(out)) + 1e-6) * 0.85

    # Wood creak for windmill/waterwheel (2.5s)
    def gen_creak():
        n = int(sr * 2.5)
        t = np.linspace(0, 2.5, n)
        env = np.exp(-((t - 0.8)/0.35)**2) + 0.7 * np.exp(-((t - 1.9)/0.25)**2)
        sig = (np.sin(2*np.pi*165*t) + 0.5*np.sin(2*np.pi*332*t)) * env
        return sig / (np.max(np.abs(sig)) + 1e-6) * 0.45

    ensure_proc("SFX_Wind.wav", gen_wind)
    ensure_proc("SFX_FireCrackle.wav", gen_fire)
    ensure_proc("SFX_Thunder.wav", gen_thunder)
    ensure_proc("SFX_Birds.wav", gen_birds)
    ensure_proc("SFX_ImpactHeavy.wav", gen_impact)
    ensure_proc("SFX_WoodCreak.wav", gen_creak)

# 5. Specialized Crisp VFX Textures (eliminates ugly giant white dot particles!)
def build_vfx_textures():
    vfx_dir = os.path.join(ROOT, "Assets", "Echoverse", "Textures", "VFX")
    os.makedirs(vfx_dir, exist_ok=True)

    # 1. VFX_RainStreak.png (64x256 vertical tapered streak)
    w, h = 64, 256
    y, x = np.mgrid[0:h, 0:w]
    nx = (x - w*0.5) / (w*0.16)
    ny = (y / float(h))
    taper = np.sin(np.pi * ny) ** 0.7
    streak = np.exp(-nx*nx * 1.8) * taper
    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    rgba[..., :3] = 240
    rgba[..., 3] = np.clip(streak * 230, 0, 255).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(vfx_dir, "VFX_RainStreak.png"))

    # 2. VFX_SoftMistNoise.png (256x256 wispy fBM cloud puff, feathered edge, never sharp circle)
    sz = 256
    yy, xx = np.mgrid[0:sz, 0:sz]
    rng = np.random.default_rng(77)
    noise = np.zeros((sz, sz), dtype=np.float32)
    for oct_sz, amp in [(8, 0.5), (16, 0.28), (32, 0.14), (64, 0.08)]:
        g = rng.uniform(0, 1, (oct_sz, oct_sz)).astype(np.float32)
        img = Image.fromarray((g * 255).astype(np.uint8), "L").resize((sz, sz), Image.BICUBIC)
        noise += (np.asarray(img, dtype=np.float32) / 255.0) * amp
    r = np.sqrt(((xx - sz*0.5)/(sz*0.46))**2 + ((yy - sz*0.5)/(sz*0.46))**2)
    radial = np.clip(1.0 - r*r, 0, 1) ** 1.8
    mist_a = np.clip(radial * (0.45 + 0.75 * noise), 0, 1) * 185.0
    rgba = np.zeros((sz, sz, 4), dtype=np.uint8)
    rgba[..., :3] = 250
    rgba[..., 3] = mist_a.astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(vfx_dir, "VFX_SoftMistNoise.png"))

    # 3. VFX_FireFlame.png (128x128 organic flickering flame tongue)
    sz = 128
    yy, xx = np.mgrid[0:sz, 0:sz]
    ny = 1.0 - (yy / float(sz)) # 0 at bottom, 1 at top
    nx = (xx - sz*0.5) / (sz*0.32 * np.maximum(0.18, 1.0 - ny*0.72))
    wobble = 0.22 * np.sin(ny * 9.0) + 0.12 * np.cos(ny * 17.0)
    dist = np.sqrt((nx - wobble)**2 + ((ny - 0.36)/0.42)**2)
    alpha = np.clip((1.0 - dist) * 1.45, 0, 1) * np.clip(ny * 4.5, 0, 1)
    rgba = np.zeros((sz, sz, 4), dtype=np.uint8)
    rgba[..., 0] = 255
    rgba[..., 1] = np.clip(165 + (1.0 - ny) * 90, 0, 255).astype(np.uint8)
    rgba[..., 2] = np.clip((1.0 - ny) * 150, 0, 255).astype(np.uint8)
    rgba[..., 3] = (alpha * 245).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(vfx_dir, "VFX_FireFlame.png"))

    # 4. VFX_SparkEmber.png (64x64 tight bright pinpoint spark)
    sz = 64
    yy, xx = np.mgrid[0:sz, 0:sz]
    r = np.sqrt(((xx - 31.5)/24.0)**2 + ((yy - 31.5)/28.0)**2)
    glow = np.exp(-r*r * 5.2)
    rgba = np.zeros((sz, sz, 4), dtype=np.uint8)
    rgba[..., 0] = 255
    rgba[..., 1] = np.clip(195 + glow * 60, 0, 255).astype(np.uint8)
    rgba[..., 2] = np.clip(80 + glow * 170, 0, 255).astype(np.uint8)
    rgba[..., 3] = np.clip(glow * 255, 0, 255).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(vfx_dir, "VFX_SparkEmber.png"))

    # 5. VFX_Snowflake.png (64x64 soft crystal flake)
    im = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
    dr = ImageDraw.Draw(im)
    cx, cy = 32, 32
    for k in range(6):
        ang = math.radians(k * 60)
        x2, y2 = cx + math.cos(ang)*22, cy + math.sin(ang)*22
        dr.line([(cx, cy), (x2, y2)], fill=(255, 255, 255, 225), width=3)
        for d in (10, 16):
            bx, by = cx + math.cos(ang)*d, cy + math.sin(ang)*d
            for s in (-1, 1):
                a2 = ang + s * 0.7
                dr.line([(bx, by), (bx + math.cos(a2)*6, by + math.sin(a2)*6)], fill=(255, 255, 255, 195), width=2)
    im = im.filter(ImageFilter.GaussianBlur(radius=0.8))
    im.save(os.path.join(vfx_dir, "VFX_Snowflake.png"))

    # 6. VFX_AutumnLeaf.png (64x64 crisp leaf silhouette)
    im = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
    dr = ImageDraw.Draw(im)
    poly = [(32,6),(42,20),(54,24),(44,34),(48,48),(34,42),(32,58),(30,42),(16,48),(20,34),(10,24),(22,20)]
    dr.polygon(poly, fill=(255, 255, 255, 255))
    im.save(os.path.join(vfx_dir, "VFX_AutumnLeaf.png"))

    # 7. VFX_SplashDroplet.png (64x64 irregular splash droplet cluster)
    im = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
    dr = ImageDraw.Draw(im)
    for (px, py, rad, a) in [(32,34,11,220),(20,24,6,185),(45,26,5,190),(28,16,4,175),(38,44,4,170)]:
        dr.ellipse([px-rad, py-rad, px+rad, py+rad], fill=(245, 252, 255, a))
    im = im.filter(ImageFilter.GaussianBlur(radius=1.1))
    im.save(os.path.join(vfx_dir, "VFX_SplashDroplet.png"))

    # 8. VFX_FireworkStar.png (64x64 bright radial starburst)
    sz = 64
    yy, xx = np.mgrid[0:sz, 0:sz]
    dx, dy = (xx - 31.5)/26.0, (yy - 31.5)/26.0
    r = np.sqrt(dx*dx + dy*dy)
    cross = np.exp(-np.abs(dx)*10.0) * np.exp(-np.abs(dy)*2.5) + np.exp(-np.abs(dy)*10.0) * np.exp(-np.abs(dx)*2.5)
    core = np.exp(-r*r * 8.0)
    a = np.clip((core + cross * 0.65) * 255, 0, 255).astype(np.uint8)
    rgba = np.zeros((sz, sz, 4), dtype=np.uint8)
    rgba[..., :3] = 255
    rgba[..., 3] = a
    Image.fromarray(rgba, "RGBA").save(os.path.join(vfx_dir, "VFX_FireworkStar.png"))
    print("[VFX] Built 8 dedicated VFX sprites.")

fetch_riverfjs_trees()
fetch_polyhaven_models()
fetch_ambientcg()
fetch_or_build_audio()
build_vfx_textures()

with open(LOG_CSV, "w", encoding="utf-8", newline="") as f:
    w = csv.writer(f)
    w.writerow(["Category", "Publisher", "Name", "Source", "License", "Path", "Downloaded"])
    w.writerows(log_rows)
print("DONE! Total logged entries:", len(log_rows))
