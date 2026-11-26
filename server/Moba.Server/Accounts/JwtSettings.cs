namespace Moba.Server.Accounts;

/// <summary>
/// Cấu hình token đăng nhập, đọc từ mục Jwt trong appsettings. Khóa ký không để trong appsettings.json;
/// máy dev đặt trong appsettings.Development.json, máy thật đặt bằng biến môi trường.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public string SigningKey { get; set; } = string.Empty;

    /// <summary>
    /// Thời hạn token. Để dài cỡ một buổi chơi, vì game không có luồng làm mới token.
    /// </summary>
    public int AccessTokenMinutes { get; set; } = 720;
}
