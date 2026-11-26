using System;
using System.IO;
using Moba.Protocol;
using NativeWebSocket;
using UnityEngine;

namespace Moba.Client.Net
{
    /// <summary>
    /// Kênh WebSocket tới server [STEP-06B]:
    /// - Giải mã cả Keyframe (MatchSnapshot = 8) và Delta Binary 60 Hz (MatchDeltaSnapshot = 11, kiểm tra cứng BaseTick).
    /// - Đo thực tế băng thông KB/s, tần số gói nhận Hz, RTT + Ping Jitter, và ServerTickMs.
    /// - Input Coalescing: gộp click chuột phải di chuyển trùng trong cửa sổ 16.6 ms thành 1 lệnh mới nhất;
    ///   giữ kênh ưu tiên gửi tức thì 0 ms cho phím chiêu (Q/W/E/R/D/F), đánh thường và dừng/về nhà.
    /// </summary>
    public sealed class RealtimeClient
    {
        private const float PingIntervalSeconds = 1.5f;
        private const float ReconnectDelaySeconds = 3f;
        private const float MoveCoalesceWindowSeconds = 0.0166f;

        private readonly ApiClient api;
        private readonly string socketBaseUrl;

        private WebSocket socket;
        private bool wanted;
        private bool connecting;
        private float reconnectAt;
        private float nextPingAt;
        private uint nextSequence;

        // STEP-06B Delta Binary reconstruction baseline (strictly verified via BaseTick == lastAppliedTick)
        private MatchSnapshotMessage lastSnapshotBaseline;

        // STEP-06B Input Coalescing state for right-click move spam
        private bool hasPendingMove;
        private float pendingMoveX;
        private float pendingMoveY;
        private float lastMoveSentAt = -10f;
        private float lastMoveDirX;
        private float lastMoveDirY;
        private bool hasLastMoveDir;

        // STEP-06B Real-time network telemetry (1.0s rolling window)
        private int windowBytes;
        private int windowSnapshots;
        private float windowStartAt;
        private long prevRoundTripMs = -1;

        public RealtimeClient(ApiClient api, string socketBaseUrl)
        {
            this.api = api;
            this.socketBaseUrl = socketBaseUrl;
            LastRoundTripMs = -1;
            windowStartAt = Time.unscaledTime;
        }

        public event Action RoomListChanged;
        public event Action RoomChanged;
        public event Action<ChatMessage> ChatReceived;
        public event Action SessionReplaced;
        public event Action Connected;
        public event Action<MatchStartedMessage> MatchStarted;
        public event Action<MatchSnapshotMessage> SnapshotReceived;
        public event Action<MatchEndedMessage> MatchEnded;

        public bool IsConnected
        {
            get { return socket != null && socket.State == WebSocketState.Open; }
        }

        public long LastRoundTripMs { get; private set; }
        public float PingJitterMs { get; private set; }
        public float BandwidthKBps { get; private set; }
        public float SnapshotRateHz { get; private set; }
        public float LastServerTickMs { get; private set; }
        public int DeltaPacketsReceived { get; private set; }
        public int KeyframePacketsReceived { get; private set; }
        public int CoalescedMoveDrops { get; private set; }
        public string LastError { get; private set; }

        /// <summary>
        /// Priority channel (0 ms immediate dispatch) for abilities Q/W/E/R, summoners D/F, Attack, Stop, Recall.
        /// Cancels any stale pending coalesced Move command so combat actions never get overwritten by an older click.
        /// </summary>
        public void SendCommand(CommandMessage command)
        {
            if (command != null && command.Kind != 1) // non-Move priority command
            {
                hasPendingMove = false;
            }
            SendCommandImmediate(command);
        }

        /// <summary>
        /// Input Coalescing for right-click movement [STEP-06B]:
        /// - Sends immediately if >= 16.6 ms elapsed since last Move or player makes a sharp > 45 deg direction pivot.
        /// - Otherwise coalesces rapid spam clicks within the 16.6 ms window into the latest destination and flushes in Tick().
        /// </summary>
        public void SendMoveCoalesced(float x, float y, float currentUnitX, float currentUnitY)
        {
            if (!IsConnected)
            {
                return;
            }

            float now = Time.unscaledTime;
            float dx = x - currentUnitX;
            float dy = y - currentUnitY;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            bool sharpTurn = false;
            if (len > 1f)
            {
                float nx = dx / len;
                float ny = dy / len;
                if (hasLastMoveDir)
                {
                    float dot = nx * lastMoveDirX + ny * lastMoveDirY;
                    sharpTurn = dot < 0.7071f; // > 45 degree direction change bypasses coalescing immediately
                }
                lastMoveDirX = nx;
                lastMoveDirY = ny;
                hasLastMoveDir = true;
            }

            if (sharpTurn || (now - lastMoveSentAt) >= MoveCoalesceWindowSeconds)
            {
                hasPendingMove = false;
                lastMoveSentAt = now;
                CommandMessage cmd = new CommandMessage { Kind = 1, X = x, Y = y };
                SendCommandImmediate(cmd);
            }
            else
            {
                if (hasPendingMove)
                {
                    CoalescedMoveDrops++;
                }
                hasPendingMove = true;
                pendingMoveX = x;
                pendingMoveY = y;
            }
        }

        private async void SendCommandImmediate(CommandMessage command)
        {
            if (!IsConnected || command == null)
            {
                return;
            }
            try
            {
                await socket.Send(command.ToBytes());
            }
            catch (Exception exception)
            {
                LastError = exception.Message;
            }
        }

        public void Start()
        {
            wanted = true;
            reconnectAt = 0f;
        }

        public async void Stop()
        {
            wanted = false;
            hasPendingMove = false;
            lastSnapshotBaseline = null;
            WebSocket closing = socket;
            DropSocket();
            if (closing != null && closing.State == WebSocketState.Open)
            {
                await closing.Close();
            }
        }

        public void Tick()
        {
            float now = Time.unscaledTime;
            float elapsed = now - windowStartAt;
            if (elapsed >= 1.0f)
            {
                BandwidthKBps = (windowBytes / 1024f) / elapsed;
                SnapshotRateHz = windowSnapshots / elapsed;
                windowBytes = 0;
                windowSnapshots = 0;
                windowStartAt = now;
            }

            if (!wanted)
            {
                return;
            }

            if (socket == null)
            {
                if (!connecting && now >= reconnectAt)
                {
                    ConnectAsync();
                }
                return;
            }

            if (socket.State == WebSocketState.Open)
            {
                if (hasPendingMove && (now - lastMoveSentAt) >= MoveCoalesceWindowSeconds)
                {
                    hasPendingMove = false;
                    lastMoveSentAt = now;
                    CommandMessage cmd = new CommandMessage { Kind = 1, X = pendingMoveX, Y = pendingMoveY };
                    SendCommandImmediate(cmd);
                }

                if (now >= nextPingAt)
                {
                    nextPingAt = now + PingIntervalSeconds;
                    SendPing();
                }
            }
        }

        private async void ConnectAsync()
        {
            connecting = true;
            try
            {
                RealtimeTicket ticket = await api.IssueRealtimeTicketAsync();
                if (!wanted)
                {
                    return;
                }

                socket = new WebSocket(socketBaseUrl + "/ws?ticket=" + Uri.EscapeDataString(ticket.ticket));
                socket.OnOpen += HandleOpen;
                socket.OnMessage += HandleMessage;
                socket.OnError += HandleError;
                socket.OnClose += HandleClose;
                connecting = false;
                await socket.Connect();
            }
            catch (Exception exception)
            {
                LastError = exception.Message;
                DropSocket();
                ScheduleReconnect();
            }
            finally
            {
                connecting = false;
            }
        }

        private async void SendPing()
        {
            PingMessage ping = new PingMessage();
            ping.Sequence = nextSequence;
            ping.ClientTimeMs = CurrentClientTimeMs();
            nextSequence++;
            try
            {
                await socket.Send(ping.ToBytes());
            }
            catch (Exception exception)
            {
                LastError = exception.Message;
            }
        }

        private void HandleOpen()
        {
            LastError = null;
            nextPingAt = 0f;
            lastSnapshotBaseline = null;
            hasPendingMove = false;
            if (Connected != null)
            {
                Connected();
            }
        }

        private void HandleMessage(byte[] data)
        {
            if (data == null || data.Length == 0)
            {
                return;
            }
            windowBytes += data.Length;

            try
            {
                PacketReader reader = new PacketReader(data, 0, data.Length);
                MessageType type = reader.ReadMessageType();
                if (type == MessageType.Pong)
                {
                    PongMessage pong = PongMessage.ReadBody(reader);
                    long rtt = Math.Max(0, CurrentClientTimeMs() - pong.ClientTimeMs);
                    if (prevRoundTripMs >= 0)
                    {
                        float diff = Math.Abs(rtt - prevRoundTripMs);
                        PingJitterMs = PingJitterMs <= 0.01f ? diff : (PingJitterMs * 0.80f + diff * 0.20f);
                    }
                    prevRoundTripMs = rtt;
                    LastRoundTripMs = rtt;
                }
                else if (type == MessageType.RoomListChanged)
                {
                    Raise(RoomListChanged);
                }
                else if (type == MessageType.RoomChanged)
                {
                    Raise(RoomChanged);
                }
                else if (type == MessageType.ChatMessage)
                {
                    ChatMessage message = ChatMessage.ReadBody(reader);
                    if (ChatReceived != null)
                    {
                        ChatReceived(message);
                    }
                }
                else if (type == MessageType.SessionReplaced)
                {
                    wanted = false;
                    Raise(SessionReplaced);
                }
                else if (type == MessageType.MatchSnapshot)
                {
                    MatchSnapshotMessage snapshot = MatchSnapshotMessage.ReadBody(reader);
                    lastSnapshotBaseline = snapshot;
                    KeyframePacketsReceived++;
                    windowSnapshots++;
                    if (SnapshotReceived != null)
                    {
                        SnapshotReceived(snapshot);
                    }
                }
                else if (type == MessageType.MatchDeltaSnapshot)
                {
                    MatchDeltaSnapshotMessage delta = MatchDeltaSnapshotMessage.ReadBody(reader);
                    LastServerTickMs = delta.ServerTickMs;
                    MatchSnapshotMessage reconstructed;
                    if (delta.TryApplyTo(lastSnapshotBaseline, out reconstructed))
                    {
                        lastSnapshotBaseline = reconstructed;
                        DeltaPacketsReceived++;
                        windowSnapshots++;
                        if (SnapshotReceived != null)
                        {
                            SnapshotReceived(reconstructed);
                        }
                    }
                }
                else if (type == MessageType.MatchStarted)
                {
                    lastSnapshotBaseline = null;
                    hasPendingMove = false;
                    DeltaPacketsReceived = 0;
                    KeyframePacketsReceived = 0;
                    MatchStartedMessage started = MatchStartedMessage.ReadBody(reader);
                    if (MatchStarted != null)
                    {
                        MatchStarted(started);
                    }
                }
                else if (type == MessageType.MatchEnded)
                {
                    MatchEndedMessage ended = MatchEndedMessage.ReadBody(reader);
                    if (MatchEnded != null)
                    {
                        MatchEnded(ended);
                    }
                }
            }
            catch (InvalidDataException exception)
            {
                LastError = "Gói tin lỗi: " + exception.Message;
            }
        }

        private void HandleError(string errorMessage)
        {
            LastError = errorMessage;
        }

        private void HandleClose(WebSocketCloseCode closeCode)
        {
            lastSnapshotBaseline = null;
            hasPendingMove = false;
            DropSocket();
            ScheduleReconnect();
        }

        private void ScheduleReconnect()
        {
            reconnectAt = Time.unscaledTime + ReconnectDelaySeconds;
        }

        private void DropSocket()
        {
            if (socket == null)
            {
                return;
            }
            socket.OnOpen -= HandleOpen;
            socket.OnMessage -= HandleMessage;
            socket.OnError -= HandleError;
            socket.OnClose -= HandleClose;
            socket = null;
        }

        private static void Raise(Action handler)
        {
            if (handler != null)
            {
                handler();
            }
        }

        private static long CurrentClientTimeMs()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }
}
