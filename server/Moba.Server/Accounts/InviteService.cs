using System.Security.Cryptography;
using Moba.Server.Data;
using Moba.Server.Data.Entities;

namespace Moba.Server.Accounts;

/// <summary>
/// Tạo mã mời. Chỉ chạy bằng dòng lệnh trên máy chủ (Program.cs, tham số --create-invites),
/// không mở thành API để người ngoài không tự sinh được mã.
/// </summary>
public sealed class InviteService(GameDbContext dbContext, TimeProvider time)
{
    // Bỏ các ký tự dễ nhầm 0/O, 1/I/L khi đọc mã cho bạn bè.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 10;

    public async Task<List<string>> CreateAsync(int count, CancellationToken ct)
    {
        List<string> codes = new List<string>();
        DateTimeOffset now = time.GetUtcNow();
        for (int index = 0; index < count; index++)
        {
            string code = GenerateCode();
            InviteCode invite = new InviteCode { Code = code, CreatedAt = now };
            dbContext.Set<InviteCode>().Add(invite);
            codes.Add(code);
        }
        await dbContext.SaveChangesAsync(ct);
        return codes;
    }

    private static string GenerateCode()
    {
        char[] characters = new char[CodeLength];
        for (int index = 0; index < CodeLength; index++)
        {
            characters[index] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }
        return new string(characters);
    }
}
