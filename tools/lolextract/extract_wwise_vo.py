"""
Extract official Riot Wwise VO voicelines (Move, Attack, Death, Taunt/Interaction, Spell shouts)
for Lee Sin, Yasuo, Zed AND official Summoner's Rift Announcer lines (Welcome, Minions Spawn,
First Blood, Champion Kill, Shutdown, Turret Destroyed, Inhibitor Destroyed, Victory, Defeat)
directly from local C:\Riot Games\League of Legends WAD archives using vgmstream-cli.exe.
Outputs Unity-ready 16kHz 16-bit mono PCM WAV .bytes into Resources/Audio/.
"""
import io
import os
import re
import struct
import subprocess
import tempfile
import wave
import numpy as np
import soundfile as sf
import zstandard as zstd

VGMSTREAM_EXE = r"d:\github-code\game test\tools\lolextract\vgmstream\vgmstream-cli.exe"
AUDIO_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Audio"

CHAMP_WADS = {
    "leesin": (
        r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.vi_VN.wad.client",
        {
            "move": (["Play_vo_LeeSin_Move2DStandard"], 4),
            "atk": (["Play_vo_LeeSin_Attack2DGeneral"], 4),
            "death": (["Play_vo_LeeSin_Death3D"], 1),
            "kill": (["Play_vo_LeeSin_Kill3DGeneral"], 1),
            "taunt": (["Play_vo_LeeSin_FirstEncounter3DYasuo", "Play_vo_LeeSin_Joke3DGeneral"], 1),
        },
    ),
    "yasuo": (
        r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\Yasuo.vi_VN.wad.client",
        {
            "move": (["Play_vo_Yasuo_Move2DStandard"], 4),
            "atk": (["Play_vo_Yasuo_Attack2DGeneral"], 4),
            "death": (["Play_vo_Yasuo_Death3D"], 1),
            "taunt": (["Play_vo_Yasuo_Taunt3DGeneral", "Play_vo_Yasuo_Joke3DGeneral"], 1),
            "crit": (["Play_vo_Yasuo_YasuoCritAttack2_cast3D", "Play_vo_Yasuo_YasuoCritAttack3_cast3D"], 1),
        },
    ),
    "zed": (
        r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\Zed.vi_VN.wad.client",
        {
            "move": (["Play_vo_Zed_Move2DStandard"], 4),
            "atk": (["Play_vo_Zed_Attack2DGeneral"], 4),
            "death": (["Play_vo_Zed_Death3D"], 1),
            "taunt": (["Play_vo_Zed_Taunt3DGeneral", "Play_vo_Zed_Laugh3DGeneral"], 1),
            "cast_r": (["Play_vo_Zed_ZedR_cast3D"], 1),
        },
    ),
}

ANNOUNCER_WAD = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Map11.vi_VN.wad.client"
ANNOUNCER_MAP = {
    "ann_welcome": ["Play_vo_Announcer_Global_Female1Worlds23_OnWelcome", "Play_vo_Tutorial2_Intro_Welcome"],
    "ann_minions": ["Play_vo_Announcer_Female1_MinionSpawn", "Play_vo_Announcer_Global_Female1Worlds23_OnMinionsSpawn"],
    "ann_first_blood": ["Play_vo_Announcer_Female1_FirstBloodYouYourTeam", "Play_vo_Announcer_Female1_FirstBloodHeroYourTeam"],
    "ann_kill": ["Play_vo_Announcer_Female1_KillChampionYouHeroYourTeam"],
    "ann_shutdown": ["Play_vo_Announcer_Female1_ShutdownHeroYourTeam"],
    "ann_turret": ["Play_vo_Announcer_Global_Female1Worlds23_OnTurretDieEnemyTeam", "Play_vo_Announcer_Female1_TurretLostRed"],
    "ann_inhib": ["Play_vo_Announcer_Female1_InhibitorLostEnemyTeam", "Play_vo_Announcer_Global_Female1Worlds23_OnDampenerDieEnemyTeam"],
    "ann_inhib_respawn": ["Play_vo_Announcer_Female1_InhibitorRespawnYourTeam"],
    "ann_victory": ["Play_vo_Announcer_Global_Female1_OnVictory", "Play_vo_Announcer_Female1_VictoryBlue"],
    "ann_defeat": ["Play_vo_Announcer_Global_Female1_OnDefeat"],
}


def fnv1_32(s: str) -> int:
    h = 0x811C9DC5
    for b in s.lower().encode("utf-8"):
        h = (h * 0x01000193) & 0xFFFFFFFF
        h ^= b
    return h


def read_wad_index(wad_path: str):
    with open(wad_path, "rb") as f:
        header = f.read(272)
        assert header[:2] == b"RW"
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
    return None


def parse_wpk(data: bytes):
    assert data[:4] == b"r3d2"
    ver, count = struct.unpack_from("<II", data, 4)
    offsets = struct.unpack_from(f"<{count}I", data, 12)
    wems = {}
    for off in offsets:
        if off == 0 or off + 12 > len(data):
            continue
        data_off, data_len, name_len = struct.unpack_from("<III", data, off)
        name_bytes = data[off + 12 : off + 12 + name_len * 2]
        name = name_bytes.decode("utf-16-le", errors="ignore").rstrip("\x00")
        try:
            wid = int(name.split(".")[0])
            if data_off + data_len <= len(data) and data_len > 64:
                wems[wid] = data[data_off : data_off + data_len]
        except Exception:
            pass
    return wems


def parse_bnk_hirc(data: bytes, objs: dict):
    pos = 0
    while pos + 8 <= len(data):
        tag = data[pos : pos + 4]
        sz = struct.unpack_from("<I", data, pos + 4)[0]
        body = data[pos + 8 : pos + 8 + sz]
        pos += 8 + sz
        if tag == b"HIRC" and len(body) >= 4:
            cnt = struct.unpack_from("<I", body, 0)[0]
            p = 4
            for _ in range(cnt):
                if p + 9 > len(body):
                    break
                otype = body[p]
                osz = struct.unpack_from("<I", body, p + 1)[0]
                obody = body[p + 5 : p + 5 + osz]
                oid = struct.unpack_from("<I", obody, 0)[0]
                objs[oid] = (otype, obody)
                p += 5 + osz


def load_wad_wwise(wad_path: str):
    idx = read_wad_index(wad_path)
    wems = {}
    objs = {}
    with open(wad_path, "rb") as f:
        for h, ent in idx.items():
            if ent[3] not in (0, 1, 3):
                continue
            d = extract_entry(f, ent)
            if not d or len(d) < 8:
                continue
            if d[:4] == b"r3d2":
                wems.update(parse_wpk(d))
            elif d[:4] == b"BKHD":
                parse_bnk_hirc(d, objs)
    return wems, objs


def get_exact_children(oid: int, obody: bytes, objs: dict):
    """Find Wwise Children list [u32 count][count * u32 childIds] without traversing upward to ActorMixer parent."""
    best = []
    n = len(obody)
    for off in range(4, n - 8):
        cnt = struct.unpack_from("<I", obody, off)[0]
        if 1 <= cnt <= 200 and off + 4 + cnt * 4 <= n:
            ids = struct.unpack_from(f"<{cnt}I", obody, off + 4)
            if all((x != oid and x in objs and objs[x][0] in (2, 5, 6)) for x in ids):
                if len(ids) > len(best):
                    best = list(ids)
    return best


def resolve_event_wems(event_name: str, objs: dict, wems: dict):
    eh = fnv1_32(event_name)
    if eh not in objs:
        return []
    otype, obody = objs[eh]
    if otype != 4 or len(obody) < 9:
        return []
    c1 = obody[4]
    if 5 + c1 * 4 > len(obody):
        return []
    action_ids = struct.unpack_from(f"<{c1}I", obody, 5)
    found_wems = []
    seen_wems = set()
    visited = set()
    stack = []

    for aid in action_ids:
        if aid in objs:
            at, ab = objs[aid]
            if at == 3 and len(ab) >= 10:
                tid = struct.unpack_from("<I", ab, 6)[0]
                if tid in objs:
                    stack.append(tid)

    while stack:
        oid = stack.pop()
        if oid in visited or oid not in objs:
            continue
        visited.add(oid)
        ot, ob = objs[oid]
        if ot == 2:
            for off in range(4, len(ob) - 3):
                val = struct.unpack_from("<I", ob, off)[0]
                if val in wems and val not in seen_wems:
                    seen_wems.add(val)
                    found_wems.append(val)
                    break
        elif ot in (5, 6):
            for ch in get_exact_children(oid, ob, objs):
                if ch not in visited:
                    stack.append(ch)
    return found_wems


def decode_wem_to_unity_wav(wem_bytes: bytes, target_sr: int = 16000, max_seconds: float = 4.5) -> bytes:
    with tempfile.TemporaryDirectory() as td:
        in_p = os.path.join(td, "in.wem")
        out_p = os.path.join(td, "out.wav")
        with open(in_p, "wb") as wf:
            wf.write(wem_bytes)
        res = subprocess.run([VGMSTREAM_EXE, "-o", out_p, in_p], capture_output=True)
        if res.returncode != 0 or not os.path.exists(out_p):
            raise RuntimeError(f"vgmstream failed: {res.stderr.decode(errors='ignore')}")
        samples, sr = sf.read(out_p, dtype="float32", always_2d=True)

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


def main():
    os.makedirs(AUDIO_OUT, exist_ok=True)
    total_bytes = 0
    total_files = 0

    # 1. Champions VO
    for slug, (wad_path, spec) in CHAMP_WADS.items():
        print(f"\n=== Extracting {slug.upper()} VO ===")
        wems, objs = load_wad_wwise(wad_path)
        for action_key, (candidates, max_count) in spec.items():
            chosen_ids = []
            for ev in candidates:
                ids = resolve_event_wems(ev, objs, wems)
                if ids:
                    # Pick nicely sized clips (avoid tiny 0.2s grunts for Move/Attack when real lines exist)
                    sorted_ids = sorted(ids, key=lambda i: len(wems[i]), reverse=True)
                    for wid in sorted_ids:
                        if wid not in chosen_ids:
                            chosen_ids.append(wid)
                        if len(chosen_ids) >= max_count:
                            break
                if len(chosen_ids) >= max_count:
                    break

            if not chosen_ids:
                print(f"  [MISS] {slug}_{action_key} ({candidates})")
                continue

            for idx_i, wid in enumerate(chosen_ids[:max_count], 1):
                wav = decode_wem_to_unity_wav(wems[wid], target_sr=16000, max_seconds=4.5)
                suffix = f"_{idx_i}" if max_count > 1 else ""
                out_name = f"vo_{slug}_{action_key}{suffix}.bytes"
                with open(os.path.join(AUDIO_OUT, out_name), "wb") as wf:
                    wf.write(wav)
                dur = (len(wav) - 44) / (16000 * 2)
                total_bytes += len(wav)
                total_files += 1
                print(f"  [OK] {out_name} ({len(wav)//1024} KB, {dur:.2f}s) <- wem {wid}")

    # 2. Announcer VO
    print("\n=== Extracting SUMMONER'S RIFT ANNOUNCER VO ===")
    ann_wems, ann_objs = load_wad_wwise(ANNOUNCER_WAD)
    for out_key, candidates in ANNOUNCER_MAP.items():
        chosen = None
        for ev in candidates:
            ids = resolve_event_wems(ev, ann_objs, ann_wems)
            if ids:
                chosen = ids[0]
                break
        if chosen is None:
            print(f"  [MISS] {out_key} ({candidates})")
            continue
        wav = decode_wem_to_unity_wav(ann_wems[chosen], target_sr=16000, max_seconds=4.5)
        out_name = f"{out_key}.bytes"
        with open(os.path.join(AUDIO_OUT, out_name), "wb") as wf:
            wf.write(wav)
        dur = (len(wav) - 44) / (16000 * 2)
        total_bytes += len(wav)
        total_files += 1
        print(f"  [OK] {out_name} ({len(wav)//1024} KB, {dur:.2f}s) <- wem {chosen}")

    print(f"\nDONE! Extracted {total_files} official Riot VO clips ({total_bytes / (1024*1024):.2f} MB uncompressed WAV).")


if __name__ == "__main__":
    main()
