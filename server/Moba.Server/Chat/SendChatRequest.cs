using System.ComponentModel.DataAnnotations;

namespace Moba.Server.Chat;

public sealed class SendChatRequest
{
    [Required(ErrorMessage = "Cần nhập nội dung tin nhắn.")]
    [MaxLength(400, ErrorMessage = "Tin nhắn quá dài.")]
    public string Text { get; set; } = string.Empty;
}
