using Moba.Server.Accounts;
using Moba.Server.Errors;
using Moba.Server.Rooms;
using Moba.Server.Tests.Support;
using Moba.Simulation;

namespace Moba.Server.Tests;

public sealed class CustomRoomsAndModesTests
{
    private readonly RecordingNotifier notifier = new RecordingNotifier();
    private readonly ManualTimeProvider time = new ManualTimeProvider();
    private readonly RoomService service;
    private readonly CurrentPlayer alice = new CurrentPlayer { UserId = Guid.NewGuid(), UserName = "alice_host" };
    private readonly CurrentPlayer bob = new CurrentPlayer { UserId = Guid.NewGuid(), UserName = "bob_guest" };
    private readonly CurrentPlayer carol = new CurrentPlayer { UserId = Guid.NewGuid(), UserName = "carol_mid" };

    public CustomRoomsAndModesTests()
    {
        service = new RoomService(notifier, time);
    }

    [Fact]
    public void PasswordRoom_VisibleInBrowserAsLocked_RejectsWrongPassword_AcceptsCorrectPassword()
    {
        RoomDetailResponse created = service.Create(alice, "Solo Kèo Thơm", false, new WinConditions(), "1V1", "MatKhau123");

        Assert.True(created.HasPassword);
        Assert.Equal("MatKhau123", created.InvitePassword);
        Assert.Equal("1V1", created.Mode);
        Assert.Equal(2, created.Capacity);

        List<RoomSummaryResponse> open = service.ListOpenPublicRooms("Kèo Thơm", "1V1");
        Assert.Single(open);
        Assert.True(open[0].HasPassword);
        Assert.Equal("1V1", open[0].Mode);
        Assert.Equal(1, open[0].PlayerCount);
        Assert.Equal(2, open[0].Capacity);

        // Missing or wrong password must be rejected with 403 ROOM_INVALID_PASSWORD
        GameException emptyErr = Assert.Throws<GameException>(() => service.Join(bob, created.Code));
        Assert.Equal(ErrorCode.ROOM_INVALID_PASSWORD, emptyErr.Code);

        GameException wrongErr = Assert.Throws<GameException>(() => service.Join(bob, created.Code, "SaiMatKhau"));
        Assert.Equal(ErrorCode.ROOM_INVALID_PASSWORD, wrongErr.Code);

        // Correct password joins Red team and hides host invitePassword from non-host
        RoomDetailResponse joined = service.Join(bob, created.Code, "MatKhau123");
        Assert.Equal("FULL", joined.State);
        Assert.Equal(2, joined.Players.Count);
        Assert.Equal("BLUE", joined.Players[0].Team);
        Assert.Equal("RED", joined.Players[1].Team);
        Assert.Equal(string.Empty, joined.InvitePassword);
    }

    [Fact]
    public void Custom5v5Room_Supports10Slots_TeamSwitch_FillBots_AndFlexibleHostStart()
    {
        RoomDetailResponse created = service.Create(alice, "5v5 Giao Hữu", false, new WinConditions(), "5V5", "5555");
        Assert.Equal("5V5", created.Mode);
        Assert.Equal(10, created.Capacity);
        Assert.Equal("WAITING", created.State);

        // Bob joins and is balanced onto RED, Carol joins onto BLUE
        RoomDetailResponse afterBob = service.Join(bob, created.Code, "5555");
        Assert.Equal("WAITING", afterBob.State);
        Assert.Equal("RED", afterBob.Players.Single(p => p.UserId == bob.UserId).Team);

        RoomDetailResponse afterCarol = service.Join(carol, created.Code, "5555");
        Assert.Equal("BLUE", afterCarol.Players.Single(p => p.UserId == carol.UserId).Team);

        // Carol switches from BLUE to RED
        RoomDetailResponse afterSwitch = service.SwitchTeam(carol, created.Code, "RED");
        Assert.Equal("RED", afterSwitch.Players.Single(p => p.UserId == carol.UserId).Team);

        // Non-host cannot add bots or force-start
        GameException nonHostBot = Assert.Throws<GameException>(() => service.AddBot(bob, created.Code, null, "YASUO", false));
        Assert.Equal(ErrorCode.ROOM_HOST_ONLY, nonHostBot.Code);

        // Host starts flexibly with fillBots=true even when only 3 humans are present
        service.Pick(alice, created.Code, "YASUO");
        RoomDetailResponse started = service.HostStartMatch(alice, created.Code, fillBots: true);
        Assert.Equal("COUNTDOWN", started.State);
        Assert.Equal(10, started.Players.Count);
        Assert.Equal(5, started.Players.Count(p => p.Team == "BLUE"));
        Assert.Equal(5, started.Players.Count(p => p.Team == "RED"));
        Assert.Equal(7, started.Players.Count(p => p.IsBot));

        time.Advance(RoomService.CountdownDuration);
        List<MatchStartRequest> starts = service.Tick();
        Assert.Single(starts);
        Assert.True(starts[0].IsBotMatch);
        Assert.Equal(10, starts[0].Players.Count);
        Assert.Equal(5, starts[0].Players.Count(p => p.Team == Team.Blue));
        Assert.Equal(5, starts[0].Players.Count(p => p.Team == Team.Red));
    }

    [Fact]
    public void CustomBotMode_And_5v5Simulation_StepCleanlyWith10Champions()
    {
        RoomDetailResponse botRoom = service.Create(alice, "Đánh Máy", false, new WinConditions(), "BOT", null, fillBots: true);
        Assert.Equal("BOT", botRoom.Mode);
        Assert.Equal(2, botRoom.Players.Count);
        Assert.Single(botRoom.Players, p => p.IsBot);

        // Verify 5v5 simulation with 10 champions (2 teams x 5 bots) runs 180 ticks without error
        MatchSimulation sim = new MatchSimulation(new MatchRules { SpawnBaseStructures = true, EnableAdvancedEconomy = true });
        List<BotController> bots = new List<BotController>();
        ChampionId[] champs = new ChampionId[] { ChampionId.Yasuo, ChampionId.LeeSin, ChampionId.Zed, ChampionId.Yasuo, ChampionId.Zed };
        for (int i = 0; i < 5; i++)
        {
            bots.Add(new BotController(sim.AddChampion(Team.Blue, champs[i]).Id));
            bots.Add(new BotController(sim.AddChampion(Team.Red, champs[i]).Id));
        }

        for (int t = 0; t < 180; t++)
        {
            for (int b = 0; b < bots.Count; b++)
            {
                bots[b].Think(sim);
            }
            sim.Step();
        }

        Assert.Equal(10, sim.Units.Count(u => u.Kind == UnitKind.Champion));
    }
}
