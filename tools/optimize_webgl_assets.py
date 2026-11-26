import os, io, soundfile as sf, numpy as np

audio_dir = r"d:\github-code\game test\client\MobaClient\Assets\Resources\Audio"

def optimize_wav_bytes(path, target_sr=22050, max_seconds=None, loop_crossfade=1.5):
    before = os.path.getsize(path)
    with open(path, "rb") as f:
        data, sr = sf.read(io.BytesIO(f.read()))
    if len(data.shape) > 1:
        data = data.mean(axis=1)
    # Trim with smooth crossfade if max_seconds is set and audio is longer
    if max_seconds is not None and len(data) > int((max_seconds + loop_crossfade) * sr):
        keep = int(max_seconds * sr)
        fade = int(loop_crossfade * sr)
        head = data[:keep].copy()
        tail = data[keep:keep + fade]
        t = np.linspace(0.0, 1.0, fade)
        # Smooth equal-power blend of tail into start of loop so loop is seamless
        head[:fade] = head[:fade] * np.sin(t * np.pi * 0.5) + tail * np.cos(t * np.pi * 0.5)
        data = head
    # Resample via linear interpolation if sr > target_sr
    if sr > target_sr:
        ratio = target_sr / float(sr)
        new_len = int(len(data) * ratio)
        x_old = np.linspace(0.0, 1.0, len(data))
        x_new = np.linspace(0.0, 1.0, new_len)
        data = np.interp(x_new, x_old, data)
        sr = target_sr
    out_bio = io.BytesIO()
    sf.write(out_bio, data, sr, format="WAV", subtype="PCM_16")
    out_bytes = out_bio.getvalue()
    with open(path, "wb") as f:
        f.write(out_bytes)
    after = len(out_bytes)
    print(f"  [OPT] {os.path.basename(path):28s}: {before/1024/1024:6.2f} MB -> {after/1024/1024:5.2f} MB (-{(1 - after/before)*100:.1f}%)")

print("=== Optimizing Champ Select Audio for Instant WebGL Loading ===")
optimize_wav_bytes(os.path.join(audio_dir, "champ_select_draft.bytes"), target_sr=22050, max_seconds=36.0)
optimize_wav_bytes(os.path.join(audio_dir, "champ_select_final_60s.bytes"), target_sr=22050, max_seconds=24.0)
for sfx in ["champ_select_intro.bytes", "champ_select_lock_in.bytes", "champ_select_stinger.bytes", "champ_select_pick.bytes", "button_click.bytes", "button_hover.bytes"]:
    p = os.path.join(audio_dir, sfx)
    if os.path.exists(p):
        optimize_wav_bytes(p, target_sr=22050, max_seconds=None)

# Remove duplicate .bytes in ModelTextures where .png already exists (LolModel loads Texture2D .png first!)
mt_dir = r"d:\github-code\game test\client\MobaClient\Assets\Resources\ModelTextures"
removed_bytes = 0
removed_count = 0
for fname in os.listdir(mt_dir):
    if fname.endswith(".bytes"):
        png_pair = os.path.join(mt_dir, fname[:-6] + ".png")
        if os.path.exists(png_pair):
            fp = os.path.join(mt_dir, fname)
            removed_bytes += os.path.getsize(fp)
            os.remove(fp)
            meta = fp + ".meta"
            if os.path.exists(meta):
                os.remove(meta)
            removed_count += 1
print(f"\n=== Removed {removed_count} duplicate ModelTextures/*.bytes ({removed_bytes/1024/1024:.2f} MB saved) ===")
