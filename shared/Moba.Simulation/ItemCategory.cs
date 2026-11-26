namespace Moba.Simulation
{
    /// <summary>
    /// Nhóm của trang bị trong cửa hàng, dùng để lọc danh sách. Thứ tự giá trị chỉ để hiển thị, không gửi qua mạng.
    /// </summary>
    public enum ItemCategory
    {
        /// <summary>Đồ dùng một lần như bình máu.</summary>
        Consumable = 0,

        /// <summary>Đồ khởi đầu cho đường đi, mua ở đầu trận.</summary>
        Starter = 1,

        /// <summary>Linh kiện cơ bản, không ghép từ món nào.</summary>
        Basic = 2,

        /// <summary>Món trung cấp, ghép từ linh kiện cơ bản.</summary>
        Epic = 3,

        /// <summary>Giày, mỗi tướng chỉ giữ một đôi.</summary>
        Boots = 4,

        /// <summary>Món hoàn chỉnh, ghép từ món trung cấp.</summary>
        Legendary = 5
    }
}
