namespace Moba.Server.Rooms;

/// <summary>
/// Điều kiện thắng của trận 1v1 do chủ phòng chọn. Phải bật ít nhất một điều kiện.
/// </summary>
public sealed class WinConditions
{
    public bool FirstBlood { get; set; } = true;

    public bool CreepScore100 { get; set; } = true;

    public bool FirstTower { get; set; } = true;

    public bool HasAny()
    {
        if (FirstBlood || CreepScore100 || FirstTower)
        {
            return true;
        }
        return false;
    }

    public WinConditions Copy()
    {
        return new WinConditions
        {
            FirstBlood = FirstBlood,
            CreepScore100 = CreepScore100,
            FirstTower = FirstTower
        };
    }
}
