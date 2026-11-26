namespace Moba.Simulation
{
    /// <summary>
    /// Lý do kết thúc trận. Số được lưu trong lịch sử trận, nên chỉ thêm mới, không đổi số cũ.
    /// </summary>
    public enum MatchEndReason : byte
    {
        None = 0,
        FirstBlood = 1,
        CreepScore100 = 2,
        FirstTower = 3,
        Surrender = 4,
        Disconnect = 5,
        NexusDestroyed = 6
    }
}
