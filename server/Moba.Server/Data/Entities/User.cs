namespace Moba.Server.Data.Entities;

/// <summary>
/// Tài khoản người chơi. Tên đăng nhập cũng là tên hiển thị trong game.
/// </summary>
public class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string UserName { get; set; } = string.Empty;

    /// <summary>
    /// Tên viết hoa để kiểm tra trùng không phân biệt hoa thường.
    /// </summary>
    public string NormalizedUserName { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
