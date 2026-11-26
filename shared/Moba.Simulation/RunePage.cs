namespace Moba.Simulation
{
    /// <summary>
    /// Một trang ngọc: hệ chính, hệ phụ, 6 ngọc theo thứ tự (bốn ngọc của hệ chính ở hàng 1 đến 4, rồi hai ngọc của hệ phụ ở hai hàng
    /// khác nhau trong hàng 2 đến 4) và 3 mảnh ngọc bổ trợ (xem <see cref="RuneShards"/>). Mảng ngọc rỗng là chưa chọn ngọc nào;
    /// mảnh bằng 0 là chưa chọn mảnh ở hàng đó.
    /// </summary>
    public sealed class RunePage
    {
        public const int RuneCount = 6;

        public const int ShardCount = 3;

        public int PrimaryTree { get; set; }

        public int SecondaryTree { get; set; }

        public int[] Runes { get; set; } = new int[RuneCount];

        public int[] Shards { get; set; } = new int[ShardCount];
    }
}
