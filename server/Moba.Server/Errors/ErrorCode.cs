namespace Moba.Server.Errors;

/// <summary>
/// Mã lỗi trả về client trong trường "code" của ProblemDetails. Client so sánh theo chuỗi,
/// nên chỉ thêm mã mới ở cuối, không đổi tên mã cũ.
/// </summary>
public enum ErrorCode
{
    VALIDATION_FAILED,
    AUTH_INVALID_CREDENTIALS,
    AUTH_USERNAME_TAKEN,
    AUTH_INVITE_INVALID,
    AUTH_TICKET_INVALID,
    ROOM_NOT_FOUND,
    ROOM_FULL,
    ROOM_IN_GAME,
    ROOM_ALREADY_IN_ROOM,
    ROOM_NOT_MEMBER,
    ROOM_CHAMPION_LOCKED,
    ROOM_JOIN_RATE_LIMITED,
    CHAT_RATE_LIMITED,
    CHAT_INVALID,
    ROOM_INVALID_PASSWORD,
    ROOM_HOST_ONLY,
    AUTH_TOO_MANY_ATTEMPTS
}
