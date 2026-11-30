using System;
using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.Audio
{
    /// <summary>
    /// Kho âm thanh của game: nạp tệp WAV đơn âm 16 bit đặt ở Resources/Audio (đuôi .bytes, cùng cách với tranh pixel) thành AudioClip ở lần dùng đầu
    /// (có thể cắt một đoạn, lọc thông thấp cho ấm, ghép đầu đuôi để lặp mượt), rồi phát qua một nhóm AudioSource dùng chung. Không dùng bộ nhập âm thanh của Unity
    /// nên bản web không phụ thuộc vào định dạng nén của trình duyệt.
    /// Âm lượng = độ to của cue x âm lượng tổng x âm lượng kênh (hiệu ứng hoặc thoại) x độ suy giảm theo khoảng cách. Suy giảm là mặc định và người chơi không chỉnh:
    /// trong 12 mét quanh người nghe (camera bám tướng của mình) nghe đủ to, xa 48 mét thì im, giữa hai mốc giảm dần. Tiếng không có vị trí (giao diện) không suy giảm.
    /// </summary>
    public sealed class SoundBank : MonoBehaviour
    {
        // Fixed 12-voice zero-GC AudioSource pool [STEP-06C-FINAL] to prevent WebGL clipping & CPU overhead
        private const int VoiceCount = 12;
        private const float DefaultFadeOutSeconds = 0.25f;

        /// <summary>Camera-centric attenuation distances: full volume within 10m of camera ground focus, silent beyond 30m (3000u).</summary>
        public const float NearMeters = 10f;
        public const float FarMeters = 30f;

        /// <summary>Nối đầu cắt và đuôi cắt của một đoạn bằng vài mili giây nhỏ dần để không bị tiếng tách.</summary>
        private const float EdgeFadeSeconds = 0.03f;

        private const string MasterKey = "moba.volume.master";
        private const string EffectsKey = "moba.volume.effects";
        private const string VoiceKey = "moba.volume.voice";

        /// <summary>Một kênh phát: nguồn âm, độ to gốc, mức ưu tiên (0 = Announcer/UI/TurretAlert, 1 = Champion, 2 = Minion), vị trí và đường bao.</summary>
        internal sealed class Voice
        {
            public AudioSource Source;
            public AudioClip PendingClip;
            public float PendingUntil;
            public float Volume;
            public SoundBus Bus;
            public int Priority;
            public bool Positional;
            public Vector3 Position;
            public Transform Follow;
            public float StartedAt;
            public float FadeInSeconds;
            public float FadeOutStartsAt = -1f;
            public float FadeOutSeconds = DefaultFadeOutSeconds;
            public Handle ReusableHandle;
        }

        /// <summary>Tay cầm một tiếng đang phát (tiếng lặp) để tắt sớm.</summary>
        public sealed class Handle
        {
            internal Voice Voice;
        }

        private static SoundBank instance;
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static bool volumesLoaded;
        private static float masterVolume = 0.8f;
        private static float effectsVolume = 1f;
        private static float voiceVolume = 1f;
        private static int variationSeed;
        private static float currentDuckFactor = 1f;

        /// <summary>Tắt hẳn âm thanh (trang mở với ?mute=1).</summary>
        public static bool Muted;

        /// <summary>Camera-centric ground focus position & right axis for authentic MOBA spatialization + Left/Right Stereo Panning.</summary>
        public static Vector3 ListenerPosition { get; set; }
        public static Vector3 ListenerRight { get; set; } = Vector3.right;

        /// <summary>Số lần đã phát và tên đoạn phát gần nhất; để smoke test kiểm tra sự kiện có kéo theo tiếng.</summary>
        public static int PlayCount { get; private set; }
        public static int MissingClipCount { get; private set; }
        public static int LoadedRiotOggCount { get; private set; }

        public static string LastClip { get; private set; }

        /// <summary>Âm lượng thật của tiếng vừa phát lúc bắt đầu (sau khi nhân độ to, âm lượng tổng, kênh và suy giảm theo khoảng cách); để smoke test kiểm tra.</summary>
        public static float LastVolume { get; private set; }

        public static float MasterVolume
        {
            get
            {
                EnsureVolumes();
                return masterVolume;
            }
            set
            {
                EnsureVolumes();
                masterVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MasterKey, masterVolume);
            }
        }

        public static float EffectsVolume
        {
            get
            {
                EnsureVolumes();
                return effectsVolume;
            }
            set
            {
                EnsureVolumes();
                effectsVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(EffectsKey, effectsVolume);
            }
        }

        public static float VoiceVolume
        {
            get
            {
                EnsureVolumes();
                return voiceVolume;
            }
            set
            {
                EnsureVolumes();
                voiceVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VoiceKey, voiceVolume);
            }
        }

        /// <summary>Ghi các mức âm lượng xuống bộ nhớ trình duyệt (gọi khi người chơi thả thanh chỉnh).</summary>
        public static void SaveVolumes()
        {
            PlayerPrefs.Save();
        }

        private static void EnsureVolumes()
        {
            if (volumesLoaded)
            {
                return;
            }
            volumesLoaded = true;
            masterVolume = PlayerPrefs.GetFloat(MasterKey, 0.8f);
            effectsVolume = PlayerPrefs.GetFloat(EffectsKey, 1f);
            voiceVolume = PlayerPrefs.GetFloat(VoiceKey, 1f);
        }

        /// <summary>Độ suy giảm theo khoảng cách (mét) tới người nghe: 1 trong mốc gần, 0 ngoài mốc xa, giữa hai mốc giảm dần.</summary>
        public static float Attenuation(float distanceMeters)
        {
            if (distanceMeters <= NearMeters)
            {
                return 1f;
            }
            if (distanceMeters >= FarMeters)
            {
                return 0f;
            }
            float t = (distanceMeters - NearMeters) / (FarMeters - NearMeters);
            return Mathf.Pow(1f - t, 1.5f);
        }

        private static float DistanceToListener(Vector3 position)
        {
            Vector3 offset = position - ListenerPosition;
            offset.y = 0f;
            return offset.magnitude;
        }

        private static float BusVolume(SoundBus bus)
        {
            if (bus == SoundBus.Voice)
            {
                return VoiceVolume;
            }
            return EffectsVolume;
        }

        private readonly List<Voice> voices = new List<Voice>();
        private int nextVoice;

        /// <summary>Phát một tiếng không có vị trí (giao diện): không suy giảm theo khoảng cách.</summary>
        public static void Play(SoundCue cue, float volumeScale)
        {
            Start(cue, false, Vector3.zero, null, volumeScale, 0f, -1f, false, DefaultFadeOutSeconds);
        }

        /// <summary>Phát một tiếng tại một điểm trên sân: nhỏ dần khi xa người nghe, im ngoài 48 mét.</summary>
        public static void Play(SoundCue cue, Vector3 worldPosition, float volumeScale)
        {
            Start(cue, true, worldPosition, null, volumeScale, 0f, -1f, false, DefaultFadeOutSeconds);
        }

        /// <summary>
        /// Phát một tiếng lặp bám theo một đối tượng (tiếng lửa cháy trên người bị thiêu) trong seconds giây: vào dần trong fadeInSeconds giây,
        /// ra dần trong fadeOutSeconds giây cuối rồi tắt. Trả về tay cầm để tắt sớm bằng <see cref="Stop"/>; null nếu không phát được.
        /// </summary>
        public static Handle PlayLoop(SoundCue cue, Transform follow, float seconds, float fadeInSeconds, float fadeOutSeconds)
        {
            return Start(cue, true, follow.position, follow, 1f, fadeInSeconds, seconds - fadeOutSeconds, true, fadeOutSeconds);
        }

        /// <summary>
        /// Phát một đoạn âm thanh hoặc nhạc nền lặp 2D (giao diện, phòng chọn tướng): không suy giảm theo khoảng cách.
        /// Trả về tay cầm để tắt khi cần bằng <see cref="Stop"/>.
        /// </summary>
        public static Handle PlayLoop2D(SoundCue cue, float volumeScale, float fadeInSeconds = 0.5f)
        {
            return Start(cue, false, Vector3.zero, null, volumeScale, fadeInSeconds, -1f, true, DefaultFadeOutSeconds);
        }

        /// <summary>Tắt một tiếng lặp: nhỏ dần nhanh rồi dừng.</summary>
        public static void Stop(Handle handle)
        {
            if (handle == null || handle.Voice == null)
            {
                return;
            }
            handle.Voice.FadeOutStartsAt = Time.unscaledTime;
            handle.Voice.FadeOutSeconds = 0.2f;
        }

        private static float lastYasuoQ3ReadySoundAt = -10f;

        /// <summary>Phát hiệu ứng gió/tiếng sáo nhẹ cùng tín hiệu Q3 ready khi Yasuo tích đủ 2 cộng dồn Tụ Bão (chống spam 2.5s).</summary>
        public static void PlayYasuoQ3Ready(Vector3 worldPosition)
        {
            float now = Time.unscaledTime;
            if (now - lastYasuoQ3ReadySoundAt < 2.5f)
            {
                return;
            }
            lastYasuoQ3ReadySoundAt = now;
            Play(SoundCues.YasuoQ3ReadyWind(), worldPosition, 0.85f);
        }

        /// <summary>Tắt mọi tiếng đang phát (rời trận).</summary>
        public static void StopAll()
        {
            if (instance == null)
            {
                return;
            }
            foreach (Voice voice in instance.voices)
            {
                voice.Source.Stop();
                voice.FadeOutStartsAt = -1f;
            }
        }

        private static Handle Start(SoundCue cue, bool positional, Vector3 position, Transform follow, float volumeScale, float fadeInSeconds,
            float fadeOutStartsAfter, bool loop, float fadeOutSeconds)
        {
            if (Muted || cue == null)
            {
                return null;
            }
            AudioClip clip = Load(cue, loop);
            if (clip == null)
            {
                return null;
            }
            EnsureInstance();
            // Priority tiers: 0 = Non-positional UI / Announcer / Turret Warning (never stolen), 1 = Champion combat, 2 = Minion/distant
            int priority = (!positional || cue.Bus == SoundBus.Voice) ? 0 : (volumeScale >= 0.85f ? 1 : 2);
            Voice voice = instance.Acquire(priority);
            voice.Priority = priority;
            voice.Positional = positional;
            voice.Position = position;
            voice.Follow = follow;
            voice.Bus = cue.Bus;
            // Subtle organic SFX pitch/volume micro-variation on non-looping positional combat hits (kills machine-gun repetition)
            float pitchJitter = 1f;
            float volJitter = 1f;
            if (!loop && positional && cue.Bus == SoundBus.Effects)
            {
                variationSeed = unchecked(variationSeed * 1664525 + 1013904223);
                float u1 = ((variationSeed & 0xFF) / 255f) * 2f - 1f;
                float u2 = (((variationSeed >> 8) & 0xFF) / 255f) * 2f - 1f;
                pitchJitter = 1f + u1 * 0.035f;
                volJitter = 1f + u2 * 0.05f;
            }
            voice.Volume = cue.Volume * volumeScale * volJitter;
            voice.StartedAt = Time.unscaledTime;
            voice.FadeInSeconds = fadeInSeconds;
            voice.FadeOutSeconds = fadeOutSeconds;
            voice.FadeOutStartsAt = -1f;
            if (loop && fadeOutStartsAfter >= 0f)
            {
                voice.FadeOutStartsAt = voice.StartedAt + fadeOutStartsAfter;
            }
            else if (cue.MaxSeconds > 0f)
            {
                voice.FadeOutStartsAt = voice.StartedAt + Mathf.Max(0f, cue.MaxSeconds - fadeOutSeconds);
            }

            voice.PendingClip = null;
            voice.PendingUntil = -1f;
            voice.Source.loop = loop;
            voice.Source.pitch = Mathf.Clamp(cue.Pitch * pitchJitter, 0.5f, 2.0f);
            voice.Source.panStereo = ComputeStereoPan(voice);
            voice.Source.volume = EnvelopeVolume(voice, Time.unscaledTime);

            // Prevent WebGL "Trying to get length of sound which is not loaded yet." warning by waiting for async decode
            if (clip.loadState != AudioDataLoadState.Loaded)
            {
                if (clip.loadState == AudioDataLoadState.Unloaded)
                {
                    clip.LoadAudioData();
                }
                voice.PendingClip = clip;
                voice.PendingUntil = voice.StartedAt + 0.5f;
            }
            else
            {
                voice.Source.clip = clip;
                try
                {
                    voice.Source.Play();
                }
                catch (Exception)
                {
                    // Safe guard for WebGL AudioContext autoplay unlock before first user gesture
                    return null;
                }
            }
            PlayCount++;
            LastClip = cue.Clip;
            LastVolume = voice.Source.volume;
            return voice.ReusableHandle;
        }

        private static void EnsureInstance()
        {
            if (instance != null)
            {
                return;
            }
            GameObject root = new GameObject("SoundBank");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<SoundBank>();
            for (int index = 0; index < VoiceCount; index++)
            {
                Voice voice = new Voice();
                voice.Source = root.AddComponent<AudioSource>();
                voice.Source.playOnAwake = false;
                voice.Source.spatialBlend = 0f;
                voice.ReusableHandle = new Handle { Voice = voice };
                instance.voices.Add(voice);
            }
        }

        /// <summary>
        /// Priority-aware 32-voice pool allocator: returns the first idle voice; if all 32 are busy,
        /// steals the lowest-priority (highest Priority number) oldest voice so Announcer & Turret Alerts are never dropped.
        /// </summary>
        private Voice Acquire(int incomingPriority)
        {
            foreach (Voice voice in voices)
            {
                if (!voice.Source.isPlaying)
                {
                    return voice;
                }
            }
            Voice victim = null;
            for (int i = 0; i < voices.Count; i++)
            {
                Voice candidate = voices[i];
                if (victim == null
                    || candidate.Priority > victim.Priority
                    || (candidate.Priority == victim.Priority && candidate.StartedAt < victim.StartedAt))
                {
                    victim = candidate;
                }
            }
            if (victim == null)
            {
                victim = voices[nextVoice];
                nextVoice = (nextVoice + 1) % voices.Count;
            }
            victim.Source.Stop();
            return victim;
        }

        private static float ComputeStereoPan(Voice voice)
        {
            if (!voice.Positional)
            {
                return 0f;
            }
            Vector3 pos = voice.Follow != null ? voice.Follow.position : voice.Position;
            Vector3 offset = pos - ListenerPosition;
            offset.y = 0f;
            return Mathf.Clamp(Vector3.Dot(offset, ListenerRight) / 14f, -0.85f, 0.85f);
        }

        /// <summary>
        /// Effective channel gain using perceptual squared slider curve (gain^2), camera-centric distance attenuation,
        /// Sidechain Ducking under active Voice/Announcer cues, and smooth fade envelope.
        /// </summary>
        private static float EnvelopeVolume(Voice voice, float now)
        {
            float masterGain = MasterVolume * MasterVolume;
            float busSlider = BusVolume(voice.Bus);
            float busGain = busSlider * busSlider;
            float volume = voice.Volume * masterGain * busGain;
            if (voice.Bus == SoundBus.Effects && voice.Priority > 0)
            {
                volume *= currentDuckFactor;
            }
            if (voice.Positional)
            {
                Vector3 position = voice.Follow != null ? voice.Follow.position : voice.Position;
                volume = volume * Attenuation(DistanceToListener(position));
            }
            if (voice.FadeInSeconds > 0f)
            {
                volume = volume * Mathf.Clamp01((now - voice.StartedAt) / voice.FadeInSeconds);
            }
            if (voice.FadeOutStartsAt >= 0f && now >= voice.FadeOutStartsAt)
            {
                volume = volume * Mathf.Clamp01(1f - (now - voice.FadeOutStartsAt) / Mathf.Max(0.01f, voice.FadeOutSeconds));
            }
            // Headroom clamp (-0.5 dB safety ceiling to avoid clipping when 32 voices sum)
            return Mathf.Clamp(volume, 0f, 0.94f);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            bool voiceActive = false;
            for (int i = 0; i < voices.Count; i++)
            {
                Voice v = voices[i];
                if (v.Source.isPlaying && v.Bus == SoundBus.Voice)
                {
                    voiceActive = true;
                    break;
                }
            }
            // Smooth Sidechain Ducking (fast 60ms attack, gentle 400ms release to avoid audible pumping)
            float targetDuck = voiceActive ? 0.76f : 1.0f;
            float rate = voiceActive ? (Time.unscaledDeltaTime / 0.06f) : (Time.unscaledDeltaTime / 0.40f);
            currentDuckFactor = Mathf.MoveTowards(currentDuckFactor, targetDuck, Mathf.Max(0.01f, rate));

            foreach (Voice voice in voices)
            {
                if (voice.PendingClip != null)
                {
                    if (voice.PendingClip.loadState == AudioDataLoadState.Loaded)
                    {
                        voice.Source.clip = voice.PendingClip;
                        voice.PendingClip = null;
                        voice.PendingUntil = -1f;
                        voice.StartedAt = now;
                        voice.Source.volume = EnvelopeVolume(voice, now);
                        try { voice.Source.Play(); } catch (Exception) { }
                    }
                    else if (now >= voice.PendingUntil || voice.PendingClip.loadState == AudioDataLoadState.Failed)
                    {
                        voice.PendingClip = null;
                        voice.PendingUntil = -1f;
                    }
                    continue;
                }
                if (!voice.Source.isPlaying)
                {
                    continue;
                }
                if (voice.FadeOutStartsAt >= 0f && now >= voice.FadeOutStartsAt + voice.FadeOutSeconds)
                {
                    voice.Source.Stop();
                    voice.FadeOutStartsAt = -1f;
                    continue;
                }
                if (voice.Positional)
                {
                    voice.Source.panStereo = ComputeStereoPan(voice);
                }
                voice.Source.volume = EnvelopeVolume(voice, now);
            }
        }

        // ----- Nạp và xử lý đoạn âm thanh -----

        private static AudioClip Load(SoundCue cue, bool forLoop)
        {
            string key = cue.Clip + "|" + cue.StartSeconds.ToString("0.###") + "|" + cue.LengthSeconds.ToString("0.###") + "|" + cue.LowPassHz.ToString("0")
                + "|" + cue.Gain.ToString("0.###") + "|" + forLoop;
            AudioClip clip;
            if (clips.TryGetValue(key, out clip))
            {
                return clip;
            }

            // Lớp bổ sung tổng hợp bằng mã: không cần tệp, luôn nạp xong ngay.
            if (ProceduralSfx.IsProcedural(cue.Clip))
            {
                clip = ProceduralSfx.Generate(cue.Clip);
                clips[key] = clip;
                return clip;
            }

#if !UNITY_WEBGL || UNITY_EDITOR
            // Priority 1 [STEP-06C-FINAL]: Authentic Riot Mono 24kHz Vorbis OGG AudioClip in Resources/Audio/Riot/
            // (On WebGL runtime, bypass Unity's async WEBAudio OGG loader and use synchronous WAV .bytes decode below
            // to eliminate Unity 6 WebGL's "Trying to get length of sound which is not loaded yet." console spam.)
            if (cue.StartSeconds <= 0.001f && cue.LengthSeconds <= 0.001f && cue.LowPassHz <= 0.001f)
            {
                AudioClip riotOgg = Resources.Load<AudioClip>("Audio/Riot/" + cue.Clip);
                if (riotOgg != null)
                {
                    if (riotOgg.loadState == AudioDataLoadState.Unloaded)
                    {
                        riotOgg.LoadAudioData();
                    }
                    LoadedRiotOggCount++;
                    clips[key] = riotOgg;
                    return riotOgg;
                }
            }
#endif

            // Priority 2: Legacy mono 16-bit WAV .bytes in Resources/Audio/ (e.g. Champ Select music / rune procs)
            TextAsset asset = Resources.Load<TextAsset>("Audio/" + cue.Clip);
            if (asset == null)
            {
                MissingClipCount++;
                Debug.LogWarning("Thiếu âm thanh Audio/Riot/" + cue.Clip + " và Audio/" + cue.Clip);
                clips[key] = null;
                return null;
            }
            clip = Decode(key, asset.bytes, cue, forLoop);
            clips[key] = clip;
            return clip;
        }

        /// <summary>
        /// Đọc WAV chuẩn đơn âm 16 bit (đầu tệp 44 byte, tần số lấy mẫu ở byte 24, dữ liệu từ byte 44) thành AudioClip. Cắt từ StartSeconds dài LengthSeconds (0 là tới hết)
        /// với hai đầu nhỏ dần vài mili giây; lọc thông thấp hai lần ở LowPassHz cho tiếng trầm ấm (rồi nâng lại về đỉnh cũ); nhân Gain cho đoạn quá nhỏ (kẹp ở 0,98);
        /// và với tiếng lặp thì trộn đuôi vào đầu 80 mili giây để nối không tiếng tách. Tệp sai định dạng thì trả null.
        /// </summary>
        private static AudioClip Decode(string name, byte[] wav, SoundCue cue, bool forLoop)
        {
            if (wav.Length < 48 || wav[0] != 'R' || wav[8] != 'W' || wav[36] != 'd' || BitConverter.ToInt16(wav, 22) != 1 || BitConverter.ToInt16(wav, 34) != 16)
            {
                Debug.LogWarning("Âm thanh không đúng định dạng WAV đơn âm 16 bit: " + name);
                return null;
            }
            int rate = BitConverter.ToInt32(wav, 24);
            int total = (wav.Length - 44) / 2;
            int first = Mathf.Clamp(Mathf.RoundToInt(cue.StartSeconds * rate), 0, total - 1);
            int count = total - first;
            if (cue.LengthSeconds > 0f)
            {
                count = Mathf.Min(count, Mathf.RoundToInt(cue.LengthSeconds * rate));
            }
            float[] data = new float[count];
            float peakBefore = 0f;
            for (int index = 0; index < count; index++)
            {
                float sample = BitConverter.ToInt16(wav, 44 + (first + index) * 2) / 32768f;
                data[index] = sample;
                peakBefore = Mathf.Max(peakBefore, Mathf.Abs(sample));
            }

            if (cue.LowPassHz > 0f)
            {
                float coefficient = 1f - Mathf.Exp(-2f * Mathf.PI * cue.LowPassHz / rate);
                for (int pass = 0; pass < 2; pass++)
                {
                    float state = 0f;
                    for (int index = 0; index < count; index++)
                    {
                        state = state + coefficient * (data[index] - state);
                        data[index] = state;
                    }
                }
                float peakAfter = 0f;
                for (int index = 0; index < count; index++)
                {
                    peakAfter = Mathf.Max(peakAfter, Mathf.Abs(data[index]));
                }
                if (peakAfter > 0.0001f)
                {
                    float restore = peakBefore / peakAfter;
                    for (int index = 0; index < count; index++)
                    {
                        data[index] = data[index] * restore;
                    }
                }
            }

            if (cue.Gain != 1f)
            {
                for (int index = 0; index < count; index++)
                {
                    data[index] = Mathf.Clamp(data[index] * cue.Gain, -0.98f, 0.98f);
                }
            }

            int edge = Mathf.Min(Mathf.RoundToInt(EdgeFadeSeconds * rate), count / 4);
            if (!forLoop)
            {
                for (int index = 0; index < edge; index++)
                {
                    data[count - 1 - index] = data[count - 1 - index] * (index / (float)edge);
                }
                if (cue.StartSeconds > 0f)
                {
                    for (int index = 0; index < edge; index++)
                    {
                        data[index] = data[index] * (index / (float)edge);
                    }
                }
            }

            if (forLoop)
            {
                int blend = Mathf.Min(Mathf.RoundToInt(0.08f * rate), count / 3);
                for (int index = 0; index < blend; index++)
                {
                    float t = index / (float)blend;
                    float fadeIn = Mathf.Sin(t * Mathf.PI * 0.5f);
                    float fadeOut = Mathf.Cos(t * Mathf.PI * 0.5f);
                    // Phần đầu pha thêm đuôi (đang nhỏ dần) để đuôi nối vào đầu mượt khi lặp.
                    data[index] = data[index] * fadeIn + data[count - blend + index] * fadeOut;
                }
                count = count - blend;
            }

            if (count != data.Length)
            {
                float[] trimmed = new float[count];
                Array.Copy(data, trimmed, count);
                data = trimmed;
            }
            AudioClip clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
