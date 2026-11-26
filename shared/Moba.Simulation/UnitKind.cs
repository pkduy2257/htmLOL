namespace Moba.Simulation
{
    /// <summary>
    /// Loại đơn vị trên bản đồ.
    /// </summary>
    public enum UnitKind : byte
    {
        Champion = 1,
        Minion = 2,
        Tower = 3,

        /// <summary>Mắt: không đánh, chịu 3 đòn thì vỡ, làm điểm đến cho kỹ năng lướt tới đồng minh.</summary>
        Ward = 4,

        /// <summary>Phân thân của Zed (W và R): không bị chọn làm mục tiêu, tồn tại một lúc rồi tan, chủ nhân đổi chỗ được.</summary>
        Shadow = 5,

        /// <summary>Tường Gió của Yasuo: một đoạn thẳng chặn đạn của kẻ địch trong vài giây. Facing là hướng tung chiêu, Radius là nửa bề rộng.</summary>
        WindWall = 6,

        /// <summary>Mid lane Inhibitor structure; destroying it spawns Super Minions and it respawns after 5 minutes.</summary>
        Inhibitor = 7,

        /// <summary>Team Nexus structure; destroying it immediately wins the match.</summary>
        Nexus = 8,

        /// <summary>Practice Tool target dummy with high health and auto-regeneration.</summary>
        Dummy = 9
    }
}
