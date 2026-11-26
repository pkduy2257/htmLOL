namespace Moba.Simulation
{
    /// <summary>
    /// Loại lính: cận chiến, đánh xa, xe pháo (cứ 3 đợt có một xe pháo).
    /// </summary>
    public enum MinionType : byte
    {
        None = 0,
        Melee = 1,
        Caster = 2,
        Cannon = 3,
        Super = 4
    }
}
