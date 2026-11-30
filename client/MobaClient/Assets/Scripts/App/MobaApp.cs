using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Moba.Client.Audio;
using Moba.Client.Match;
using Moba.Client.Net;
using Moba.Client.UI;
using Moba.Protocol;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.App
{
    /// <summary>
    /// Điều phối client ngoài trận: đăng nhập, sảnh, phòng chờ, màn trận tạm. Giữ ApiClient và RealtimeClient,
    /// đổi màn theo trạng thái phòng và đẩy trạng thái ra trang web cho smoke test.
    /// Tự tạo khi game chạy, nên không cần sửa file scene.
    /// </summary>
    public sealed class MobaApp : MonoBehaviour
    {
        public const string ObjectName = "MobaApp";

        private const string TokenKey = "moba.token";
        private const string UserIdKey = "moba.userId";
        private const string UserNameKey = "moba.userName";
        private const string ExpiresKey = "moba.expiresAt";

        private ApiClient api;
        private RealtimeClient realtime;
        private VisualElement host;
        private LoginScreen loginScreen;
        private LobbyScreen lobbyScreen;
        private RoomScreen roomScreen;
        private MatchHud matchHud;
        private ProfileScreen profileScreen;
        private MatchView matchView;
        private Label statusBar;
        private VolumePanel volumePanel;
        private LoadingScreen loadingScreen;
        private VictoryOverlay victoryOverlay;
        private float loadingTimer;
        private const float LoadingDuration = 1.4f;
        private RoomDetail pendingPostMatchRoom;

        private string userId;
        private string userName;
        private RoomDetail currentRoom;
        private string lastMatchResult;
        private readonly AppStatus status = new AppStatus();
        private int screenVersion;

        /// <summary>Số trận đã mở từ lúc ứng dụng chạy; để biết một phản hồi về phòng có cũ hơn lúc vào trận không (xem <see cref="HandleRoomChanged"/>).</summary>
        private int matchStartedCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateOnStartup()
        {
            GameObject root = new GameObject(ObjectName);
            root.AddComponent<MobaApp>();
            if (AppConfig.TestHooksEnabled())
            {
                root.AddComponent<TestBridge>();
            }
            DontDestroyOnLoad(root);
        }

        public ApiClient Api
        {
            get { return api; }
        }

        private void Awake()
        {
            // STEP-06A Leverage 8: Unlock WebGL refresh rate so browsers deliver native 144/165/240Hz & Unthrottled benchmarks
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            NumberStringCache.EnsureInitialized();

            string serverUrl = AppConfig.ServerUrl();
            api = new ApiClient(serverUrl);
            realtime = new RealtimeClient(api, AppConfig.SocketUrl(serverUrl));
            realtime.RoomListChanged += HandleRoomListChanged;
            realtime.RoomChanged += HandleRoomChanged;
            realtime.ChatReceived += HandleChat;
            realtime.SessionReplaced += HandleSessionReplaced;
            realtime.Connected += HandleRealtimeConnected;
            realtime.MatchStarted += HandleMatchStarted;
            realtime.SnapshotReceived += HandleSnapshot;
            realtime.MatchEnded += HandleMatchEnded;

            BuildUi();
        }

        private void Start()
        {
            if (TryRestoreSession())
            {
                EnterLobby();
            }
            else
            {
                ShowScreen(loginScreen.Root, "login");
            }
        }

        private void Update()
        {
            realtime.Tick();
            if (loadingTimer > 0f)
            {
                loadingTimer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(loadingTimer / LoadingDuration);
                loadingScreen.SetProgress(progress);
                if (loadingTimer <= 0f)
                {
                    loadingScreen.Hide();
                }
            }
            bool inGame = status.screen == "in-game";
            bool hideStatusBar = inGame || (status.screen == "lobby" && realtime.IsConnected);
            statusBar.style.display = hideStatusBar ? DisplayStyle.None : DisplayStyle.Flex;
            statusBar.text = hideStatusBar ? string.Empty : BuildStatusBarText();
            if (inGame && matchHud != null)
            {
                int fps = Time.smoothDeltaTime > 0.0001f ? Mathf.RoundToInt(1f / Time.smoothDeltaTime) : 60;
                matchHud.ShowPerf(fps, (int)realtime.LastRoundTripMs);
                matchHud.SetPlayerName(userName);
            }
            status.connected = realtime.IsConnected;
            status.roundTripMs = realtime.LastRoundTripMs;
            status.soundsPlayed = SoundBank.PlayCount;
            status.lastSound = SoundBank.LastClip;
            status.lastSoundVolume = SoundBank.LastVolume;
            status.volumeMaster = SoundBank.MasterVolume;
            status.volumeEffects = SoundBank.EffectsVolume;
            status.volumeVoice = SoundBank.VoiceVolume;
            StatusReporter.Publish(status);
        }

        private void OnDestroy()
        {
            realtime.Stop();
        }

        // ----- Hành động của người chơi (gọi từ giao diện hoặc TestBridge) -----

        public async void Register(string name, string password, string inviteCode)
        {
            loginScreen.SetBusy();
            try
            {
                AuthResult result = await api.RegisterAsync(name, password, inviteCode);
                OnAuthenticated(result);
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                loginScreen.ShowError(exception.Message);
            }
        }

        public async void Login(string name, string password)
        {
            loginScreen.SetBusy();
            try
            {
                AuthResult result = await api.LoginAsync(name, password);
                OnAuthenticated(result);
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                loginScreen.ShowError(exception.Message);
            }
        }

        public void Logout()
        {
            CloseMatchView();
            realtime.Stop();
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(UserIdKey);
            PlayerPrefs.DeleteKey(UserNameKey);
            PlayerPrefs.DeleteKey(ExpiresKey);
            PlayerPrefs.Save();
            api.AccessToken = null;
            userId = null;
            userName = null;
            currentRoom = null;
            UpdateRoomStatus();
            status.userName = null;
            ShowScreen(loginScreen.Root, "login");
        }

        /// <summary>
        /// Mở trang hồ sơ: tổng thắng thua và các trận gần nhất.
        /// </summary>
        public async void OpenProfile()
        {
            profileScreen.ShowLoading();
            ShowScreen(profileScreen.Root, "profile");
            try
            {
                ProfileData profile = await api.GetProfileAsync();
                status.profileWins = profile.wins;
                status.profileLosses = profile.losses;
                profileScreen.Show(profile);
            }
            catch (ApiException exception)
            {
                if (!HandleAuthFailure(exception))
                {
                    profileScreen.ShowError(exception.Message);
                }
            }
        }

        public async void CreateRoom(CreateRoomBody body)
        {
            try
            {
                RoomDetail room = await api.CreateRoomAsync(body);
                ShowRoom(room);
                await LoadRoomChatAsync();
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                lobbyScreen.ShowError(exception.Message);
            }
        }

        public async void CreateSoloRoom(string mode, string botChampion)
        {
            try
            {
                RoomDetail room = await api.CreateSoloRoomAsync(mode, botChampion);
                ShowRoom(room);
                await LoadRoomChatAsync();
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                lobbyScreen.ShowError(exception.Message);
            }
        }

        public async void JoinRoom(string code, string password = null)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                lobbyScreen.ShowError("Nhập mã phòng gồm 6 ký tự.");
                return;
            }
            try
            {
                RoomDetail room = await api.JoinRoomAsync(code, password);
                lobbyScreen.ClosePasswordPrompt();
                ShowRoom(room);
                await LoadRoomChatAsync();
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                if (lobbyScreen.IsPasswordModalOpen)
                {
                    lobbyScreen.ShowPasswordError(exception.Message);
                }
                else
                {
                    lobbyScreen.ShowError(exception.Message);
                }
            }
        }

        public void OpenRoomsTab()
        {
            lobbyScreen.OpenRoomsTab();
        }

        public void SetCreateRoomDraft(string name, string mode, string password, bool fillBots)
        {
            lobbyScreen.SetCreateRoomDraft(name, mode, password, fillBots);
        }

        public void OpenPasswordPrompt(string code, string roomTitle)
        {
            lobbyScreen.OpenPasswordPrompt(code, roomTitle);
        }

        public void SubmitPasswordPrompt(string password)
        {
            lobbyScreen.SubmitPasswordPrompt(password);
        }

        public async void AddBot(bool fillAll, string team = null, string champion = null)
        {
            if (currentRoom == null)
            {
                return;
            }
            try
            {
                ShowRoom(await api.AddBotAsync(currentRoom.code, team, champion, fillAll));
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                roomScreen.ShowError(exception.Message);
            }
        }

        public async void SwitchTeam(string targetTeam = null)
        {
            if (currentRoom == null)
            {
                return;
            }
            try
            {
                ShowRoom(await api.SwitchTeamAsync(currentRoom.code, targetTeam));
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                roomScreen.ShowError(exception.Message);
            }
        }

        public async void HostStartMatch(bool fillBots)
        {
            if (currentRoom == null)
            {
                return;
            }
            try
            {
                ShowRoom(await api.StartRoomAsync(currentRoom.code, fillBots));
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                roomScreen.ShowError(exception.Message);
            }
        }

        public async void LeaveRoom()
        {
            if (currentRoom == null)
            {
                EnterLobby();
                return;
            }
            string leavingCode = currentRoom.code;
            // Clear currentRoom before awaiting server so intermediate RoomChanged notifications from Surrender/FinishMatch do not pull the UI back to room screen.
            currentRoom = null;
            CloseMatchView();
            try
            {
                await api.LeaveRoomAsync(leavingCode);
            }
            catch (ApiException exception)
            {
                // Phòng có thể đã bị đóng phía server; về sảnh là đúng trong mọi trường hợp.
                ReportError(exception.Message);
            }
            EnterLobby();
        }

        public async void Pick(string champion)
        {
            if (currentRoom == null)
            {
                return;
            }
            try
            {
                ShowRoom(await api.PickAsync(currentRoom.code, champion));
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                roomScreen.ShowError(exception.Message);
            }
        }

        /// <summary>Mở hoặc đóng bảng ngọc ở phòng chờ (dùng cho kiểm thử ngầm).</summary>
        public void ToggleRunes()
        {
            roomScreen.ToggleRunes();
        }

        /// <summary>Mở ô nhập của chat tổng trong trận như khi bấm Enter (dùng cho kiểm thử ngầm).</summary>
        public void OpenMatchChat()
        {
            matchHud.Chat.Open();
        }

        /// <summary>Đóng ô nhập của chat tổng như khi bấm Esc (dùng cho kiểm thử ngầm).</summary>
        public void CloseMatchChat()
        {
            matchHud.Chat.Close();
        }

        /// <summary>Mở hoặc đóng bảng âm lượng và đặt ba mức tổng, hiệu ứng, thoại tướng (dùng cho kiểm thử ngầm).</summary>
        public void ShowVolumePanel(bool open, float master, float effects, float voice)
        {
            volumePanel.SetValues(master, effects, voice);
            volumePanel.SetOpen(open);
        }

        /// <summary>Mở hoặc đóng Menu Tùy Chọn chuẩn LMHT gốc (ESC Options Menu) và chọn tab tương ứng.</summary>
        public void ShowOptionsMenu(bool open, string tab)
        {
            if (matchHud == null || matchHud.Options == null)
            {
                return;
            }
            if (!string.IsNullOrEmpty(tab))
            {
                matchHud.Options.SelectTab(tab);
            }
            matchHud.Options.SetOpen(open);
        }

        /// <summary>Hiện hộp mô tả của một ô trên thanh kỹ năng như khi rê chuột vào (dùng cho kiểm thử ngầm).</summary>
        public void ShowHudTooltip(string key)
        {
            matchHud.Abilities.ShowTooltipFor(key);
        }

        public async void SetRunes(RunePage page)
        {
            if (currentRoom == null)
            {
                return;
            }
            try
            {
                ShowRoom(await api.SetRunesAsync(currentRoom.code, page.PrimaryTree, page.SecondaryTree, page.Runes, page.Shards));
                roomScreen.ShowRunesSaved(page);
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                roomScreen.ShowError(exception.Message);
            }
        }

        /// <summary>Chọn phép bổ trợ cho ô D và ô F ở phòng chờ.</summary>
        public async void SetSpells(SummonerSpell spellD, SummonerSpell spellF)
        {
            if (currentRoom == null)
            {
                return;
            }
            try
            {
                ShowRoom(await api.SetSpellsAsync(currentRoom.code, SummonerKit.ToApiName(spellD), SummonerKit.ToApiName(spellF)));
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                roomScreen.ShowError(exception.Message);
            }
        }

        public async void SetReady(bool ready)
        {
            if (currentRoom == null)
            {
                return;
            }
            try
            {
                ShowRoom(await api.SetReadyAsync(currentRoom.code, ready));
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                roomScreen.ShowError(exception.Message);
            }
        }

        public async void SendLobbyChat(string text)
        {
            try
            {
                await api.SendLobbyChatAsync(text);
                lobbyScreen.Chat.ClearInput();
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                lobbyScreen.Chat.ShowError(exception.Message);
            }
        }

        public async void SendRoomChat(string text)
        {
            try
            {
                await api.SendRoomChatAsync(text);
                roomScreen.Chat.ClearInput();
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
                roomScreen.Chat.ShowError(exception.Message);
                if (matchView != null)
                {
                    matchHud.Chat.AppendSystem(exception.Message, true);
                }
            }
        }

        // ----- Luồng nội bộ -----

        private void BuildUi()
        {
            PixelIcons.UseOriginal = AppConfig.UseOriginalIcons();
            SoundBank.Muted = AppConfig.SoundMuted();
            UIDocument document = gameObject.AddComponent<UIDocument>();
            PanelSettings panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("UI/MobaTheme");
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1280, 720);
            panelSettings.match = 0.5f;
            document.panelSettings = panelSettings;

            VisualElement root = document.rootVisualElement;
            root.style.flexGrow = 1;
            host = new VisualElement();
            host.style.flexGrow = 1;
            root.Add(host);

            statusBar = new Label();
            statusBar.AddToClassList("status-bar");
            root.Add(statusBar);

            // Nút loa và bảng âm lượng nằm ở gốc giao diện nên có mặt ở cả đăng nhập, sảnh, phòng chờ lẫn trong trận.
            volumePanel = new VolumePanel();
            root.Add(volumePanel.Root);

            loginScreen = new LoginScreen();
            loginScreen.LoginRequested += Login;
            loginScreen.RegisterRequested += Register;

            lobbyScreen = new LobbyScreen();
            lobbyScreen.RefreshRequested += RefreshRooms;
            lobbyScreen.LogoutRequested += Logout;
            lobbyScreen.ProfileRequested += OpenProfile;

            profileScreen = new ProfileScreen();
            profileScreen.BackRequested += EnterLobby;
            lobbyScreen.CreateRequested += CreateRoom;
            lobbyScreen.JoinRequested += JoinRoom;
            lobbyScreen.SoloRequested += CreateSoloRoom;
            lobbyScreen.Chat.SendRequested += SendLobbyChat;

            roomScreen = new RoomScreen();
            roomScreen.LeaveRequested += LeaveRoom;
            roomScreen.PickRequested += Pick;
            roomScreen.RunesRequested += SetRunes;
            roomScreen.SpellsRequested += SetSpells;
            roomScreen.ReadyRequested += SetReady;
            roomScreen.SwitchTeamRequested += () => SwitchTeam(null);
            roomScreen.AddBotRequested += fillAll => AddBot(fillAll);
            roomScreen.HostStartRequested += HostStartMatch;
            roomScreen.Chat.SendRequested += SendRoomChat;

            matchHud = new MatchHud();
            matchHud.LeaveRequested += LeaveRoom;
            matchHud.Chat.SendRequested += SendRoomChat;

            loadingScreen = new LoadingScreen();
            root.Add(loadingScreen.Root);

            victoryOverlay = new VictoryOverlay();
            victoryOverlay.ContinueRequested += HandleVictoryContinue;
            root.Add(victoryOverlay.Root);
        }

        private void HandleVictoryContinue()
        {
            CloseMatchView();
            if (pendingPostMatchRoom != null)
            {
                RoomDetail room = pendingPostMatchRoom;
                pendingPostMatchRoom = null;
                ShowRoom(room);
            }
            else if (currentRoom != null)
            {
                ShowRoom(currentRoom);
            }
            else
            {
                EnterLobby();
            }
        }

        public void ShowLoadingPreview(bool show)
        {
            loadingTimer = 0f;
            if (show)
            {
                loadingScreen.Show(currentRoom, false);
                loadingScreen.SetProgress(0.78f);
            }
            else
            {
                loadingScreen.Hide();
            }
        }

        public void ShowVictoryPreview(bool show, bool won, string reason)
        {
            if (show)
            {
                victoryOverlay.Show(won, string.IsNullOrEmpty(reason) ? "Phá hủy Nhà Chính Nexus" : reason);
            }
            else
            {
                victoryOverlay.Hide();
            }
        }

        private void ShowScreen(VisualElement screen, string screenName)
        {
            screenVersion++;
            host.Clear();
            host.Add(screen);
            status.screen = screenName;
            if (volumePanel != null)
            {
                if (screenName == "lobby")
                {
                    volumePanel.Root.style.display = DisplayStyle.Flex;
                    // Place volume button cleanly in the top navbar beside currency so it never overlaps the League 'L' logo.
                    volumePanel.SetCompact(false);
                    volumePanel.Root.style.left = StyleKeyword.Auto;
                    volumePanel.Root.style.right = 328;
                    volumePanel.Root.style.top = 13;
                    volumePanel.Root.style.bottom = StyleKeyword.Auto;
                    volumePanel.Root.style.alignItems = Align.FlexEnd;
                }
                else if (screenName == "in-game")
                {
                    // Hide floating speaker button in-match: sound controls live inside the authentic League ESC/Gear Options Menu (matching Image #4).
                    volumePanel.Root.style.display = DisplayStyle.None;
                }
                else
                {
                    volumePanel.Root.style.display = DisplayStyle.Flex;
                    volumePanel.SetCompact(false);
                    volumePanel.Root.style.left = 6;
                    volumePanel.Root.style.right = StyleKeyword.Auto;
                    volumePanel.Root.style.top = 6;
                    volumePanel.Root.style.bottom = StyleKeyword.Auto;
                    volumePanel.Root.style.alignItems = Align.FlexStart;
                }
            }
        }

        private void OnAuthenticated(AuthResult result)
        {
            api.AccessToken = result.accessToken;
            userId = result.userId;
            userName = result.userName;
            PlayerPrefs.SetString(TokenKey, result.accessToken);
            PlayerPrefs.SetString(UserIdKey, result.userId);
            PlayerPrefs.SetString(UserNameKey, result.userName);
            PlayerPrefs.SetString(ExpiresKey, result.expiresAt);
            PlayerPrefs.Save();
            EnterLobby();
        }

        /// <summary>
        /// Dùng lại token đã lưu nếu còn hạn, để tải lại trang không phải đăng nhập lại.
        /// </summary>
        private bool TryRestoreSession()
        {
            string token = PlayerPrefs.GetString(TokenKey, string.Empty);
            string expires = PlayerPrefs.GetString(ExpiresKey, string.Empty);
            if (token.Length == 0 || expires.Length == 0)
            {
                return false;
            }

            DateTimeOffset expiresAt;
            if (!DateTimeOffset.TryParse(expires, out expiresAt) || expiresAt <= DateTimeOffset.UtcNow.AddMinutes(5))
            {
                return false;
            }

            api.AccessToken = token;
            userId = PlayerPrefs.GetString(UserIdKey, string.Empty);
            userName = PlayerPrefs.GetString(UserNameKey, string.Empty);
            return true;
        }

        private async void EnterLobby()
        {
            status.userName = userName;
            lobbyScreen.SetUser(userName);
            realtime.Start();

            // Trong lúc chờ server, người chơi có thể đã sang màn khác (ví dụ mở hồ sơ ngay sau khi rời phòng):
            // khi đó bỏ kết quả cũ, không kéo người chơi về sảnh.
            int versionBefore = screenVersion;
            try
            {
                RoomDetail mine = await api.GetMyRoomAsync();
                if (versionBefore != screenVersion)
                {
                    return;
                }
                if (mine != null)
                {
                    ShowRoom(mine);
                    await LoadRoomChatAsync();
                    return;
                }
            }
            catch (ApiException exception)
            {
                if (HandleAuthFailure(exception))
                {
                    return;
                }
                ReportError(exception.Message);
                if (versionBefore != screenVersion)
                {
                    return;
                }
            }

            currentRoom = null;
            UpdateRoomStatus();
            ShowScreen(lobbyScreen.Root, "lobby");
            RefreshRooms();
            await LoadLobbyChatAsync();
        }

        private async void RefreshRooms()
        {
            try
            {
                List<RoomSummary> rooms = await api.ListRoomsAsync();
                status.openRoomCount = rooms.Count;
                lobbyScreen.SetRooms(rooms);
            }
            catch (ApiException exception)
            {
                if (!HandleAuthFailure(exception))
                {
                    lobbyScreen.ShowError(exception.Message);
                }
            }
        }

        private async Task LoadLobbyChatAsync()
        {
            try
            {
                lobbyScreen.Chat.SetHistory(await api.GetLobbyChatAsync());
            }
            catch (ApiException exception)
            {
                lobbyScreen.Chat.ShowError(exception.Message);
            }
        }

        private async Task LoadRoomChatAsync()
        {
            try
            {
                roomScreen.Chat.SetHistory(await api.GetRoomChatAsync());
            }
            catch (ApiException exception)
            {
                roomScreen.Chat.ShowError(exception.Message);
            }
        }

        private void ShowRoom(RoomDetail room)
        {
            currentRoom = room;
            UpdateRoomStatus();
            if (room.state == "IN_GAME")
            {
                roomScreen.StopMusic();
                // Cảnh trận được dựng khi server gửi MatchStarted; tới lúc đó HUD hiện chữ chờ.
                if (matchView == null)
                {
                    matchHud.SetBanner("Đang vào trận...");
                }
                ShowScreen(matchHud.Root, "in-game");
                return;
            }

            if (victoryOverlay != null && victoryOverlay.IsVisible)
            {
                pendingPostMatchRoom = room;
                return;
            }

            CloseMatchView();
            roomScreen.Show(room, userId);
            roomScreen.ShowResult(lastMatchResult);
            ShowScreen(roomScreen.Root, "room");
        }

        private void UpdateRoomStatus()
        {
            status.roomChampions.Clear();
            if (currentRoom == null)
            {
                status.roomCode = null;
                status.roomState = null;
                status.roomMode = null;
                status.roomHasPassword = false;
                status.roomPlayers = 0;
                return;
            }

            status.roomCode = currentRoom.code;
            status.roomState = currentRoom.state;
            status.roomMode = currentRoom.mode;
            status.roomHasPassword = currentRoom.hasPassword;
            status.roomPlayers = currentRoom.players.Count;
            foreach (RoomPlayerData player in currentRoom.players)
            {
                status.roomChampions.Add(player.champion);
            }
        }

        private void HandleRoomListChanged()
        {
            if (status.screen == "lobby")
            {
                RefreshRooms();
            }
        }

        private async void HandleRoomChanged()
        {
            if (currentRoom == null)
            {
                return;
            }
            try
            {
                int matchesStartedBefore = matchStartedCount;
                RoomDetail mine = await api.GetMyRoomAsync();
                if (mine == null)
                {
                    currentRoom = null;
                    EnterLobby();
                    return;
                }
                // Một trận vừa mở trong lúc chờ phản hồi: phản hồi này chụp phòng từ trước đó (đang đếm ngược), nếu dùng sẽ đóng nhầm cảnh trận vừa dựng.
                // Máy chủ báo thay đổi phòng một lần nữa khi vào trận nên bỏ phản hồi cũ là đủ.
                if (matchesStartedBefore != matchStartedCount && mine.state != "IN_GAME")
                {
                    return;
                }
                ShowRoom(mine);
            }
            catch (ApiException exception)
            {
                ReportError(exception.Message);
            }
        }

        private void HandleChat(ChatMessage message)
        {
            status.lastChat = message.Text;
            if (message.Channel == ChatChannel.Lobby)
            {
                lobbyScreen.Chat.Append(message);
            }
            else
            {
                roomScreen.Chat.Append(message);
                // Kênh phòng dùng tiếp trong trận: hiện luôn ở khung chat tổng của HUD.
                if (matchView != null)
                {
                    matchHud.Chat.Append(message);
                }
            }
        }

        /// <summary>
        /// Kết nối lại sau khi rớt mạng: tải lại phòng để không bỏ lỡ thay đổi trong lúc mất kết nối.
        /// </summary>
        private void HandleRealtimeConnected()
        {
            if (currentRoom != null)
            {
                HandleRoomChanged();
            }
            else if (status.screen == "lobby")
            {
                RefreshRooms();
            }
        }

        private void HandleMatchStarted(MatchStartedMessage message)
        {
            if (matchView != null && matchView.name == "Match " + message.MatchId)
            {
                return;
            }
            matchStartedCount++;

            CloseMatchView();
            victoryOverlay.Hide();
            pendingPostMatchRoom = null;
            lastMatchResult = null;
            status.matchResult = null;
            matchHud.SetBanner(string.Empty);
            matchHud.Chat.Clear();
            matchView = MatchView.Create(realtime, matchHud, message);
            matchHud.Abilities.SetKeystone(roomScreen.SavedRunes);
            if (message.IsPracticeMode)
            {
                matchHud.Chat.AppendSystem("Phòng Tập · Nhấn Enter để chat.", false);
            }
            else
            {
                matchHud.Chat.AppendSystem("Solo 1v1 Đường Giữa · Thắng: Chiến Công Đầu / 100 Lính / Trụ Đầu.", false);
            }
            status.myUnitId = message.MyUnitId;
            ShowScreen(matchHud.Root, "in-game");
            if (!AppConfig.TestHooksEnabled())
            {
                loadingScreen.Show(currentRoom, message.IsPracticeMode);
                loadingTimer = LoadingDuration;
            }
        }

        private void HandleSnapshot(MatchSnapshotMessage snapshot)
        {
            if (matchView == null)
            {
                return;
            }
            matchView.Receive(snapshot);

            foreach (ChampionStatsSnapshot champion in snapshot.Champions)
            {
                if (champion.UnitId == matchView.MyUnitId)
                {
                    status.myLevel = champion.Level;
                    status.myGold = champion.Gold;
                    status.myCreepScore = champion.CreepScore;
                    status.myEnergy = champion.Energy;
                    status.myQRank = champion.AbilityRanks[0];
                    status.myQCooldown = champion.AbilityCooldowns[0];
                    status.myFirstItem = champion.Inventory[0];
                    status.myCanShop = champion.CanShop;
                }
            }

            int minions = 0;
            foreach (UnitSnapshot unit in snapshot.Units)
            {
                if (unit.Kind == (byte)UnitKind.Minion)
                {
                    minions++;
                }
            }
            status.visibleMinions = minions;

            foreach (UnitSnapshot unit in snapshot.Units)
            {
                if (unit.Id == matchView.MyUnitId)
                {
                    status.myX = unit.X;
                    status.myHealth = unit.Health;
                }
                else if (unit.Team != (byte)matchView.MyTeam)
                {
                    status.enemyHealth = unit.Health;
                }
            }
        }

        private void HandleMatchEnded(MatchEndedMessage message)
        {
            bool won = matchView != null && message.WinnerTeam == (byte)matchView.MyTeam;
            string outcome = won ? "THẮNG" : "THUA";
            string reasonText = DescribeReason((MatchEndReason)message.Reason);
            lastMatchResult = "Trận vừa rồi: " + outcome + " (" + reasonText + ")";
            status.matchResult = outcome;
            if (!AppConfig.TestHooksEnabled() && message.Reason != (byte)MatchEndReason.Surrender)
            {
                victoryOverlay.Show(won, reasonText);
                SoundBank.Play(SoundCues.KillAnnounce(), 1f);
            }
            else
            {
                CloseMatchView();
            }
        }

        private static string DescribeReason(MatchEndReason reason)
        {
            if (reason == MatchEndReason.FirstBlood)
            {
                return "mạng đầu";
            }
            if (reason == MatchEndReason.CreepScore100)
            {
                return "đủ 100 lính";
            }
            if (reason == MatchEndReason.FirstTower)
            {
                return "phá trụ đầu";
            }
            if (reason == MatchEndReason.NexusDestroyed)
            {
                return "phá hủy Nhà Chính Nexus";
            }
            if (reason == MatchEndReason.Surrender)
            {
                return "đối thủ đầu hàng hoặc rời trận";
            }
            return "bỏ trận";
        }

        private void CloseMatchView()
        {
            if (matchView != null)
            {
                Destroy(matchView.gameObject);
                matchView = null;
            }
            status.myUnitId = 0;
        }

        public MatchView CurrentMatch
        {
            get { return matchView; }
        }

        private void HandleSessionReplaced()
        {
            Logout();
            loginScreen.ShowError("Tài khoản vừa đăng nhập ở nơi khác.");
        }

        private bool HandleAuthFailure(ApiException exception)
        {
            if (exception.StatusCode != 401)
            {
                return false;
            }
            Logout();
            loginScreen.ShowError(exception.Message);
            return true;
        }

        private void ReportError(string message)
        {
            status.lastError = message;
        }

        private string BuildStatusBarText()
        {
            if (string.IsNullOrEmpty(userName))
            {
                return string.Empty;
            }
            if (!realtime.IsConnected)
            {
                return "Đang kết nối tới server...";
            }
            if (realtime.LastRoundTripMs < 0)
            {
                return "Đã kết nối";
            }
            return "Ping " + realtime.LastRoundTripMs + " ms";
        }
    }
}
