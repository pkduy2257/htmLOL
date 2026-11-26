"""
Extract new LoL item HD icons (19 items for Crit/Lethality/Bruiser/Control Ward/Refillable)
and official Riot OGG champion voicelines (choose-vo, ban-vo, sfx-audios) + UI/postgame cues
into Unity Resources/Icons and Resources/Audio (.bytes PCM 16-bit mono 22050 Hz WAV).
"""
import io
import json
import os
import struct
import wave
import numpy as np
import soundfile as sf
import xxhash
import zstandard as zstd
from PIL import Image

WAD_PATHS = [
    r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets.wad",
    r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets2.wad",
]
LOCALE_WAD_PATH = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\vi_vn-assets.wad"
POSTGAME_WAD = r"C:\Riot Games\League of Legends\Plugins\rcp-fe-lol-postgame\assets.wad"
STATIC_WAD = r"C:\Riot Games\League of Legends\Plugins\rcp-fe-lol-static-assets\assets.wad"

ICON_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Icons"
AUDIO_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Audio"

PREFIX = "plugins/rcp-be-lol-game-data/global/default/"
LOCALE_PREFIX = "plugins/rcp-be-lol-game-data/global/vi_vn/"

NEW_RIOT_ITEM_IDS = [
    2031,  # Refillable Potion
    2055,  # Control Ward
    1018,  # Cloak of Agility
    3134,  # Serrated Dirk
    3057,  # Sheen
    3086,  # Zeal
    3035,  # Last Whisper
    3031,  # Infinity Edge
    3046,  # Phantom Dancer
    6673,  # Immortal Shieldbow
    3153,  # Blade of the Ruined King
    3078,  # Trinity Force
    3074,  # Ravenous Hydra
    3142,  # Youmuu's Ghostblade
    6692,  # Eclipse
    6694,  # Serylda's Grudge
    3053,  # Sterak's Gage
    3026,  # Guardian Angel
    3814,  # Edge of Night
]


def hash_path(rel_path: str, prefix: str = PREFIX) -> int:
    full = (prefix + rel_path.lstrip("/")).lower()
    return xxhash.xxh64(full.encode("utf-8"), seed=0).intdigest()


def read_wad_index(wad_path: str):
    with open(wad_path, "rb") as f:
        header = f.read(272)
        assert header[:2] == b"RW", f"Not WAD: {wad_path}"
        count = struct.unpack_from("<I", header, 268)[0]
        raw = f.read(count * 32)
    index = {}
    for i in range(count):
        h, off, csize, usize, ctype = struct.unpack_from("<QIIIB", raw, i * 32)
        index[h] = (off, csize, usize, ctype)
    return index


def extract_entry(f, entry):
    off, csize, usize, ctype = entry
    f.seek(off)
    data = f.read(csize)
    if ctype == 0:
        return data
    if ctype == 3:
        return zstd.ZstdDecompressor().decompress(data, max_output_size=usize)
    if ctype == 1:
        import gzip
        return gzip.decompress(data)
    raise RuntimeError(f"Unsupported compression {ctype}")


def convert_image_to_png(data: bytes) -> bytes:
    if data[:8] == b"\x89PNG\r\n\x1a\n":
        return data
    img = Image.open(io.BytesIO(data)).convert("RGBA")
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


def ogg_bytes_to_unity_wav_bytes(ogg_data: bytes, target_sr: int = 22050, max_seconds: float = 8.0) -> bytes:
    samples, sr = sf.read(io.BytesIO(ogg_data), dtype="float32", always_2d=True)
    mono = samples.mean(axis=1)
    if sr != target_sr:
        new_len = max(1, int(round(len(mono) * target_sr / sr)))
        old_idx = np.linspace(0.0, len(mono) - 1, num=len(mono), dtype=np.float64)
        new_idx = np.linspace(0.0, len(mono) - 1, num=new_len, dtype=np.float64)
        mono = np.interp(new_idx, old_idx, mono).astype(np.float32)
    max_samples = int(target_sr * max_seconds)
    if len(mono) > max_samples:
        mono = mono[:max_samples]
    peak = float(np.max(np.abs(mono))) if len(mono) > 0 else 0.0
    if peak > 0.001:
        mono = mono * min(1.0, 0.92 / peak)
    pcm = np.clip(mono * 32767.0, -32768.0, 32767.0).astype("<i2")
    out = io.BytesIO()
    with wave.open(out, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(target_sr)
        wf.writeframes(pcm.tobytes())
    return out.getvalue()


def synth_ping_wav(freq_a: float, freq_b: float, dur: float = 0.32, target_sr: int = 22050) -> bytes:
    """Clean Hextech crystalline ping sound (harmonic chime)."""
    n = int(target_sr * dur)
    t = np.arange(n, dtype=np.float32) / target_sr
    env = np.exp(-t * 11.0) * np.minimum(1.0, t / 0.008)
    s1 = np.sin(2.0 * np.pi * freq_a * t) * 0.65 + np.sin(2.0 * np.pi * (freq_a * 2.0) * t) * 0.22
    t2 = np.maximum(0.0, t - 0.07)
    env2 = np.where(t >= 0.07, np.exp(-t2 * 10.0) * np.minimum(1.0, t2 / 0.006), 0.0)
    s2 = np.sin(2.0 * np.pi * freq_b * t2) * 0.7 + np.sin(2.0 * np.pi * (freq_b * 1.5) * t2) * 0.2
    mono = (s1 * env + s2 * env2) * 0.85
    pcm = np.clip(mono * 32767.0, -32768.0, 32767.0).astype("<i2")
    out = io.BytesIO()
    with wave.open(out, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(target_sr)
        wf.writeframes(pcm.tobytes())
    return out.getvalue()


def main():
    os.makedirs(ICON_OUT, exist_ok=True)
    os.makedirs(AUDIO_OUT, exist_ok=True)

    indices = [(p, read_wad_index(p)) for p in WAD_PATHS]
    loc_index = read_wad_index(LOCALE_WAD_PATH)
    files = {p: open(p, "rb") for p in WAD_PATHS}

    def find_default(rel_path: str):
        clean = rel_path.replace("/lol-game-data/assets/", "").lstrip("/")
        h = hash_path(clean, PREFIX)
        for p, idx in indices:
            if h in idx:
                return extract_entry(files[p], idx[h]), clean
        return None, clean

    try:
        # 1. Extract 19 new item HD icons from items.json
        with open(LOCALE_WAD_PATH, "rb") as lf:
            h_items = hash_path("v1/items.json", LOCALE_PREFIX)
            items_data = json.loads(extract_entry(lf, loc_index[h_items]).decode("utf-8"))
        by_id = {it["id"]: it for it in items_data}

        print("=== Extracting Item Icons ===")
        for rid in NEW_RIOT_ITEM_IDS:
            it = by_id.get(rid)
            if not it:
                print(f"[MISS-JSON] item {rid}")
                continue
            raw, clean = find_default(it.get("iconPath", ""))
            if raw:
                out_path = os.path.join(ICON_OUT, f"item_{rid}.bytes")
                png = convert_image_to_png(raw)
                with open(out_path, "wb") as wf:
                    wf.write(png)
                print(f"[OK] item_{rid}.bytes ({len(png)} B) - {it.get('name')} <- {clean}")
            else:
                print(f"[MISS-WAD] item {rid} ({it.get('name')}): {clean}")

        # 2. Extract Champion Voicelines (choose-vo, ban-vo, sfx-audios)
        print("\n=== Extracting Champion Voicelines & SFX ===")
        champs = [("leesin", 64), ("yasuo", 157), ("zed", 238)]
        for slug, cid in champs:
            for kind, prefix_out in [
                ("champion-choose-vo", f"vo_{slug}_select"),
                ("champion-ban-vo", f"vo_{slug}_ult"),
                ("champion-sfx-audios", f"sfx_{slug}_stinger"),
            ]:
                rel = f"v1/{kind}/{cid}.ogg"
                raw, _ = find_default(rel)
                if raw:
                    wav_data = ogg_bytes_to_unity_wav_bytes(raw, target_sr=22050, max_seconds=6.5)
                    out_path = os.path.join(AUDIO_OUT, f"{prefix_out}.bytes")
                    with open(out_path, "wb") as wf:
                        wf.write(wav_data)
                    dur = (len(wav_data) - 44) / (22050 * 2)
                    print(f"[OK] {prefix_out}.bytes ({len(wav_data)} B, {dur:.2f}s) <- {rel}")
                else:
                    print(f"[MISS] {prefix_out} <- {rel}")

        # 3. Extract Victory / Defeat fanfare from rcp-fe-lol-postgame if known paths exist
        print("\n=== Checking Postgame & Static Audio ===")
        if os.path.exists(POSTGAME_WAD):
            pg_idx = read_wad_index(POSTGAME_WAD)
            pg_candidates = [
                ("sfx_victory", "plugins/rcp-fe-lol-postgame/global/default/sounds/sfx-eog-victory-banner.ogg"),
                ("sfx_defeat", "plugins/rcp-fe-lol-postgame/global/default/sounds/sfx-eog-defeat-banner.ogg"),
                ("sfx_victory", "plugins/rcp-fe-lol-postgame/global/default/audio/sfx-eog-victory-banner.ogg"),
                ("sfx_defeat", "plugins/rcp-fe-lol-postgame/global/default/audio/sfx-eog-defeat-banner.ogg"),
            ]
            with open(POSTGAME_WAD, "rb") as pf:
                for out_name, full_path in pg_candidates:
                    h = xxhash.xxh64(full_path.lower().encode("utf-8"), seed=0).intdigest()
                    if h in pg_idx:
                        wav_data = ogg_bytes_to_unity_wav_bytes(extract_entry(pf, pg_idx[h]), 22050, 5.0)
                        with open(os.path.join(AUDIO_OUT, f"{out_name}.bytes"), "wb") as wf:
                            wf.write(wav_data)
                        print(f"[OK] {out_name}.bytes <- {full_path}")

        # 4. Generate crisp Hextech Ping audio cues (OnMyWay, Danger, Assist, Missing) + Crit/Shop Undo SFX
        pings = {
            "ping_omw": (784.0, 1046.5, 0.30),      # G5 -> C6 bright cyan ping
            "ping_danger": (587.3, 440.0, 0.34),    # D5 -> A4 alert ping
            "ping_assist": (659.3, 880.0, 0.32),    # E5 -> A5 blue assist chime
            "ping_missing": (523.3, 622.3, 0.32),   # C5 -> Eb5 question chime
            "sfx_crit": (920.0, 1380.0, 0.18),      # sharp metallic crit strike
            "sfx_plate_break": (420.0, 660.0, 0.36),# gold plate shatter chime
            "sfx_shop_undo": (660.0, 494.0, 0.20),  # crisp undo reverse chime
        }
        for name, (fa, fb, dur) in pings.items():
            wav_data = synth_ping_wav(fa, fb, dur)
            out_path = os.path.join(AUDIO_OUT, f"{name}.bytes")
            with open(out_path, "wb") as wf:
                wf.write(wav_data)
            print(f"[OK] {name}.bytes ({len(wav_data)} B)")

    finally:
        for f in files.values():
            f.close()


if __name__ == "__main__":
    main()
