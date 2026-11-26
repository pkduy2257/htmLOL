using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Đổi thời gian thực trôi qua thành số nhịp mô phỏng cần chạy.
    /// Luật chơi luôn tiến theo bước thời gian cố định, nên server và client cho cùng kết quả
    /// dù khung hình hay vòng lặp chạy nhanh chậm khác nhau.
    /// </summary>
    public sealed class TickClock
    {
        // Sai số dấu phẩy động khi cộng dồn nhiều lần 1/30 giây; không có nó, 1 giây có thể chỉ ra 29 nhịp.
        private const double Epsilon = 1e-9;

        private readonly double tickSeconds;
        private readonly int maxTicksPerAdvance;
        private double accumulatedSeconds;
        private long currentTick;

        public TickClock(int ticksPerSecond, int maxTicksPerAdvance)
        {
            if (ticksPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), "Số nhịp mỗi giây phải lớn hơn 0.");
            }
            if (maxTicksPerAdvance <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxTicksPerAdvance), "Số nhịp chạy bù phải lớn hơn 0.");
            }

            this.tickSeconds = 1.0 / ticksPerSecond;
            this.maxTicksPerAdvance = maxTicksPerAdvance;
        }

        /// <summary>
        /// Số nhịp đã chạy kể từ lúc tạo đồng hồ.
        /// </summary>
        public long CurrentTick
        {
            get { return currentTick; }
        }

        /// <summary>
        /// Độ dài một nhịp tính bằng giây.
        /// </summary>
        public double TickSeconds
        {
            get { return tickSeconds; }
        }

        /// <summary>
        /// Cộng thêm thời gian vừa trôi qua và trả về số nhịp phải chạy ngay.
        /// Nếu phần dồn lại vượt quá số nhịp cho phép chạy bù thì bỏ phần còn thừa.
        /// </summary>
        public int Advance(double elapsedSeconds)
        {
            if (elapsedSeconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), "Thời gian trôi qua không được âm.");
            }

            accumulatedSeconds += elapsedSeconds;

            int ticks = 0;
            while (accumulatedSeconds + Epsilon >= tickSeconds && ticks < maxTicksPerAdvance)
            {
                accumulatedSeconds -= tickSeconds;
                ticks++;
            }

            if (accumulatedSeconds + Epsilon >= tickSeconds)
            {
                accumulatedSeconds = 0;
            }
            if (accumulatedSeconds < 0)
            {
                accumulatedSeconds = 0;
            }

            currentTick += ticks;
            return ticks;
        }
    }
}
