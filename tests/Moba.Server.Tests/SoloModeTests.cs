using System.Linq;
using Moba.Protocol;
using Moba.Server.Rooms;
using Moba.Server.Tests.Support;
using Moba.Simulation;

namespace Moba.Server.Tests;

/// <summary>
/// End-to-end server tests for 1v1 Bot AI and Practice Tool solo rooms.
/// </summary>
[Collection(ServerCollection.Name)]
public sealed class SoloModeTests(TestServerFactory factory)
{
    [Fact]
    public async Task SoloBotMatch_StartsImmediatelyAfterReady_Spawns14MidStructuresAndBotAI()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("soloBot");
        await using SocketClient socket = await SocketClient.ConnectAsync(factory, player);

        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(player.Client, "/api/v1/rooms/solo",
            new { mode = "BOT", botChampion = "YASUO" });
        Assert.Equal("FULL", room.State);
        Assert.Equal(2, room.Players.Count);

        string basePath = "/api/v1/rooms/" + room.Code;
        await ApiClient.PostAsync<RoomDetailResponse>(player.Client, basePath + "/pick", new { champion = "LEE_SIN" });
        await ApiClient.PostAsync<RoomDetailResponse>(player.Client, basePath + "/ready", new { ready = true });

        MatchStartedMessage started = MatchStartedMessage.ReadBody(await socket.WaitForAsync(MessageType.MatchStarted));
        Assert.True(started.IsBotMatch);
        Assert.False(started.IsPracticeMode);

        MatchSnapshotMessage snapshot = MatchSnapshotMessage.ReadBody(await socket.WaitForAsync(MessageType.MatchSnapshot));
        int structureCount = snapshot.Units.Count(u =>
            u.Kind == (byte)UnitKind.Tower || u.Kind == (byte)UnitKind.Inhibitor || u.Kind == (byte)UnitKind.Nexus);
        Assert.Equal(14, structureCount);
        Assert.Equal(2, snapshot.Units.Count(u => u.Kind == (byte)UnitKind.Champion));

        await player.Client.PostAsync(basePath + "/leave", null);
    }

    [Fact]
    public async Task SoloPracticeTool_StartsWithDummy_AndAppliesPracticeCommands()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("soloPrac");
        await using SocketClient socket = await SocketClient.ConnectAsync(factory, player);

        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(player.Client, "/api/v1/rooms/solo",
            new { mode = "PRACTICE" });
        string basePath = "/api/v1/rooms/" + room.Code;
        await ApiClient.PostAsync<RoomDetailResponse>(player.Client, basePath + "/pick", new { champion = "ZED" });
        await ApiClient.PostAsync<RoomDetailResponse>(player.Client, basePath + "/ready", new { ready = true });

        MatchStartedMessage started = MatchStartedMessage.ReadBody(await socket.WaitForAsync(MessageType.MatchStarted));
        Assert.True(started.IsPracticeMode);

        MatchSnapshotMessage first = MatchSnapshotMessage.ReadBody(await socket.WaitForAsync(MessageType.MatchSnapshot));
        Assert.Contains(first.Units, u => u.Kind == (byte)UnitKind.Dummy);

        await socket.SendAsync(new CommandMessage { Kind = (byte)CommandKind.PracticeAddGold }.ToBytes());
        await socket.SendAsync(new CommandMessage { Kind = (byte)CommandKind.PracticeLevelUp }.ToBytes());

        ChampionStatsSnapshot? updated = null;
        for (int attempt = 0; attempt < 40 && updated == null; attempt++)
        {
            MatchSnapshotMessage snap = MatchSnapshotMessage.ReadBody(await socket.WaitForAsync(MessageType.MatchSnapshot));
            ChampionStatsSnapshot? mine = snap.Champions.FirstOrDefault(c => c.UnitId == started.MyUnitId);
            if (mine != null && mine.Gold >= 1500 && mine.Level >= 2)
            {
                updated = mine;
            }
        }
        Assert.NotNull(updated);

        await player.Client.PostAsync(basePath + "/leave", null);
    }
}
