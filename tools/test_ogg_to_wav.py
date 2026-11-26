import soundfile as sf
import numpy as np

ogg_file = r"d:\github-code\game test\tools\extracted_riot\champ_select\15d77cee38650431.ogg"
data, samplerate = sf.read(ogg_file)
print(f"Read OGG: shape={data.shape}, samplerate={samplerate}, dtype={data.dtype}")

# Convert to mono if stereo
if len(data.shape) > 1 and data.shape[1] > 1:
    mono = data.mean(axis=1)
else:
    mono = data

# Write 16-bit PCM WAV
out_wav = r"d:\github-code\game test\tools\extracted_riot\test_draft_music.wav"
sf.write(out_wav, mono, samplerate, subtype='PCM_16')
print("Wrote test_draft_music.wav successfully! File size:", os.path.getsize(out_wav))
