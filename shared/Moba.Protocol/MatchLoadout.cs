namespace Moba.Protocol
{
    /// <summary>
    /// Ngọc chủ đạo và hai hệ ngọc của một tướng trong trận. Server gửi kèm tin vào trận cho mọi người chơi để bảng điểm (giữ Tab) hiện ngọc của cả hai
    /// bên như bảng điểm của game gốc; trước trận ở phòng chờ ngọc đối thủ vẫn ẩn. Tướng chưa lưu trang ngọc thì cả ba giá trị bằng 0.
    /// </summary>
    public sealed class MatchLoadout
    {
        /// <summary>Mã đơn vị tướng.</summary>
        public int UnitId { get; set; }

        /// <summary>Mã hệ chính (ví dụ 8000 Chuẩn Xác).</summary>
        public int PrimaryTree { get; set; }

        /// <summary>Mã hệ phụ.</summary>
        public int SecondaryTree { get; set; }

        /// <summary>Mã ngọc chủ đạo (hàng đầu của hệ chính).</summary>
        public int Keystone { get; set; }

        public void Write(PacketWriter writer)
        {
            writer.WriteInt32(UnitId);
            writer.WriteInt32(PrimaryTree);
            writer.WriteInt32(SecondaryTree);
            writer.WriteInt32(Keystone);
        }

        public static MatchLoadout Read(PacketReader reader)
        {
            MatchLoadout loadout = new MatchLoadout();
            loadout.UnitId = reader.ReadInt32();
            loadout.PrimaryTree = reader.ReadInt32();
            loadout.SecondaryTree = reader.ReadInt32();
            loadout.Keystone = reader.ReadInt32();
            return loadout;
        }
    }
}
