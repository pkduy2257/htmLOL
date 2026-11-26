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
            PlayerCount = room.Players.Count,
            Capacity = Room.Capacity,
            CreatedAt = room.CreatedAt
        };
    }

    public static RoomDetailResponse ToDetail(this Room room)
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
                IsReady = player.IsReady
            });
        }

        return new RoomDetailResponse
        {
            Code = room.Code,
            Name = room.Name,
            IsPrivate = room.IsPrivate,
            State = room.State.ToApiString(),
            HostUserId = room.HostUserId,
            WinConditions = room.WinConditions.Copy(),
            CountdownEndsAt = room.CountdownEndsAt,
            Players = players
        };
    }
}
