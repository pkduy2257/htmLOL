namespace Moba.Server.Accounts;

/// <summary>
/// Lệnh dòng lệnh tạo mã mời: chạy server với "--create-invites N", in N mã ra màn hình rồi thoát.
/// </summary>
public static class InviteCommand
{
    public const string ArgumentName = "--create-invites";
    public const int MaxCount = 100;

    /// <summary>
    /// Đọc số mã cần tạo; trả 0 khi không có tham số (chạy server bình thường).
    /// </summary>
    public static int ReadCount(string[] args)
    {
        for (int index = 0; index < args.Length; index++)
        {
            if (args[index] != ArgumentName)
            {
                continue;
            }

            int count;
            if (index + 1 < args.Length && int.TryParse(args[index + 1], out count) && count > 0 && count <= MaxCount)
            {
                return count;
            }
            throw new ArgumentException(ArgumentName + " cần một số từ 1 đến " + MaxCount + ".");
        }
        return 0;
    }

    public static async Task RunAsync(IServiceProvider services, int count)
    {
        using IServiceScope scope = services.CreateScope();
        InviteService inviteService = scope.ServiceProvider.GetRequiredService<InviteService>();
        List<string> codes = await inviteService.CreateAsync(count, CancellationToken.None);
        foreach (string code in codes)
        {
            Console.WriteLine(code);
        }
    }
}
