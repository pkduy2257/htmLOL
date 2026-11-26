using System.ComponentModel.DataAnnotations;

namespace Moba.Server.Accounts;

public sealed class RegisterRequest
{
    [Required(ErrorMessage = "Cần nhập tên đăng nhập.")]
    [MaxLength(20, ErrorMessage = "Tên tối đa 20 ký tự.")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Cần nhập mật khẩu.")]
    [MaxLength(128, ErrorMessage = "Mật khẩu tối đa 128 ký tự.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Cần nhập mã mời.")]
    [MaxLength(16, ErrorMessage = "Mã mời tối đa 16 ký tự.")]
    public string InviteCode { get; set; } = string.Empty;
}
