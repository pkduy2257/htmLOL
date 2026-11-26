namespace Moba.Simulation
{
    /// <summary>
    /// Phép bổ trợ người chơi chọn ở phòng chờ cho hai ô D và F của tướng (hai ô phải khác nhau). Mặc định là Tốc Biến ở D và Thiêu Đốt ở F.
    /// Giá trị gửi qua mạng dưới dạng một byte.
    /// </summary>
    public enum SummonerSpell : byte
    {
        None = 0,
        Flash = 1,
        Ignite = 2,
        Heal = 3
    }
}
