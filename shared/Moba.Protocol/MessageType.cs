namespace Moba.Protocol
{
    /// <summary>
    /// Loại gói tin, là byte đầu tiên của mỗi gói. Chỉ thêm giá trị mới, không đổi số của giá trị cũ,
    /// vì client bản cũ và server bản mới phải còn hiểu nhau trong lúc cập nhật.
    /// Lệnh của người chơi ngoài trận (tạo phòng, chat...) đi qua REST để dùng chung cách báo lỗi;
    /// WebSocket chỉ dùng để server đẩy tin xuống và cho lệnh trong trận.
    /// </summary>
    public enum MessageType : byte
    {
        Ping = 1,
        Pong = 2,

        /// <summary>Server phát một tin chat tới những người đang ở kênh đó.</summary>
        ChatMessage = 3,

        /// <summary>Danh sách phòng công khai vừa đổi; client tải lại danh sách qua REST.</summary>
        RoomListChanged = 4,

        /// <summary>Phòng người chơi đang ở vừa đổi; client tải lại chi tiết phòng qua REST.</summary>
        RoomChanged = 5,

        /// <summary>Tài khoản vừa đăng nhập ở nơi khác; kết nối này sắp bị đóng.</summary>
        SessionReplaced = 6,

        /// <summary>Server báo người chơi đang trong một trận: mã đơn vị của mình, phe, luật thắng.</summary>
        MatchStarted = 7,

        /// <summary>Trạng thái mọi đơn vị và sự kiện của một nhịp, server gửi mỗi nhịp.</summary>
        MatchSnapshot = 8,

        /// <summary>Trận kết thúc: phe thắng và lý do.</summary>
        MatchEnded = 9,

        /// <summary>Client gửi lệnh cho tướng của mình: đi, đánh, dừng, về nhà.</summary>
        Command = 10,

        /// <summary>Delta nhị phân nén 60 Hz so với BaseTick (lượng tử hóa int16 + Fog Culling) [STEP-06B].</summary>
        MatchDeltaSnapshot = 11
    }
}
