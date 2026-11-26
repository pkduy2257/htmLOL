using System.ComponentModel.DataAnnotations;

namespace Moba.Server.Rooms;

public sealed class CreateRoomRequest
{
    /// <summary>Để trống thì server đặt "Phòng của &lt;tên&gt;".</summary>
    [MaxLength(64, ErrorMessage = "Tên phòng quá dài.")]
    public string? Name { get; set; }

    /// <summary>Phòng riêng tư không hiện trong danh sách, chỉ vào được bằng mã.</summary>
    public bool IsPrivate { get; set; }

    public bool FirstBlood { get; set; } = true;

    public bool CreepScore100 { get; set; } = true;

    public bool FirstTower { get; set; } = true;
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
