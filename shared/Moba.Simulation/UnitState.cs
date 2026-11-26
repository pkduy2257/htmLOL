namespace Moba.Simulation
{
    /// <summary>
    /// Trạng thái hiện tại của một đơn vị, gửi xuống client để chọn hoạt ảnh.
    /// </summary>
    public enum UnitState : byte
    {
        Idle = 0,
        Moving = 1,
        Attacking = 2,
        Recalling = 3,
        Dead = 4
    }
}
