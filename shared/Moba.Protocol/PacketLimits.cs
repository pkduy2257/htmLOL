namespace Moba.Protocol
{
    /// <summary>
    /// Giới hạn kích thước dùng chung cho client và server, để hai bên cùng từ chối gói tin bất thường.
    /// </summary>
    public static class PacketLimits
    {
        /// <summary>
        /// Một gói tin không được vượt quá số byte này; server đóng kết nối nếu nhận gói lớn hơn.
        /// </summary>
        public const int MaxMessageBytes = 4096;

        /// <summary>
        /// Một chuỗi trong gói tin không được vượt quá số byte UTF-8 này.
        /// </summary>
        public const int MaxStringBytes = 1024;

        /// <summary>
        /// Độ dài tối đa của một tin chat, tính theo ký tự.
        /// </summary>
        public const int MaxChatCharacters = 200;
    }
}
