using Moba.Simulation;

namespace Moba.Server.Rooms;

public static class RoomMappings
{
    public static string ToApiString(this RoomState state)
    {
        if (state == RoomState.Waiting)
        {
            return "WAITING";
        }
        if (state == RoomState.Full)
        {
            return "FULL";
        }
        if (state == RoomState.Countdown)
        {
            return "COUNTDOWN";
        }
        return "IN_GAME";
    }

    public static string ToApiString(this Team team)
    {
        return team == Team.Red ? "RED" : "BLUE";
    }

    public static RoomSummaryResponse ToSummary(this Room room)
    {
        string hostName = string.Empty;
        RoomPlayer? host = room.FindPlayer(room.HostUserId);
        if (host != null)
        {
            hostName = host.UserName;
        }

        return new RoomSummaryResponse
        {
            Code = room.Code,
            Name = room.Name,
            HostName = hostName,
            Mode = room.Mode,
            HasPassword = room.HasPassword,
            PlayerCount = room.Players.Count,
            Capacity = room.Capacity,
            CreatedAt = room.CreatedAt
        };
    }

    public static RoomDetailResponse ToDetail(this Room room, Guid? viewerUserId = null)
    {
        List<RoomPlayerResponse> players = new List<RoomPlayerResponse>();
        foreach (RoomPlayer player in room.Players)
        {
            players.Add(new RoomPlayerResponse
            {
                UserId = player.UserId,
                UserName = player.UserName,
                Champion = ChampionCatalog.ToApiName(player.Champion),
                SpellD = SummonerKit.ToApiName(player.SpellD),
                SpellF = SummonerKit.ToApiName(player.SpellF),
                Team = player.Team.ToApiString(),
                IsBot = player.IsBot,
                IsReady = player.IsReady
            });
        }

        bool isHostViewer = viewerUserId.HasValue && viewerUserId.Value == room.HostUserId;
        return new RoomDetailResponse
        {
            Code = room.Code,
            Name = room.Name,
            Mode = room.Mode,
            Capacity = room.Capacity,
            IsPrivate = room.IsPrivate,
            HasPassword = room.HasPassword,
            InvitePassword = isHostViewer ? (room.InvitePassword ?? string.Empty) : string.Empty,
            State = room.State.ToApiString(),
            HostUserId = room.HostUserId,
            WinConditions = room.WinConditions.Copy(),
            CountdownEndsAt = room.CountdownEndsAt,
            Players = players
        };
    }
}
