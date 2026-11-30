using System;
using System.Collections.Generic;

namespace Moba.Client.Net
{
    // Lớp dữ liệu khớp JSON của server. JsonUtility chỉ đọc field public có đúng tên khóa JSON,
    // nên tên field ở đây viết camelCase theo JSON thay vì PascalCase.

    [Serializable]
    public sealed class AuthResult
    {
        public string userId;
        public string userName;
        public string accessToken;
        public string expiresAt;
    }

    [Serializable]
    public sealed class RealtimeTicket
    {
        public string ticket;
        public string expiresAt;
    }

    [Serializable]
    public sealed class WinConditionsData
    {
        public bool firstBlood = true;
        public bool creepScore100 = true;
        public bool firstTower = true;
    }

    [Serializable]
    public sealed class RoomSummary
    {
        public string code;
        public string name;
        public string hostName;
        public string mode;
        public bool hasPassword;
        public int playerCount;
        public int capacity;
        public string createdAt;
    }

    [Serializable]
    public sealed class RoomPlayerData
    {
        public string userId;
        public string userName;
        public string champion;
        public string spellD;
        public string spellF;
        public string team;
        public bool isBot;
        public bool isReady;
    }

    [Serializable]
    public sealed class RoomDetail
    {
        public string code;
        public string name;
        public string mode;
        public int capacity;
        public bool isPrivate;
        public bool hasPassword;
        public string invitePassword;
        public string state;
        public string hostUserId;
        public WinConditionsData winConditions;
        public string countdownEndsAt;
        public List<RoomPlayerData> players = new List<RoomPlayerData>();
    }

    [Serializable]
    public sealed class ChatEntry
    {
        public string channel;
        public string senderName;
        public string text;
        public string sentAt;
    }

    [Serializable]
    public sealed class MatchSummaryData
    {
        public string matchId;
        public string endedAt;
        public int durationSeconds;
        public bool won;
        public string endReason;
        public string champion;
        public string opponent;
        public int kills;
        public int deaths;
        public int creepScore;
        public int level;
    }

    [Serializable]
    public sealed class ProfileData
    {
        public string userName;
        public int wins;
        public int losses;
        public List<MatchSummaryData> recentMatches = new List<MatchSummaryData>();
    }

    [Serializable]
    public sealed class ProblemBody
    {
        public string title;
        public string code;
    }

    // JsonUtility không đọc được mảng ở gốc JSON, nên bọc mảng vào một khóa "items" trước khi đọc.

    [Serializable]
    public sealed class RoomSummaryList
    {
        public List<RoomSummary> items = new List<RoomSummary>();
    }

    [Serializable]
    public sealed class ChatEntryList
    {
        public List<ChatEntry> items = new List<ChatEntry>();
    }

    [Serializable]
    public sealed class RegisterBody
    {
        public string userName;
        public string password;
        public string inviteCode;
    }

    [Serializable]
    public sealed class LoginBody
    {
        public string userName;
        public string password;
    }

    [Serializable]
    public sealed class CreateRoomBody
    {
        public string name;
        public bool isPrivate;
        public string mode = "1V1";
        public string password;
        public bool fillBots;
        public bool firstBlood = true;
        public bool creepScore100 = true;
        public bool firstTower = true;
    }

    [Serializable]
    public sealed class JoinRoomBody
    {
        public string password;
        public string team;
    }

    [Serializable]
    public sealed class AddBotBody
    {
        public string team;
        public string champion;
        public bool fillAll;
    }

    [Serializable]
    public sealed class SwitchTeamBody
    {
        public string team;
    }

    [Serializable]
    public sealed class StartRoomBody
    {
        public bool fillBots;
    }

    [Serializable]
    public sealed class PickBody
    {
        public string champion;
    }

    [Serializable]
    public sealed class RunesBody
    {
        public int primaryTree;
        public int secondaryTree;
        public int[] runes;
        public int[] shards;
    }

    [Serializable]
    public sealed class SpellsBody
    {
        public string spellD;
        public string spellF;
    }

    [Serializable]
    public sealed class ReadyBody
    {
        public bool ready;
    }

    [Serializable]
    public sealed class ChatBody
    {
        public string text;
    }

    [Serializable]
    public sealed class CreateSoloRoomBody
    {
        public string mode;
        public string botChampion;
    }
}
