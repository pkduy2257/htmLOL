using System;
using System.IO;
using Moba.Protocol;
using NativeWebSocket;
using UnityEngine;

namespace Moba.Client.Net
{
    /// <summary>
    /// Kênh WebSocket tới server: đổi token lấy vé, mở kết nối, nhận tín hiệu sảnh, phòng, chat và đo ping.
    /// Mất kết nối thì tự thử lại sau 3 giây bằng vé mới, trừ khi tài khoản đã đăng nhập ở nơi khác.
    /// MobaApp gọi <see cref="Tick"/> mỗi khung hình.
    /// </summary>
    public sealed class RealtimeClient
    {
        private const float PingIntervalSeconds = 2f;
        private const float ReconnectDelaySeconds = 3f;

        private readonly ApiClient api;
        private readonly string socketBaseUrl;

        private WebSocket socket;
        private bool wanted;
        private bool connecting;
        private float reconnectAt;
        private float nextPingAt;
        private uint nextSequence;

        public RealtimeClient(ApiClient api, string socketBaseUrl)
        {
            this.api = api;
            this.socketBaseUrl = socketBaseUrl;
            LastRoundTripMs = -1;
        }

        public event Action RoomListChanged;
        public event Action RoomChanged;
        public event Action<ChatMessage> ChatReceived;
        public event Action SessionReplaced;
        public event Action Connected;
        public event Action<MatchStartedMessage> MatchStarted;
        public event Action<MatchSnapshotMessage> SnapshotReceived;
        public event Action<MatchEndedMessage> MatchEnded;

        /// <summary>
        /// Gửi lệnh cho tướng của mình. Chưa kết nối thì bỏ lệnh: server mới là nơi quyết định, client không tự đoán.
        /// </summary>
        public async void SendCommand(CommandMessage command)
        {
            if (!IsConnected)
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

        public bool IsConnected
        {
            get { return socket != null && socket.State == WebSocketState.Open; }
        }

        public long LastRoundTripMs { get; private set; }

        public string LastError { get; private set; }

        /// <summary>
        /// Bắt đầu giữ kết nối (gọi sau khi đăng nhập).
        /// </summary>
        public void Start()
        {
            wanted = true;
            reconnectAt = 0f;
        }

        /// <summary>
        /// Ngừng giữ kết nối và đóng socket (đăng xuất hoặc bị thay phiên).
        /// </summary>
        public async void Stop()
        {
            wanted = false;
            WebSocket closing = socket;
            DropSocket();
            if (closing != null && closing.State == WebSocketState.Open)
            {
                await closing.Close();
            }
        }

        public void Tick()
        {
            if (!wanted)
            {
                return;
            }

            if (socket == null)
            {
                if (!connecting && Time.unscaledTime >= reconnectAt)
                {
                    ConnectAsync();
                }
                return;
            }

            if (socket.State == WebSocketState.Open && Time.unscaledTime >= nextPingAt)
            {
                nextPingAt = Time.unscaledTime + PingIntervalSeconds;
                SendPing();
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
            if (Connected != null)
            {
                Connected();
            }
        }

        private void HandleMessage(byte[] data)
        {
            try
            {
                PacketReader reader = new PacketReader(data, 0, data.Length);
                MessageType type = reader.ReadMessageType();
                if (type == MessageType.Pong)
                {
                    PongMessage pong = PongMessage.ReadBody(reader);
                    LastRoundTripMs = CurrentClientTimeMs() - pong.ClientTimeMs;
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
                    if (SnapshotReceived != null)
                    {
                        SnapshotReceived(snapshot);
                    }
                }
                else if (type == MessageType.MatchStarted)
                {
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
            DropSocket();
            ScheduleReconnect();
        }

        private void ScheduleReconnect()
        {
            reconnectAt = Time.unscaledTime + ReconnectDelaySeconds;
        }

        /// <summary>
        /// Gỡ handler trước khi bỏ socket để socket cũ không đè trạng thái của socket mới.
        /// </summary>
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
            return (long)(Time.realtimeSinceStartupAsDouble * 1000.0);
        }
    }
}
