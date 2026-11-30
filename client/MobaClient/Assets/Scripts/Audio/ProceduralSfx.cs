using System;
using UnityEngine;

namespace Moba.Client.Audio
{
    /// <summary>
    /// Âm thanh tổng hợp bằng mã cho các lớp bổ sung của kỹ năng (sáo tiêu, thép katana, bóng tối trầm, chấn động mặt đất, sóng âm...).
    /// Mỗi đoạn dưới 1,3 giây, đơn âm 24 kHz, tạo bằng AudioClip.Create nên đã nạp xong ngay (không dính cảnh báo độ dài chưa nạp của clip Ogg trên WebGL).
    /// Hạt giống nhiễu cố định nên mỗi lần sinh ra đúng cùng một đoạn.
    /// </summary>
    public static class ProceduralSfx
    {
        public const string Prefix = "proc_";
        private const int Rate = 24000;

        public static bool IsProcedural(string clipName)
        {
            return !string.IsNullOrEmpty(clipName) && clipName.StartsWith(Prefix, StringComparison.Ordinal);
        }

        public static AudioClip Generate(string name)
        {
            float[] data = null;
            if (name == "proc_yasuo_flute") data = Flute();
            else if (name == "proc_yasuo_wind_hum") data = WindHum();
            else if (name == "proc_yasuo_storm") data = Rumble(1.0f, 64f, 34f, 5.0f, 380f);
            else if (name == "proc_yasuo_steel") data = Steel(0.34f, new float[] { 2800f, 4100f, 6300f }, 15f);
            else if (name == "proc_zed_blade") data = Steel(0.30f, new float[] { 3300f, 5100f, 7400f }, 19f);
            else if (name == "proc_zed_dark_thud") data = Rumble(0.55f, 120f, 38f, 7.5f, 520f);
            else if (name == "proc_zed_resonance") data = Bell(0.6f, 520f);
            else if (name == "proc_leesin_quake") data = Rumble(0.9f, 72f, 30f, 4.4f, 260f);
            else if (name == "proc_leesin_chi") data = Chi();
            else if (name == "proc_leesin_sonic") data = Sonic();
            if (data == null)
            {
                return null;
            }
            Normalize(data, 0.8f);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float[] Make(float seconds)
        {
            return new float[Mathf.RoundToInt(seconds * Rate)];
        }

        private static float Noise(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            return ((state >> 8) & 0xFFFF) / 32768f - 1f;
        }

        /// <summary>Lọc thông thấp một cực; alpha càng nhỏ thì càng trầm.</summary>
        private static float Alpha(float cutoffHz)
        {
            float rc = 1f / (2f * Mathf.PI * cutoffHz);
            float dt = 1f / Rate;
            return dt / (rc + dt);
        }

        private static void Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            for (int i = 0; i < data.Length; i++)
            {
                max = Mathf.Max(max, Mathf.Abs(data[i]));
            }
            float scale = peak / max;
            int edge = Mathf.Min(Mathf.RoundToInt(0.01f * Rate), data.Length / 4);
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= scale;
            }
            for (int i = 0; i < edge; i++)
            {
                data[data.Length - 1 - i] *= i / (float)edge;
                data[i] *= i / (float)edge;
            }
        }

        /// <summary>Sáo tiêu ngũ cung ngắn (Re - Sol - Mi) trên nền gió rít nhẹ; dùng khi Yasuo đủ hai cộng dồn Q3.</summary>
        private static float[] Flute()
        {
            float seconds = 1.3f;
            float[] data = Make(seconds);
            float[] freq = new float[] { 587.3f, 784.0f, 659.3f };
            float[] start = new float[] { 0.00f, 0.42f, 0.86f };
            float[] length = new float[] { 0.48f, 0.48f, 0.44f };
            uint seed = 7u;
            float low = 0f;
            float alpha = Alpha(1100f);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float tone = 0f;
                for (int n = 0; n < freq.Length; n++)
                {
                    float local = t - start[n];
                    if (local < 0f || local > length[n])
                    {
                        continue;
                    }
                    float attack = Mathf.Clamp01(local / 0.07f);
                    float release = Mathf.Clamp01((length[n] - local) / 0.16f);
                    float env = attack * release;
                    float vib = 1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 5.2f * local) * Mathf.Clamp01(local / 0.15f);
                    float phase = 2f * Mathf.PI * freq[n] * vib * local;
                    float breath = Noise(ref seed) * 0.05f;
                    tone += env * (Mathf.Sin(phase) + 0.18f * Mathf.Sin(2f * phase) + 0.06f * Mathf.Sin(3f * phase) + breath);
                }
                low += alpha * (Noise(ref seed) - low);
                float swell = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / seconds));
                data[i] = tone * 0.5f + low * 0.9f * swell;
            }
            return data;
        }

        /// <summary>Gió ù dày dựng Tường Gió: nhiễu lọc hai tầng, phồng lên rồi xẹp, cộng tiếng ù trầm.</summary>
        private static float[] WindHum()
        {
            float seconds = 0.9f;
            float[] data = Make(seconds);
            uint seed = 21u;
            float a = 0f;
            float b = 0f;
            float alpha = Alpha(700f);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                a += alpha * (Noise(ref seed) - a);
                b += alpha * (a - b);
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / seconds));
                data[i] = b * 2.4f * env + 0.12f * env * Mathf.Sin(2f * Mathf.PI * 108f * t);
            }
            return data;
        }

        /// <summary>Tiếng trầm rền: sóng sin trượt từ cao xuống thấp, nhiễu lọc trầm, cùng tắt dần theo hàm mũ.</summary>
        private static float[] Rumble(float seconds, float freqStart, float freqEnd, float decay, float noiseCutoff)
        {
            float[] data = Make(seconds);
            uint seed = 33u;
            float low = 0f;
            float alpha = Alpha(noiseCutoff);
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float k = t / seconds;
                float freq = Mathf.Lerp(freqStart, freqEnd, 1f - Mathf.Exp(-3f * k));
                phase += 2f * Mathf.PI * freq / Rate;
                float env = Mathf.Exp(-decay * t) * Mathf.Clamp01(t / 0.012f);
                low += alpha * (Noise(ref seed) - low);
                data[i] = env * (Mathf.Sin(phase) * 0.9f + low * 1.6f);
            }
            return data;
        }

        /// <summary>Lưỡi thép khô gọn: một nhát nhiễu cao tần rất ngắn cộng vài hài vang kim loại tắt nhanh.</summary>
        private static float[] Steel(float seconds, float[] partials, float partialDecay)
        {
            float[] data = Make(seconds);
            uint seed = 5u;
            float prev = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise(ref seed);
                float high = n - prev;
                prev = n;
                float ring = 0f;
                for (int p = 0; p < partials.Length; p++)
                {
                    ring += Mathf.Sin(2f * Mathf.PI * partials[p] * t) * (0.5f / (p + 1));
                }
                data[i] = high * Mathf.Exp(-t * 55f) * 0.9f + ring * Mathf.Exp(-t * partialDecay);
            }
            return data;
        }

        /// <summary>Âm cộng hưởng đanh thép như chuông kim loại: hài không nguyên, tắt dần, mở đầu bằng một tiếng tách.</summary>
        private static float[] Bell(float seconds, float baseFreq)
        {
            float[] data = Make(seconds);
            float[] ratio = new float[] { 1f, 2.76f, 5.4f, 8.93f };
            uint seed = 11u;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float sum = 0f;
                for (int p = 0; p < ratio.Length; p++)
                {
                    sum += Mathf.Sin(2f * Mathf.PI * baseFreq * ratio[p] * t) * Mathf.Exp(-t * (5f + 4f * p)) / (p + 1);
                }
                data[i] = sum + Noise(ref seed) * Mathf.Exp(-t * 90f) * 0.5f;
            }
            return data;
        }

        /// <summary>Tiếng hơi khí công gọn: nhiễu dải giữa vút lên rồi tắt, kèm một nốt trượt xuống.</summary>
        private static float[] Chi()
        {
            float seconds = 0.28f;
            float[] data = Make(seconds);
            uint seed = 41u;
            float a = 0f;
            float alpha = Alpha(2200f);
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                a += alpha * (Noise(ref seed) - a);
                float env = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 11f);
                phase += 2f * Mathf.PI * Mathf.Lerp(480f, 260f, t / seconds) / Rate;
                data[i] = env * (a * 2.0f + Mathf.Sin(phase) * 0.25f);
            }
            return data;
        }

        /// <summary>Sóng âm vang nhẹ: hai sin quãng năm có rung chậm, tắt dần êm.</summary>
        private static float[] Sonic()
        {
            float seconds = 0.6f;
            float[] data = Make(seconds);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float vib = 1f + 0.01f * Mathf.Sin(2f * Mathf.PI * 6f * t);
                float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 5f);
                data[i] = env * (Mathf.Sin(2f * Mathf.PI * 740f * vib * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1110f * vib * t));
            }
            return data;
        }
    }
}
