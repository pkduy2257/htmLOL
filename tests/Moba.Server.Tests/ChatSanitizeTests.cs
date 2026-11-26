using Moba.Server.Chat;
using Moba.Server.Errors;

namespace Moba.Server.Tests;

public sealed class ChatSanitizeTests
{
    [Fact]
    public void Sanitize_BoKyTuDieuKhienVaKhoangTrang()
    {
        string clean = ChatService.Sanitize("  Xin\u0007 chào\r\n  ");

        Assert.Equal("Xin chào", clean);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Sanitize_Rong_BiTuChoi(string text)
    {
        GameException error = Assert.Throws<GameException>(() => ChatService.Sanitize(text));

        Assert.Equal(ErrorCode.CHAT_INVALID, error.Code);
    }

    [Fact]
    public void Sanitize_Qua200KyTu_BiTuChoi()
    {
        GameException error = Assert.Throws<GameException>(() => ChatService.Sanitize(new string('a', 201)));

        Assert.Equal(ErrorCode.CHAT_INVALID, error.Code);
    }
}
