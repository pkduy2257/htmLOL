namespace Moba.Simulation
{
    /// <summary>
    /// Mã tướng. Số được lưu trong lịch sử trận và gửi qua mạng, nên chỉ thêm mới, không đổi số cũ.
    /// </summary>
    public enum ChampionId : byte
    {
        None = 0,
        LeeSin = 1,
        Yasuo = 2,
        Zed = 3,
        Shen = 4,
        Akali = 5,
        Kennen = 6
    }
}
