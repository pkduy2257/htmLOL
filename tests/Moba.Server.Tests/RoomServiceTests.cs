using Moba.Server.Accounts;
using Moba.Server.Errors;
using Moba.Server.Rooms;
using Moba.Server.Tests.Support;
using Moba.Simulation;

namespace Moba.Server.Tests;

public sealed class RoomServiceTests
{
    private readonly RecordingNotifier notifier = new RecordingNotifier();
    private readonly ManualTimeProvider time = new ManualTimeProvider();
    private readonly RoomService service;
    private readonly CurrentPlayer alice = new CurrentPlayer { UserId = Guid.NewGuid(), UserName = "alice" };
    private readonly CurrentPlayer bob = new CurrentPlayer { UserId = Guid.NewGuid(), UserName = "bob" };
    private readonly CurrentPlayer carol = new CurrentPlayer { UserId = Guid.NewGuid(), UserName = "carol" };

    public RoomServiceTests()
    {
        service = new RoomService(notifier, time);
    }

    [Fact]
    public void Create_PhongCongKhai_HienTrongDanhSachVaBaoSanh()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        List<RoomSummaryResponse> open = service.ListOpenPublicRooms();

        Assert.Single(open);
        Assert.Equal(room.Code, open[0].Code);
        Assert.Equal("Phòng của alice", open[0].Name);
        Assert.Equal(1, notifier.RoomListChangedCount);
    }

    [Fact]
    public void Create_PhongRiengTu_KhongHienTrongDanhSach()
    {
        service.Create(alice, "Bí mật", true, new WinConditions());

        Assert.Empty(service.ListOpenPublicRooms());
        Assert.Equal(0, notifier.RoomListChangedCount);
    }

    [Fact]
    public void Create_MaPhong6KyTuTuBangChuDeDoc()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        Assert.Equal(RoomCodeGenerator.Length, room.Code.Length);
        foreach (char character in room.Code)
        {
            Assert.Contains(character, RoomCodeGenerator.Alphabet);
        }
    }

    [Fact]
    public void Create_KhongBatDieuKienThangNao_BiTuChoi()
    {
        WinConditions none = new WinConditions { FirstBlood = false, CreepScore100 = false, FirstTower = false };

        GameException error = Assert.Throws<GameException>(() => service.Create(alice, null, false, none));

        Assert.Equal(ErrorCode.VALIDATION_FAILED, error.Code);
    }

    [Fact]
    public void Create_DangOPhongKhac_BiTuChoi()
    {
        service.Create(alice, null, false, new WinConditions());

        GameException error = Assert.Throws<GameException>(() => service.Create(alice, null, false, new WinConditions()));

        Assert.Equal(ErrorCode.ROOM_ALREADY_IN_ROOM, error.Code);
    }

    [Fact]
    public void Join_MaVietThuong_VaoDuocVaPhongRoiKhoiDanhSach()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        RoomDetailResponse joined = service.Join(bob, " " + room.Code.ToLowerInvariant() + " ");

        Assert.Equal("FULL", joined.State);
        Assert.Equal(2, joined.Players.Count);
        Assert.Empty(service.ListOpenPublicRooms());
    }

    [Fact]
    public void Join_PhongDay_NguoiThuBaBiTuChoi()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());
        service.Join(bob, room.Code);

        GameException error = Assert.Throws<GameException>(() => service.Join(carol, room.Code));

        Assert.Equal(ErrorCode.ROOM_FULL, error.Code);
    }

    [Fact]
    public void Join_SaiMa10LanTrongMotPhut_BiChan_HetPhutThiMo()
    {
        for (int attempt = 0; attempt < RoomService.MaxFailedJoinsPerWindow; attempt++)
        {
            Assert.Throws<GameException>(() => service.Join(bob, "ZZZZZZ"));
        }

        GameException blocked = Assert.Throws<GameException>(() => service.Join(bob, "ZZZZZZ"));
        Assert.Equal(ErrorCode.ROOM_JOIN_RATE_LIMITED, blocked.Code);

        time.Advance(RoomService.FailedJoinWindow);
        GameException afterWindow = Assert.Throws<GameException>(() => service.Join(bob, "ZZZZZZ"));
        Assert.Equal(ErrorCode.ROOM_NOT_FOUND, afterWindow.Code);
    }

    [Theory]
    [InlineData("SHEN")]
    [InlineData("AKALI")]
    [InlineData("KENNEN")]
    public void Pick_TuongChuaMo_BiTuChoi(string champion)
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        GameException error = Assert.Throws<GameException>(() => service.Pick(alice, room.Code, champion));

        Assert.Equal(ErrorCode.ROOM_CHAMPION_LOCKED, error.Code);
    }

    [Theory]
    [InlineData("LEE_SIN")]
    [InlineData("YASUO")]
    [InlineData("ZED")]
    public void Pick_TuongDaMo_ChonDuoc(string champion)
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        RoomDetailResponse after = service.Pick(alice, room.Code, champion);

        Assert.Equal(champion, after.Players[0].Champion);
    }

    [Fact]
    public void SetRunes_TrangHopLe_LuuVaBoSanSang()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());
        service.Join(bob, room.Code);
        service.Pick(alice, room.Code, "LEE_SIN");
        service.SetReady(alice, room.Code, true);
        RunePage page = RuneCatalog.DefaultPage(RuneCatalog.Domination);

        RoomDetailResponse after = service.SetRunes(alice, room.Code, page.PrimaryTree, page.SecondaryTree, page.Runes, page.Shards);

        Assert.False(after.Players[0].IsReady);
    }

    [Fact]
    public void SetRunes_TrangSaiLuat_BiTuChoi()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());
        RunePage page = RuneCatalog.DefaultPage(RuneCatalog.Domination);
        page.Runes[0] = 1;

        GameException error = Assert.Throws<GameException>(() => service.SetRunes(alice, room.Code, page.PrimaryTree, page.SecondaryTree, page.Runes, page.Shards));

        Assert.Equal(ErrorCode.VALIDATION_FAILED, error.Code);
    }

    [Fact]
    public void SetSpells_MacDinhLaTocBienODVaThieuDotOF()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        Assert.Equal("FLASH", room.Players[0].SpellD);
        Assert.Equal("IGNITE", room.Players[0].SpellF);
    }

    [Fact]
    public void SetSpells_CapHopLe_LuuVaBoSanSang()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());
        service.Join(bob, room.Code);
        service.Pick(alice, room.Code, "LEE_SIN");
        service.SetReady(alice, room.Code, true);

        RoomDetailResponse after = service.SetSpells(alice, room.Code, "HEAL", "FLASH");

        Assert.False(after.Players[0].IsReady);
        Assert.Equal("HEAL", after.Players[0].SpellD);
        Assert.Equal("FLASH", after.Players[0].SpellF);
    }

    [Fact]
    public void SetSpells_GiuNguyenCap_KhongBoSanSang()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());
        service.Join(bob, room.Code);
        service.Pick(alice, room.Code, "LEE_SIN");
        service.SetReady(alice, room.Code, true);

        RoomDetailResponse after = service.SetSpells(alice, room.Code, "FLASH", "IGNITE");

        Assert.True(after.Players[0].IsReady);
    }

    [Theory]
    [InlineData("FLASH", "FLASH")]
    [InlineData("HEAL", "HEAL")]
    public void SetSpells_HaiOTrungNhau_BiTuChoi(string spellD, string spellF)
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        GameException error = Assert.Throws<GameException>(() => service.SetSpells(alice, room.Code, spellD, spellF));

        Assert.Equal(ErrorCode.VALIDATION_FAILED, error.Code);
    }

    [Theory]
    [InlineData("SMITE", "FLASH")]
    [InlineData("FLASH", "")]
    public void SetSpells_PhepLa_BiTuChoi(string spellD, string spellF)
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        GameException error = Assert.Throws<GameException>(() => service.SetSpells(alice, room.Code, spellD, spellF));

        Assert.Equal(ErrorCode.VALIDATION_FAILED, error.Code);
    }

    [Fact]
    public void SetSpells_DangDemNguoc_BiTuChoi()
    {
        string code = CreateFullRoomWithLeeSin();
        service.SetReady(alice, code, true);
        service.SetReady(bob, code, true);

        GameException error = Assert.Throws<GameException>(() => service.SetSpells(alice, code, "HEAL", "FLASH"));

        Assert.Equal(ErrorCode.ROOM_IN_GAME, error.Code);
    }

    [Fact]
    public void Ready_ChuaChonTuong_BiTuChoi()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        GameException error = Assert.Throws<GameException>(() => service.SetReady(alice, room.Code, true));

        Assert.Equal(ErrorCode.VALIDATION_FAILED, error.Code);
    }

    [Fact]
    public void Ready_CaHaiSanSang_DemNguoc3Giay_HetGioThiVaoTran()
    {
        string code = CreateFullRoomWithLeeSin();

        service.SetReady(alice, code, true);
        RoomDetailResponse counting = service.SetReady(bob, code, true);
        Assert.Equal("COUNTDOWN", counting.State);
        Assert.NotNull(counting.CountdownEndsAt);

        time.Advance(TimeSpan.FromSeconds(2));
        service.Tick();
        Assert.Equal("COUNTDOWN", service.GetForMember(alice, code).State);

        time.Advance(TimeSpan.FromSeconds(1));
        service.Tick();
        Assert.Equal("IN_GAME", service.GetForMember(alice, code).State);
    }

    [Fact]
    public void Ready_BoSanSangKhiDangDem_HuyDemNguoc()
    {
        string code = CreateFullRoomWithLeeSin();
        service.SetReady(alice, code, true);
        service.SetReady(bob, code, true);

        RoomDetailResponse cancelled = service.SetReady(bob, code, false);

        Assert.Equal("FULL", cancelled.State);
        Assert.Null(cancelled.CountdownEndsAt);
    }

    [Fact]
    public void Pick_DoiTuongKhiDangDem_BiTuChoi()
    {
        string code = CreateFullRoomWithLeeSin();
        service.SetReady(alice, code, true);
        service.SetReady(bob, code, true);

        GameException error = Assert.Throws<GameException>(() => service.Pick(alice, code, "LEE_SIN"));

        Assert.Equal(ErrorCode.ROOM_IN_GAME, error.Code);
    }

    [Fact]
    public void Leave_ChuPhongRoi_NguoiConLaiThanhChuVaPhongMoLai()
    {
        string code = CreateFullRoomWithLeeSin();
        service.SetReady(bob, code, true);

        service.Leave(alice, code);
        RoomDetailResponse room = service.GetForMember(bob, code);

        Assert.Equal(bob.UserId, room.HostUserId);
        Assert.Equal("WAITING", room.State);
        Assert.False(room.Players[0].IsReady);
        Assert.Single(service.ListOpenPublicRooms());
        Assert.Null(service.FindMyRoom(alice));
    }

    [Fact]
    public void Leave_NguoiCuoiCungRoi_PhongDong()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());

        service.Leave(alice, room.Code);

        GameException error = Assert.Throws<GameException>(() => service.Join(bob, room.Code));
        Assert.Equal(ErrorCode.ROOM_NOT_FOUND, error.Code);
    }

    [Fact]
    public void HandleDisconnect_ChuaVaoTran_RoiPhong()
    {
        string code = CreateFullRoomWithLeeSin();

        service.HandleDisconnect(bob.UserId);

        Assert.Null(service.FindMyRoom(bob));
        Assert.Single(service.GetForMember(alice, code).Players);
    }

    [Fact]
    public void HandleDisconnect_DangTrongTran_GiuNguyenPhong()
    {
        string code = CreateFullRoomWithLeeSin();
        service.SetReady(alice, code, true);
        service.SetReady(bob, code, true);
        time.Advance(RoomService.CountdownDuration);
        service.Tick();

        service.HandleDisconnect(bob.UserId);

        Assert.Equal(2, service.GetForMember(alice, code).Players.Count);
    }

    [Fact]
    public void Tick_PhongChoBoKhongQua10Phut_BiDong()
    {
        service.Create(alice, null, false, new WinConditions());

        time.Advance(RoomService.WaitingRoomIdleLimit.Add(TimeSpan.FromSeconds(1)));
        service.Tick();

        Assert.Empty(service.ListOpenPublicRooms());
        Assert.Null(service.FindMyRoom(alice));
    }

    [Fact]
    public void GetForMember_NguoiNgoai_BiTuChoi()
    {
        RoomDetailResponse room = service.Create(alice, null, true, new WinConditions());

        GameException error = Assert.Throws<GameException>(() => service.GetForMember(carol, room.Code));

        Assert.Equal(ErrorCode.ROOM_NOT_MEMBER, error.Code);
    }

    private string CreateFullRoomWithLeeSin()
    {
        RoomDetailResponse room = service.Create(alice, null, false, new WinConditions());
        service.Join(bob, room.Code);
        service.Pick(alice, room.Code, "LEE_SIN");
        service.Pick(bob, room.Code, "LEE_SIN");
        return room.Code;
    }
}
