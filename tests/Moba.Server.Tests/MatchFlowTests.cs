using Moba.Protocol;
using Moba.Server.History;
using Moba.Server.Rooms;
using Moba.Server.Tests.Support;
using Moba.Simulation;

namespace Moba.Server.Tests;

/// <summary>
/// Luồng trận đấu thật qua REST và WebSocket: hai người sẵn sàng, trận mở sau đếm ngược,
/// lệnh đi được áp dụng, rời phòng giữa trận là đầu hàng.
/// </summary>
[Collection(ServerCollection.Name)]
public sealed class MatchFlowTests(TestServerFactory factory)
{
    [Fact]
    public async Task HaiNguoiSanSang_TranMo_LenhDiDuocApDung_RoiPhongLaDauHang()
    {
        TestPlayer host = await factory.RegisterPlayerAsync("matchA");
        TestPlayer guest = await factory.RegisterPlayerAsync("matchB");
        await using SocketClient hostSocket = await SocketClient.ConnectAsync(factory, host);
        await using SocketClient guestSocket = await SocketClient.ConnectAsync(factory, guest);

        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms",
            new { isPrivate = true, firstBlood = true, creepScore100 = false, firstTower = false });
        string basePath = "/api/v1/rooms/" + room.Code;
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, basePath + "/join", null);
        await ApiClient.PostAsync<RoomDetailResponse>(host.Client, basePath + "/pick", new { champion = "LEE_SIN" });
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, basePath + "/pick", new { champion = "LEE_SIN" });
        await ApiClient.PostAsync<RoomDetailResponse>(host.Client, basePath + "/ready", new { ready = true });
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, basePath + "/ready", new { ready = true });

        // Đếm ngược 3 giây rồi trận mở; chủ phòng là phe Xanh.
        MatchStartedMessage hostStart = MatchStartedMessage.ReadBody(await hostSocket.WaitForAsync(MessageType.MatchStarted));
        MatchStartedMessage guestStart = MatchStartedMessage.ReadBody(await guestSocket.WaitForAsync(MessageType.MatchStarted));
        Assert.Equal((byte)Team.Blue, hostStart.MyTeam);
        Assert.Equal((byte)Team.Red, guestStart.MyTeam);
        Assert.True(hostStart.FirstBloodWins);
        Assert.False(hostStart.FirstTowerWins);

        // Tin vào trận mang bộ ngọc của cả hai tướng (chưa lưu trang ngọc thì bằng 0) để bảng điểm hiện cả hai bên.
        Assert.Equal(2, hostStart.Loadouts.Count);
        Assert.Contains(hostStart.Loadouts, loadout => loadout.UnitId == hostStart.MyUnitId);
        Assert.Contains(hostStart.Loadouts, loadout => loadout.UnitId == guestStart.MyUnitId);

        UnitSnapshot before = FindUnit(MatchSnapshotMessage.ReadBody(await hostSocket.WaitForAsync(MessageType.MatchSnapshot)), hostStart.MyUnitId);
        CommandMessage move = new CommandMessage { Kind = (byte)CommandKind.Move, X = 3000f, Y = 0f };
        await hostSocket.SendAsync(move.ToBytes());

        UnitSnapshot? moved = null;
        for (int attempt = 0; attempt < 60 && moved == null; attempt++)
        {
            UnitSnapshot current = FindUnit(MatchSnapshotMessage.ReadBody(await hostSocket.WaitForAsync(MessageType.MatchSnapshot)), hostStart.MyUnitId);
            if (current.X > before.X + 50f)
            {
                moved = current;
            }
        }
        Assert.NotNull(moved);
        Assert.Equal((byte)UnitState.Moving, moved.State);

        HttpResponseMessage left = await guest.Client.PostAsync(basePath + "/leave", null);
        Assert.True(left.IsSuccessStatusCode);
        MatchEndedMessage ended = MatchEndedMessage.ReadBody(await hostSocket.WaitForAsync(MessageType.MatchEnded));
        Assert.Equal((byte)Team.Blue, ended.WinnerTeam);
        Assert.Equal((byte)MatchEndReason.Surrender, ended.Reason);

        // Lịch sử được lưu chạy nền: chờ tối đa 5 giây cho tới khi hồ sơ có trận vừa đấu.
        ProfileResponse? profile = null;
        for (int attempt = 0; attempt < 25; attempt++)
        {
            profile = await ApiClient.GetAsync<ProfileResponse>(host.Client, "/api/v1/profile/me");
            if (profile.RecentMatches.Count > 0)
            {
                break;
            }
            await Task.Delay(200);
        }
        Assert.NotNull(profile);
        Assert.Equal(1, profile.Wins);
        Assert.Equal(0, profile.Losses);
        MatchSummaryResponse summary = Assert.Single(profile.RecentMatches);
        Assert.True(summary.Won);
        Assert.Equal("SURRENDER", summary.EndReason);
        Assert.Equal("LEE_SIN", summary.Champion);
        Assert.Equal(guest.UserName, summary.Opponent);
    }

    private static UnitSnapshot FindUnit(MatchSnapshotMessage snapshot, int unitId)
    {
        foreach (UnitSnapshot unit in snapshot.Units)
        {
            if (unit.Id == unitId)
            {
                return unit;
            }
        }
        throw new InvalidOperationException("Không thấy đơn vị " + unitId + " trong gói trạng thái.");
    }
}
