namespace Moba.Client.Audio
{
    /// <summary>Kênh âm lượng mà người chơi chỉnh được: hiệu ứng (kỹ năng, phép bổ trợ, đòn đánh, giao diện) và thoại của tướng.</summary>
    public enum SoundBus
    {
        Effects = 0,
        Voice = 1
    }

    /// <summary>
    /// Một lần phát âm thanh: đoạn nào trong Resources/Audio, thuộc kênh nào, to bao nhiêu, cao độ (1 là gốc, thấp hơn thì trầm hơn),
    /// cắt từ giây nào và dài bao lâu (0 là tới hết đoạn), lọc thông thấp để âm ấm hơn (0 là không lọc), nhân thêm độ to khi nạp (cho đoạn quá nhỏ)
    /// và độ dài tối đa (0 là phát hết; quá độ dài thì nhỏ dần rồi tắt).
    /// </summary>
    public sealed class SoundCue
    {
        public string Clip { get; set; } = string.Empty;

        public SoundBus Bus { get; set; } = SoundBus.Effects;

        public float Volume { get; set; } = 1f;

        public float Pitch { get; set; } = 1f;

        public float StartSeconds { get; set; }

        public float LengthSeconds { get; set; }

        public float LowPassHz { get; set; }

        public float Gain { get; set; } = 1f;

        public float MaxSeconds { get; set; }
    }
}
