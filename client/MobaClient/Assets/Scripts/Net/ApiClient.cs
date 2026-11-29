using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Moba.Client.Net
{
    /// <summary>
    /// Gọi REST của server bằng UnityWebRequest (chạy được trong bản web). Có token thì tự gắn header Authorization.
    /// Lỗi trả về dạng <see cref="ApiException"/> với thông báo lấy từ ProblemDetails của server.
    /// </summary>
    public sealed class ApiClient
    {
        private readonly string baseUrl;

        public ApiClient(string baseUrl)
        {
            this.baseUrl = baseUrl.TrimEnd('/');
        }

        public string AccessToken { get; set; }

        public Task<AuthResult> RegisterAsync(string userName, string password, string inviteCode)
        {
            RegisterBody body = new RegisterBody();
            body.userName = userName;
            body.password = password;
            body.inviteCode = inviteCode;
            return SendAsync<AuthResult>("POST", "/api/v1/auth/register", JsonUtility.ToJson(body));
        }

        public Task<AuthResult> LoginAsync(string userName, string password)
        {
            LoginBody body = new LoginBody();
            body.userName = userName;
            body.password = password;
            return SendAsync<AuthResult>("POST", "/api/v1/auth/login", JsonUtility.ToJson(body));
        }

        public Task<RealtimeTicket> IssueRealtimeTicketAsync()
        {
            return SendAsync<RealtimeTicket>("POST", "/api/v1/auth/realtime-ticket", null);
        }

        public async Task<List<RoomSummary>> ListRoomsAsync(string search = null, string mode = null)
        {
            string query = string.Empty;
            if (!string.IsNullOrWhiteSpace(search))
            {
                query += "?search=" + UnityWebRequest.EscapeURL(search.Trim());
            }
            if (!string.IsNullOrWhiteSpace(mode) && mode != "ALL")
            {
                query += (query.Length == 0 ? "?" : "&") + "mode=" + UnityWebRequest.EscapeURL(mode.Trim());
            }
            string json = await SendRawAsync("GET", "/api/v1/rooms" + query, null);
            RoomSummaryList list = JsonUtility.FromJson<RoomSummaryList>(WrapArray(json));
            return list.items;
        }

        /// <summary>
        /// Phòng đang ở, hoặc null khi server trả 204 (không ở phòng nào).
        /// </summary>
        public async Task<RoomDetail> GetMyRoomAsync()
        {
            string json = await SendRawAsync("GET", "/api/v1/rooms/mine", null);
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }
            return JsonUtility.FromJson<RoomDetail>(json);
        }

        public Task<RoomDetail> CreateRoomAsync(CreateRoomBody body)
        {
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms", JsonUtility.ToJson(body));
        }

        public Task<RoomDetail> CreateSoloRoomAsync(string mode, string botChampion)
        {
            CreateSoloRoomBody body = new CreateSoloRoomBody();
            body.mode = mode;
            body.botChampion = botChampion;
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/solo", JsonUtility.ToJson(body));
        }

        public Task<RoomDetail> GetRoomAsync(string code)
        {
            return SendAsync<RoomDetail>("GET", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code), null);
        }

        public Task<RoomDetail> JoinRoomAsync(string code, string password = null, string team = null)
        {
            string json = null;
            if (!string.IsNullOrEmpty(password) || !string.IsNullOrEmpty(team))
            {
                JoinRoomBody body = new JoinRoomBody();
                body.password = password ?? string.Empty;
                body.team = team ?? string.Empty;
                json = JsonUtility.ToJson(body);
            }
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code.Trim()) + "/join", json);
        }

        public Task<RoomDetail> AddBotAsync(string code, string team, string champion, bool fillAll)
        {
            AddBotBody body = new AddBotBody();
            body.team = team ?? string.Empty;
            body.champion = champion ?? string.Empty;
            body.fillAll = fillAll;
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code) + "/bots", JsonUtility.ToJson(body));
        }

        public Task<RoomDetail> SwitchTeamAsync(string code, string team = null)
        {
            SwitchTeamBody body = new SwitchTeamBody();
            body.team = team ?? string.Empty;
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code) + "/team", JsonUtility.ToJson(body));
        }

        public Task<RoomDetail> StartRoomAsync(string code, bool fillBots)
        {
            StartRoomBody body = new StartRoomBody();
            body.fillBots = fillBots;
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code) + "/start", JsonUtility.ToJson(body));
        }

        public async Task LeaveRoomAsync(string code)
        {
            await SendRawAsync("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code) + "/leave", null);
        }

        public Task<RoomDetail> PickAsync(string code, string champion)
        {
            PickBody body = new PickBody();
            body.champion = champion;
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code) + "/pick", JsonUtility.ToJson(body));
        }

        public Task<RoomDetail> SetRunesAsync(string code, int primaryTree, int secondaryTree, int[] runes, int[] shards)
        {
            RunesBody body = new RunesBody();
            body.primaryTree = primaryTree;
            body.secondaryTree = secondaryTree;
            body.runes = runes;
            body.shards = shards;
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code) + "/runes", JsonUtility.ToJson(body));
        }

        public Task<RoomDetail> SetSpellsAsync(string code, string spellD, string spellF)
        {
            SpellsBody body = new SpellsBody();
            body.spellD = spellD;
            body.spellF = spellF;
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code) + "/spells", JsonUtility.ToJson(body));
        }

        public Task<RoomDetail> SetReadyAsync(string code, bool ready)
        {
            ReadyBody body = new ReadyBody();
            body.ready = ready;
            return SendAsync<RoomDetail>("POST", "/api/v1/rooms/" + UnityWebRequest.EscapeURL(code) + "/ready", JsonUtility.ToJson(body));
        }

        public async Task<List<ChatEntry>> GetLobbyChatAsync()
        {
            string json = await SendRawAsync("GET", "/api/v1/lobby/chat", null);
            return JsonUtility.FromJson<ChatEntryList>(WrapArray(json)).items;
        }

        public async Task<List<ChatEntry>> GetRoomChatAsync()
        {
            string json = await SendRawAsync("GET", "/api/v1/rooms/mine/chat", null);
            return JsonUtility.FromJson<ChatEntryList>(WrapArray(json)).items;
        }

        public Task<ProfileData> GetProfileAsync()
        {
            return SendAsync<ProfileData>("GET", "/api/v1/profile/me", null);
        }

        public Task<ChatEntry> SendLobbyChatAsync(string text)
        {
            ChatBody body = new ChatBody();
            body.text = text;
            return SendAsync<ChatEntry>("POST", "/api/v1/lobby/chat", JsonUtility.ToJson(body));
        }

        public Task<ChatEntry> SendRoomChatAsync(string text)
        {
            ChatBody body = new ChatBody();
            body.text = text;
            return SendAsync<ChatEntry>("POST", "/api/v1/rooms/mine/chat", JsonUtility.ToJson(body));
        }

        private async Task<T> SendAsync<T>(string method, string path, string jsonBody)
        {
            string json = await SendRawAsync(method, path, jsonBody);
            return JsonUtility.FromJson<T>(json);
        }

        private async Task<string> SendRawAsync(string method, string path, string jsonBody)
        {
            using (UnityWebRequest request = new UnityWebRequest(baseUrl + path, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                if (jsonBody != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                if (!string.IsNullOrEmpty(AccessToken))
                {
                    request.SetRequestHeader("Authorization", "Bearer " + AccessToken);
                }

                await request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.ConnectionError)
                {
                    throw new ApiException(0, "NETWORK", "Không kết nối được tới server.");
                }

                string text = request.downloadHandler.text;
                if (request.responseCode >= 200 && request.responseCode < 300)
                {
                    return text;
                }
                throw ToException(request.responseCode, text);
            }
        }

        private static ApiException ToException(long statusCode, string text)
        {
            string code = "HTTP_" + statusCode;
            string message = "Server báo lỗi " + statusCode + ".";
            if (!string.IsNullOrEmpty(text) && text.TrimStart().StartsWith("{"))
            {
                ProblemBody problem = JsonUtility.FromJson<ProblemBody>(text);
                if (!string.IsNullOrEmpty(problem.code))
                {
                    code = problem.code;
                }
                if (!string.IsNullOrEmpty(problem.title))
                {
                    message = problem.title;
                }
            }
            if (statusCode == 401 && code == "HTTP_401")
            {
                message = "Phiên đăng nhập đã hết hạn, hãy đăng nhập lại.";
            }
            return new ApiException(statusCode, code, message);
        }

        private static string WrapArray(string json)
        {
            return "{\"items\":" + json + "}";
        }
    }
}
