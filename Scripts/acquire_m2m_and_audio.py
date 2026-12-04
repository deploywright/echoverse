import csv
import json
import os
import shutil
import subprocess
import time
import urllib.parse
import urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
M2M_DIR = os.path.join(ROOT, "Assets", "Echoverse", "Art", "External", "Characters", "M2MAnimations")
AUDIO_DIR = os.path.join(ROOT, "Assets", "Echoverse", "Art", "Immersive", "Audio", "RealSFX")
RAW_AUDIO = os.path.join(ROOT, "Temp", "RawWikimediaAudio")
MANIFEST = os.path.join(ROOT, "Temp", "m2m_audio_log.csv")

for d in [M2M_DIR, AUDIO_DIR, RAW_AUDIO]:
    os.makedirs(d, exist_ok=True)

USER_AGENT = "EchoverseUnityResearch/1.0 (https://commons.wikimedia.org; realistic-living-world)"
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
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    tmp = dest + ".part"
    with urllib.request.urlopen(req, timeout=45) as resp, open(tmp, "wb") as f:
        shutil.copyfileobj(resp, f)
    os.replace(tmp, dest)
    return True, "downloaded"


def download_m2m(clip_name):
    dest = os.path.join(M2M_DIR, f"{clip_name}.glb")
    url = f"https://raw.githubusercontent.com/scottpetrovic/mesh2motion-app/main/static/assets/human/animations/{urllib.parse.quote(clip_name)}.glb"
    try:
        download_file(url, dest, delay=0.1)
        RECORDS.append(("Mesh2Motion", clip_name, "CC0", url, dest, "ok"))
        return True
    except Exception as e:
        RECORDS.append(("Mesh2Motion", clip_name, "CC0", url, dest, f"err:{e}"))
        return False


def search_wikimedia_audio(query, limit=10):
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
            return {
                "title": title,
                "url": ii["url"],
                "license": lic,
                "size": ii.get("size", 0),
                "preferred": ("SA" not in lic_up),
            }
    return None


def convert_to_wav(src_path, dst_wav, start_sec=0.0, dur_sec=None, sample_rate=44100, channels=2):
    cmd = ["ffmpeg", "-y", "-hide_banner", "-loglevel", "error"]
    if start_sec > 0:
        cmd += ["-ss", f"{start_sec:.2f}"]
    cmd += ["-i", src_path]
    if dur_sec is not None:
        cmd += ["-t", f"{dur_sec:.2f}"]
    af = ["loudnorm=I=-18:TP=-2:LRA=9"]
    if dur_sec is not None and dur_sec >= 2.0:
        fade_out = max(0.05, dur_sec - 0.15)
        af.append(f"afade=t=in:st=0:d=0.08,afade=t=out:st={fade_out:.2f}:d=0.15")
    cmd += ["-af", ",".join(af), "-ar", str(sample_rate), "-ac", str(channels), "-c:a", "pcm_s16le", dst_wav]
    subprocess.run(cmd, check=True)


def acquire_wikimedia(out_name, queries, start_sec=0.5, dur_sec=8.0, channels=1):
    dst_wav = os.path.join(AUDIO_DIR, f"{out_name}.wav")
    if os.path.exists(dst_wav) and os.path.getsize(dst_wav) > 4000:
        print(f"[Audio] {out_name}: cached", flush=True)
        return True

    chosen = None
    for q in queries:
        titles = [q] if q.startswith("File:") else search_wikimedia_audio(q, limit=8)
        for t in titles:
            info = get_wikimedia_file_info(t)
            if info and 8000 < info["size"] < 30 * 1024 * 1024:
                if info["preferred"] or chosen is None:
                    chosen = info
                    if info["preferred"]:
                        break
        if chosen and chosen["preferred"]:
            break

    if not chosen:
        print(f"[Audio] {out_name}: NOT FOUND", flush=True)
        RECORDS.append(("WikimediaAudio", out_name, "NONE", str(queries), dst_wav, "not_found"))
        return False

    ext = os.path.splitext(urllib.parse.urlparse(chosen["url"]).path)[1] or ".ogg"
    raw_path = os.path.join(RAW_AUDIO, f"{out_name}{ext}")
    try:
        download_file(chosen["url"], raw_path, delay=1.1)
        convert_to_wav(raw_path, dst_wav, start_sec=start_sec, dur_sec=dur_sec, channels=channels)
        print(f"[Audio] {out_name}: ok ({chosen['license']}) {chosen['title']}", flush=True)
        RECORDS.append(("WikimediaAudio", out_name, chosen["license"], chosen["url"], dst_wav, f"ok:{chosen['title']}"))
        return True
    except Exception as e:
        print(f"[Audio] {out_name}: ERR {e}", flush=True)
        RECORDS.append(("WikimediaAudio", out_name, chosen["license"], chosen["url"], dst_wav, f"err:{e}"))
        return False


def main():
    clips = [
        "idle-subtle", "walk", "walk-relaxed", "jog", "sprint",
        "crouch-idle", "crouch-walk", "jump-start", "freefall", "jump-land",
        "interact", "mount-idle", "sitting-idle", "driving",
    ]
    for c in clips:
        ok = download_m2m(c)
        print(f"[M2M] {c}: {'ok' if ok else 'err'}", flush=True)

    jobs = [
        ("SFX_Waterfall_Real", ["waterfall"], 0.8, 10.0, 2),
        ("SFX_River_Real", ["stream water", "brook water", "river"], 0.8, 12.0, 2),
        ("SFX_Wind_Forest_Real", ["wind"], 1.0, 12.0, 2),
        ("SFX_Step_Gravel_Real", ["footsteps gravel", "footstep", "walking"], 0.2, 0.45, 1),
        ("SFX_Step_Grass_Real", ["footsteps", "leaves walking", "grass step"], 0.2, 0.45, 1),
        ("SFX_Splash_Water_Real", ["splash", "water splash"], 0.1, 0.85, 1),
        ("SFX_WoodCreak_Real", ["creak", "door creak"], 0.1, 1.1, 1),
        ("SFX_ImpactHeavy_Real", ["thunder", "crash", "thud"], 0.1, 0.9, 1),
    ]
    for name, queries, ss, dur, ch in jobs:
        acquire_wikimedia(name, queries, start_sec=ss, dur_sec=dur, channels=ch)

    with open(MANIFEST, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["Source", "AssetName", "License", "URL", "LocalPath", "Status"])
        w.writerows(RECORDS)
    print(f"Done. Wrote {MANIFEST}", flush=True)


if __name__ == "__main__":
    main()
