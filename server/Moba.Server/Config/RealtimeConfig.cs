namespace Moba.Server.Config;

/// <summary>
/// Cấu hình middleware WebSocket. Dùng chung danh sách origin với CORS, vì trình duyệt không áp CORS
/// cho WebSocket; server phải tự chặn trang lạ mở kết nối bằng phiên của người chơi.
/// </summary>
public static class RealtimeConfig
{
    private static readonly TimeSpan KeepAliveInterval = TimeSpan.FromSeconds(15);

    public static WebSocketOptions CreateWebSocketOptions(IConfiguration configuration)
    {
        WebSocketOptions options = new WebSocketOptions();
        options.KeepAliveInterval = KeepAliveInterval;

        // Danh sách rỗng nghĩa là nhận mọi origin; chỉ chấp nhận như vậy khi chạy trên máy dev.
        string[] origins = CorsConfig.ReadAllowedOrigins(configuration);
        foreach (string origin in origins)
        {
            options.AllowedOrigins.Add(origin);
        }

        return options;
    }
}
