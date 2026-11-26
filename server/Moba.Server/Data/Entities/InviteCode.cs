namespace Moba.Server.Data.Entities;

/// <summary>
/// Mã mời dùng một lần để đăng ký. Dự án chỉ dùng nội bộ, nên không ai tự đăng ký được nếu không có mã.
/// </summary>
public class InviteCode
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string Code { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }

    public Guid? UsedByUserId { get; set; }

    public User? UsedByUser { get; set; }
}
