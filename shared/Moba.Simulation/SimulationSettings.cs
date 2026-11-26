namespace Moba.Simulation
{
    /// <summary>
    /// Thông số nhịp mô phỏng chung cho server và client.
    /// </summary>
    public static class SimulationSettings
    {
        /// <summary>
        /// Số nhịp luật chơi mỗi giây (60 Hz = 16.667 ms/tick [STEP-06B]). Server tính trận đấu theo nhịp này và gửi Delta snapshot.
        /// </summary>
        public const int TicksPerSecond = 60;

        /// <summary>
        /// Số nhịp tối đa được chạy bù trong một lần (~133 ms ở 60 Hz). Máy bị khựng lâu hơn thì bỏ phần dư,
        /// tránh chạy dồn hàng trăm nhịp làm khựng tiếp.
        /// </summary>
        public const int MaxTicksPerAdvance = 8;

        /// <summary>Server-side Input Buffer window (120 ms = ~7 ticks at 60 Hz) so early combo keys fire seamlessly.</summary>
        public const float InputBufferSeconds = 0.12f;
    }
}
