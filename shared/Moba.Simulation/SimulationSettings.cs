namespace Moba.Simulation
{
    /// <summary>
    /// Thông số nhịp mô phỏng chung cho server và client.
    /// </summary>
    public static class SimulationSettings
    {
        /// <summary>
        /// Số nhịp luật chơi mỗi giây. Server tính trận đấu theo nhịp này và gửi trạng thái cho client.
        /// </summary>
        public const int TicksPerSecond = 30;

        /// <summary>
        /// Số nhịp tối đa được chạy bù trong một lần. Máy bị khựng lâu hơn thì bỏ phần dư,
        /// tránh chạy dồn hàng trăm nhịp làm khựng tiếp.
        /// </summary>
        public const int MaxTicksPerAdvance = 5;
    }
}
