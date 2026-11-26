namespace Moba.Simulation
{
    /// <summary>
    /// Một ngọc bổ trợ. Mã ngọc và mã hệ trùng với mã trong dữ liệu công khai của Riot (Data Dragon 16.22.1),
    /// tên theo bản tiếng Việt của game; mô tả do dự án viết lại ngắn gọn, giữ nguyên các con số.
    /// </summary>
    public sealed class RuneDefinition
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        /// <summary>Mã hệ (xem <see cref="RuneCatalog"/>).</summary>
        public int TreeId { get; set; }

        /// <summary>Hàng trong hệ: 1 là ngọc chủ đạo, 2 đến 4 là ngọc thường.</summary>
        public int Row { get; set; }

        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Ngọc đã có hiệu ứng trong trận. Ngọc cần tính năng chưa có (mắt rừng, đồng đội, đổi phép bổ trợ...) vẫn chọn được
        /// nhưng chưa có tác dụng, giao diện ghi rõ.
        /// </summary>
        public bool HasEffect { get; set; }
    }
}
