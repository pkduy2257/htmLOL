using System.ComponentModel.DataAnnotations;

namespace Moba.Server.Rooms;

public sealed class CreateRoomRequest
{
    /// <summary>Để trống thì server đặt "Phòng của &lt;tên&gt;".</summary>
    [MaxLength(64, ErrorMessage = "Tên phòng quá dài.")]
    public string? Name { get; set; }

    /// <summary>Phòng riêng tư không hiện trong danh sách, chỉ vào được bằng mã.</summary>
    public bool IsPrivate { get; set; }

    /// <summary>Chế độ chơi: "1V1", "BOT", hoặc "5V5". Mặc định "1V1".</summary>
    [MaxLength(16, ErrorMessage = "Tên chế độ quá dài.")]
    public string? Mode { get; set; }

    /// <summary>Mật khẩu phòng tùy chọn (tối đa 32 ký tự). Nếu đặt, phòng hiện khóa [KHÓA] trong danh sách.</summary>
    [MaxLength(32, ErrorMessage = "Mật khẩu phòng tối đa 32 ký tự.")]
    public string? Password { get; set; }

    /// <summary>Nếu bật ở chế độ BOT hoặc 5V5, tự thêm Bot AI ngay khi tạo phòng.</summary>
    public bool FillBots { get; set; }

    public bool FirstBlood { get; set; } = true;

    public bool CreepScore100 { get; set; } = true;

    public bool FirstTower { get; set; } = true;
}

public sealed class JoinRoomRequest
{
    [MaxLength(32, ErrorMessage = "Mật khẩu phòng tối đa 32 ký tự.")]
    public string? Password { get; set; }

    /// <summary>Phe mong muốn: "BLUE" hoặc "RED" (tùy chọn, mặc định tự cân bằng phe).</summary>
    [MaxLength(8)]
    public string? Team { get; set; }
}

public sealed class AddBotRequest
{
    /// <summary>Phe mục tiêu: "BLUE" hoặc "RED" (để trống = tự chọn phe ít người hơn).</summary>
    [MaxLength(8)]
    public string? Team { get; set; }

    /// <summary>Tướng của Bot: LEE_SIN, YASUO hoặc ZED (để trống = luân phiên tự động).</summary>
    [MaxLength(16)]
    public string? Champion { get; set; }

    /// <summary>True = tự động lấp đầy Bot AI vào tất cả các slot còn trống.</summary>
    public bool FillAll { get; set; }
}

public sealed class SwitchTeamRequest
{
    /// <summary>"BLUE" hoặc "RED" (để trống = đổi sang phe còn lại).</summary>
    [MaxLength(8)]
    public string? Team { get; set; }
}

public sealed class StartRoomRequest
{
    /// <summary>True = tự động bù Bot AI vào các slot trống (hoặc tối thiểu cân bằng 2 phe) trước khi đếm ngược vào trận.</summary>
    public bool FillBots { get; set; }
}

public sealed class PickChampionRequest
{
    /// <summary>LEE_SIN, YASUO hoặc ZED.</summary>
    [Required(ErrorMessage = "Cần chọn tướng.")]
    [MaxLength(16, ErrorMessage = "Tên tướng quá dài.")]
    public string Champion { get; set; } = string.Empty;
}

public sealed class SetRunesRequest
{
    /// <summary>Mã hệ chính: 8000 Chuẩn Xác, 8100 Áp Đảo, 8200 Pháp Thuật, 8300 Cảm Hứng, 8400 Kiên Định.</summary>
    public int PrimaryTree { get; set; }

    public int SecondaryTree { get; set; }

    /// <summary>Đúng 6 mã ngọc: bốn ngọc hệ chính (hàng 1 đến 4) rồi hai ngọc hệ phụ.</summary>
    [Required(ErrorMessage = "Cần chọn ngọc.")]
    [MaxLength(6, ErrorMessage = "Tối đa 6 ngọc.")]
    public int[] Runes { get; set; } = new int[0];

    /// <summary>Đúng 3 mã mảnh ngọc bổ trợ (hàng tấn công, linh hoạt, phòng thủ); 0 là chưa chọn mảnh ở hàng đó.</summary>
    [MaxLength(3, ErrorMessage = "Tối đa 3 mảnh ngọc.")]
    public int[] Shards { get; set; } = new int[3];
}

public sealed class SetSpellsRequest
{
    /// <summary>Phép ở ô D: FLASH, IGNITE hoặc HEAL.</summary>
    [Required(ErrorMessage = "Cần chọn phép bổ trợ cho ô D.")]
    [MaxLength(16, ErrorMessage = "Tên phép quá dài.")]
    public string SpellD { get; set; } = string.Empty;

    /// <summary>Phép ở ô F, phải khác ô D.</summary>
    [Required(ErrorMessage = "Cần chọn phép bổ trợ cho ô F.")]
    [MaxLength(16, ErrorMessage = "Tên phép quá dài.")]
    public string SpellF { get; set; } = string.Empty;
}

public sealed class SetReadyRequest
{
    public bool Ready { get; set; }
}

public sealed class CreateSoloRoomRequest
{
    /// <summary>Solo game mode: BOT (1v1 AI) or PRACTICE (Practice Tool sandbox).</summary>
    [Required(ErrorMessage = "Cần chọn chế độ chơi.")]
    [MaxLength(16)]
    public string Mode { get; set; } = "BOT";

    /// <summary>Optional bot champion (LEE_SIN, YASUO, ZED); defaults to YASUO.</summary>
    [MaxLength(16)]
    public string? BotChampion { get; set; }
}
