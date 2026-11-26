namespace Moba.Simulation
{
    /// <summary>
    /// Loại sát thương: vật lý giảm theo giáp, phép giảm theo kháng phép, chuẩn không bị giảm.
    /// </summary>
    public enum DamageType : byte
    {
        Physical = 1,
        Magic = 2,
        True = 3
    }
}
