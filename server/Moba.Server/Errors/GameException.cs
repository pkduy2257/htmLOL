namespace Moba.Server.Errors;

/// <summary>
/// Lỗi nghiệp vụ có mã trạng thái HTTP và mã lỗi cho client. Thông báo phải đọc được với người chơi
/// và không chứa dữ liệu nhạy cảm.
/// </summary>
public sealed class GameException(int statusCode, ErrorCode code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public ErrorCode Code { get; } = code;
}
