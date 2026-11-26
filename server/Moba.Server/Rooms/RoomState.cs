namespace Moba.Server.Rooms;

/// <summary>
/// Vòng đời phòng: chờ người thứ hai, đủ người để chọn tướng, đếm ngược khi cả hai sẵn sàng, rồi vào trận.
/// </summary>
public enum RoomState
{
    Waiting,
    Full,
    Countdown,
    InGame
}
