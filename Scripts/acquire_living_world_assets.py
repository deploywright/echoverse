import csv
import json
import os
import shutil
import subprocess
import time
import urllib.parse
import urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEMP_TREES = os.path.join(ROOT, "Temp", "RawLivingWorldTrees")
PH_MODELS = os.path.join(ROOT, "Assets", "ThirdParty", "PolyHaven", "Models")
PH_TEXTURES = os.path.join(ROOT, "Assets", "ThirdParty", "PolyHaven", "Textures")
M2M_DIR = os.path.join(ROOT, "Assets", "Echoverse", "Art", "External", "Characters", "M2MAnimations")
AUDIO_DIR = os.path.join(ROOT, "Assets", "Echoverse", "Art", "Immersive", "Audio", "RealSFX")
MANIFEST_LOG = os.path.join(ROOT, "Temp", "living_world_acquisition_log.csv")

for d in [TEMP_TREES, PH_MODELS, PH_TEXTURES, M2M_DIR, AUDIO_DIR]:
    os.makedirs(d, exist_ok=True)

USER_AGENT = "EchoverseUnityResearch/1.0 (https://polyhaven.com; realistic-living-world-dev)"
RECORDS = []


def fetch_json(url, delay=0.25):
    time.sleep(delay)
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=30) as resp:
        return json.loads(resp.read().decode("utf-8"))


def download_file(url, dest, delay=0.15):
    if os.path.exists(dest) and os.path.getsize(dest) > 512:
        return True, "cached"
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    time.sleep(delay)
    tmp = dest + ".part"
    existing = os.path.getsize(tmp) if os.path.exists(tmp) else 0
    headers = {"User-Agent": USER_AGENT}
    if existing > 0:
        headers["Range"] = f"bytes={existing}-"

    req = urllib.request.Request(url, headers=headers)
    try:
        resp = urllib.request.urlopen(req, timeout=45)
    except urllib.error.HTTPError as e:
        if e.code == 416 and existing > 0:
            os.replace(tmp, dest)
            return True, "resumed_complete"
        if e.code in (400, 416) and existing > 0:
            os.remove(tmp)
            existing = 0
            req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
            resp = urllib.request.urlopen(req, timeout=45)
        else:
            raise

    with resp:
        mode = "ab" if (existing > 0 and getattr(resp, "status", 200) == 206) else "wb"
        written = existing if mode == "ab" else 0
        last_log = written
        with open(tmp, mode) as f:
            while True:
                chunk = resp.read(256 * 1024)
                if not chunk:
                    break
                f.write(chunk)
                written += len(chunk)
                if written - last_log >= 25 * 1024 * 1024:
                    print(f"    ... {os.path.basename(dest)}: {written // (1024 * 1024)} MB", flush=True)
                    last_log = written
    os.replace(tmp, dest)
    return True, "downloaded"


def download_polyhaven_gltf(asset_id, target_root, res="1k"):
    out_dir = os.path.join(target_root, asset_id)
    gltf_path = os.path.join(out_dir, f"{asset_id}.gltf")
    bin_path = os.path.join(out_dir, f"{asset_id}.bin")
    if os.path.exists(gltf_path) and os.path.getsize(gltf_path) > 1000 and os.path.exists(bin_path) and os.path.getsize(bin_path) > 1000:
        RECORDS.append(("PolyHavenModel", asset_id, "CC0", f"https://polyhaven.com/a/{asset_id}", out_dir, "cached"))
        return gltf_path

    files = fetch_json(f"https://api.polyhaven.com/files/{asset_id}", delay=0.2)
    gltf_block = files.get("gltf", {})
    chosen_res = res if res in gltf_block else ("2k" if "2k" in gltf_block else next(iter(gltf_block.keys())))
    root_info = gltf_block[chosen_res]["gltf"]
    download_file(root_info["url"], gltf_path, delay=0.1)
    for rel_path, finfo in root_info.get("include", {}).items():
        inc_dest = os.path.join(out_dir, rel_path.replace("/", os.sep))
        download_file(finfo["url"], inc_dest, delay=0.1)
    RECORDS.append(("PolyHavenModel", asset_id, "CC0", f"https://polyhaven.com/a/{asset_id}", out_dir, f"ok({chosen_res})"))
    return gltf_path


def download_polyhaven_textures(asset_id, res="2k", maps=("Diffuse", "nor_gl", "Rough")):
    out_dir = os.path.join(PH_TEXTURES, asset_id)
    os.makedirs(out_dir, exist_ok=True)
    files = fetch_json(f"https://api.polyhaven.com/files/{asset_id}", delay=0.2)
    got = []
    for map_key in maps:
        if map_key not in files:
            continue
        res_dict = files[map_key]
        chosen_res = res if res in res_dict else ("1k" if "1k" in res_dict else next(iter(res_dict.keys())))
        fmt_dict = res_dict[chosen_res]
        fmt = "jpg" if "jpg" in fmt_dict else ("png" if "png" in fmt_dict else next(iter(fmt_dict.keys())))
        info = fmt_dict[fmt]
        fname = f"{asset_id}_{map_key.lower()}_{chosen_res}.{fmt}"
        dest = os.path.join(out_dir, fname)
        download_file(info["url"], dest, delay=0.1)
        got.append(fname)
    RECORDS.append(("PolyHavenTex", asset_id, "CC0", f"https://polyhaven.com/a/{asset_id}", out_dir, ",".join(got)))


def download_m2m_anim(clip_name):
    dest = os.path.join(M2M_DIR, f"{clip_name}.glb")
    url = f"https://raw.githubusercontent.com/scottpetrovic/mesh2motion-app/main/src/lib/assets/animations/human/{urllib.parse.quote(clip_name)}.glb"
    if os.path.exists(dest) and os.path.getsize(dest) > 1000:
        RECORDS.append(("Mesh2Motion", clip_name, "CC0", url, dest, "cached"))
        return dest
    try:
        download_file(url, dest, delay=0.1)
        RECORDS.append(("Mesh2Motion", clip_name, "CC0", url, dest, "ok"))
        return dest
    except Exception as e:
        RECORDS.append(("Mesh2Motion", clip_name, "CC0", url, dest, f"err:{e}"))
        return None


def search_wikimedia_audio(query, limit=5):
    params = urllib.parse.urlencode({
        "action": "query",
        "list": "search",
        "srsearch": f"filetype:audio {query}",
        "srnamespace": "6",
        "srlimit": str(limit),
        "format": "json",
    })
    data = fetch_json(f"https://commons.wikimedia.org/w/api.php?{params}", delay=1.1)
    return [item["title"] for item in data.get("query", {}).get("search", [])]


def get_wikimedia_file_info(title):
    params = urllib.parse.urlencode({
        "action": "query",
        "titles": title,
        "prop": "imageinfo",
        "iiprop": "url|extmetadata|mime|size",
        "format": "json",
    })
    data = fetch_json(f"https://commons.wikimedia.org/w/api.php?{params}", delay=1.1)
    pages = data.get("query", {}).get("pages", {})
    for _, page in pages.items():
        infos = page.get("imageinfo", [])
        if not infos:
            continue
        ii = infos[0]
        meta = ii.get("extmetadata", {})
        lic = meta.get("LicenseShortName", {}).get("value", "Unknown")
        lic_up = lic.upper()
        if any(bad in lic_up for bad in ("FAIR USE", "COPYRIGHTED", "ALL RIGHTS RESERVED", "NON-FREE", "-NC", "-ND")):
            continue
        if any(ok in lic_up for ok in ("CC0", "PUBLIC DOMAIN", "PD-", "CC BY", "CC-BY")):
            is_preferred = ("SA" not in lic_up)
            return {
                "title": title,
                "url": ii["url"],
                "license": lic,
                "size": ii.get("size", 0),
                "preferred": is_preferred,
            }
    return None


def convert_to_wav(src_path, dst_wav, start_sec=0.0, dur_sec=None, sample_rate=44100, channels=2, loudnorm=True):
    cmd = ["ffmpeg", "-y", "-hide_banner", "-loglevel", "error"]
    if start_sec > 0:
        cmd += ["-ss", f"{start_sec:.2f}"]
    cmd += ["-i", src_path]
    if dur_sec is not None:
        cmd += ["-t", f"{dur_sec:.2f}"]
    af = []
    if loudnorm:
        af.append("loudnorm=I=-18:TP=-2:LRA=9")
    if dur_sec is not None and dur_sec >= 2.0:
        fade_out = max(0.05, dur_sec - 0.15)
        af.append(f"afade=t=in:st=0:d=0.08,afade=t=out:st={fade_out:.2f}:d=0.15")
    if af:
        cmd += ["-af", ",".join(af)]
    cmd += ["-ar", str(sample_rate), "-ac", str(channels), "-c:a", "pcm_s16le", dst_wav]
    subprocess.run(cmd, check=True)


def acquire_wikimedia_sfx(out_name, candidate_queries, start_sec=0.5, dur_sec=8.0, channels=1):
    dst_wav = os.path.join(AUDIO_DIR, f"{out_name}.wav")
    if os.path.exists(dst_wav) and os.path.getsize(dst_wav) > 4000:
        RECORDS.append(("WikimediaAudio", out_name, "CC0/CC-BY", "cached", dst_wav, "cached"))
        return True

    raw_dir = os.path.join(ROOT, "Temp", "RawWikimediaAudio")
    os.makedirs(raw_dir, exist_ok=True)
    chosen = None
    for q in candidate_queries:
        titles = [q] if q.startswith("File:") else search_wikimedia_audio(q, limit=4)
        for t in titles:
            info = get_wikimedia_file_info(t)
            if info and info["size"] > 8000 and info["size"] < 25 * 1024 * 1024:
                if info["preferred"] or chosen is None:
                    chosen = info
                    if info["preferred"]:
                        break
        if chosen and chosen["preferred"]:
            break

    if not chosen:
        RECORDS.append(("WikimediaAudio", out_name, "NONE", str(candidate_queries), dst_wav, "not_found"))
        return False

    ext = os.path.splitext(urllib.parse.urlparse(chosen["url"]).path)[1] or ".ogg"
    raw_path = os.path.join(raw_dir, f"{out_name}{ext}")
    try:
        download_file(chosen["url"], raw_path, delay=1.1)
        convert_to_wav(raw_path, dst_wav, start_sec=start_sec, dur_sec=dur_sec, channels=channels)
        RECORDS.append(("WikimediaAudio", out_name, chosen["license"], chosen["url"], dst_wav, f"ok:{chosen['title']}"))
        return True
    except Exception as e:
        RECORDS.append(("WikimediaAudio", out_name, chosen["license"], chosen["url"], dst_wav, f"err:{e}"))
        return False


def main():
    print("=== Step 1A: Fast Props, Cliffs & 2K Terrain PBR Textures ===", flush=True)
    for m in ["coastal_cliff_04", "barrel_03"]:
        try:
            download_polyhaven_gltf(m, PH_MODELS, res="1k")
            print(f"[Prop/Rock] {m} ok", flush=True)
        except Exception as e:
            print(f"[Prop/Rock] {m} ERR: {e}", flush=True)

    for t in ["forest_leaves_02", "brown_mud_leaves_01", "dry_river_pebbles"]:
        try:
            download_polyhaven_textures(t, res="2k", maps=("Diffuse", "nor_gl", "Rough"))
            print(f"[Tex] {t} ok", flush=True)
        except Exception as e:
            print(f"[Tex] {t} ERR: {e}", flush=True)

    print("\n=== Step 1B: Mesh2Motion Human Locomotion & Interaction Clips (CC0) ===", flush=True)
    m2m_clips = [
        "walk-relaxed", "jog", "sprint", "crouch-idle", "crouch-walk",
        "jump-start", "freefall", "interact", "sitting-idle", "driving",
    ]
    for c in m2m_clips:
        res = download_m2m_anim(c)
        print(f"[M2M] {c}: {'ok' if res else 'failed'}", flush=True)

    print("\n=== Step 1C: Wikimedia Commons Real Recorded Audio (CC0/PD/CC-BY) ===", flush=True)
    audio_jobs = [
        ("SFX_Birds_Real", ["File:Songbirds in forest.ogg", "forest birds singing morning"], 1.0, 12.0, 2),
        ("SFX_Crickets_Night_Real", ["File:Field crickets chirping at night.ogg", "crickets night chirping"], 0.5, 12.0, 2),
        ("SFX_Waterfall_Real", ["File:Waterfall sound.ogg", "waterfall rushing water nature"], 1.0, 10.0, 2),
        ("SFX_River_Real", ["File:Stream water flowing.ogg", "river babbling brook stream water"], 1.0, 12.0, 2),
        ("SFX_Wind_Forest_Real", ["wind through trees leaves forest"], 1.0, 12.0, 2),
        ("SFX_Step_Gravel_Real", ["footsteps walking gravel dirt path"], 0.2, 0.45, 1),
        ("SFX_Step_Grass_Real", ["footsteps walking grass leaves"], 0.2, 0.45, 1),
        ("SFX_Splash_Water_Real", ["water splash wading stream"], 0.1, 0.85, 1),
        ("SFX_Hoof_Step_Real", ["File:Six_Horses_Galloping_By.ogg", "horse hooves walking trot"], 1.2, 0.38, 1),
        ("SFX_Horse_Whinny_Real", ["horse neigh whinny"], 0.1, 1.8, 1),
        ("SFX_WoodCreak_Real", ["wooden door creak barn hinges"], 0.1, 1.1, 1),
        ("SFX_ImpactHeavy_Real", ["rock boulder thud impact heavy"], 0.05, 0.9, 1),
    ]
    for name, queries, ss, dur, ch in audio_jobs:
        ok = acquire_wikimedia_sfx(name, queries, start_sec=ss, dur_sec=dur, channels=ch)
        print(f"[Audio] {name}: {'ok' if ok else 'not_found'}", flush=True)

    print("\n=== Step 1D: Poly Haven Mature Trees (Resumable) ===", flush=True)
    for m in ["tree_small_02", "fir_tree_01", "jacaranda_tree"]:
        try:
            print(f"[Tree] Downloading/Resuming {m} ...", flush=True)
            download_polyhaven_gltf(m, TEMP_TREES, res="1k")
            print(f"[Tree] {m} ok", flush=True)
        except Exception as e:
            print(f"[Tree] {m} ERR: {e}", flush=True)

    with open(MANIFEST_LOG, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["Source", "AssetName", "License", "URL", "LocalPath", "Status"])
        w.writerows(RECORDS)
    print(f"\nDone. Log written to {MANIFEST_LOG} ({len(RECORDS)} items).", flush=True)


if __name__ == "__main__":
    main()
