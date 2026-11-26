using System.Security.Cryptography;

namespace Moba.Server.Rooms;

/// <summary>
/// Sinh mã phòng 6 ký tự từ 31 ký tự dễ đọc (bỏ 0/O, 1/I/L), khoảng 887 triệu tổ hợp.
/// Dùng bộ sinh số ngẫu nhiên mật mã để không đoán được mã phòng riêng tư.
/// </summary>
public static class RoomCodeGenerator
{
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    public const int Length = 6;

    public static string Generate()
    {
        char[] characters = new char[Length];
        for (int index = 0; index < Length; index++)
        {
            characters[index] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }
        return new string(characters);
    }

    /// <summary>
    /// Chuẩn hóa mã người chơi gõ: bỏ khoảng trắng, đổi sang chữ hoa.
    /// </summary>
    public static string Normalize(string code)
    {
        return code.Trim().ToUpperInvariant();
    }
}
