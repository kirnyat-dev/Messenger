using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Messenger.Server.Services;
using Messenger.Shared;

namespace Messenger.Server
{
    public class ClientConnection
    {
        public long Id;
        public TcpClient Tcp;
        public NetworkStream Stream;
        public string Remote;
        public UserDto? User;
        public string Token = "";

        private SemaphoreSlim writeLock = new SemaphoreSlim(1, 1);

        public ClientConnection(long id, TcpClient tcp)
        {
            Id = id;
            Tcp = tcp;
            Stream = tcp.GetStream();
            Remote = tcp.Client.RemoteEndPoint?.ToString() ?? "неизвестно";
        }

        public async Task SendAsync(Packet packet)
        {
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            try
            {
                await writeLock.WaitAsync(timeout.Token);

                try
                {
                    await FrameIO.WriteFrameAsync(Stream, packet.ToJson(), timeout.Token);
                }
                finally
                {
                    writeLock.Release();
                }
            }
            catch (Exception)
            {
                Close();
            }
        }

        public void Close()
        {
            try
            {
                Tcp.Close();
            }
            catch (Exception)
            {
            }
        }
    }

    public class TcpChatServer
    {
        private AuthService auth;
        private MessageService messages;
        private PresenceService presence;
        private int port;
        private ConcurrentDictionary<long, ClientConnection> connections = new ConcurrentDictionary<long, ClientConnection>();
        private long lastConnectionId = 0;

        public TcpChatServer(AuthService auth, MessageService messages, PresenceService presence, int port)
        {
            this.auth = auth;
            this.messages = messages;
            this.presence = presence;
            this.port = port;
        }

        public async Task RunAsync(CancellationToken ct)
        {
            TcpListener listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            Log.Write("TCP", "Слушаю порт " + port);

            try
            {
                while (true)
                {
                    TcpClient tcp = await listener.AcceptTcpClientAsync(ct);
                    _ = HandleClientAsync(tcp, ct);
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                listener.Stop();

                foreach (ClientConnection connection in connections.Values)
                {
                    connection.Close();
                }
            }
        }

        public void OnPresenceChanged(PresenceDto dto)
        {
            _ = BroadcastAsync(Packet.Create("presence", dto), null);
        }

        public async Task DeliverAsync(MessageDto message)
        {
            Packet packet = Packet.Create("message", message);
            List<Task> tasks = new List<Task>();

            foreach (ClientConnection connection in connections.Values)
            {
                UserDto? user = connection.User;

                if (user == null)
                {
                    continue;
                }

                bool isTarget = message.RecipientId == null || user.Id == message.SenderId || user.Id == message.RecipientId;

                if (isTarget)
                {
                    tasks.Add(connection.SendAsync(packet));
                }
            }

            await Task.WhenAll(tasks);

            string kind = message.RecipientId == null ? "общий чат" : "личное";
            Log.Write("TCP", "Сообщение #" + message.Id + " (" + kind + ") от " + message.SenderName + " доставлено: " + tasks.Count);
        }

        public void DisconnectUser(int userId)
        {
            foreach (ClientConnection connection in connections.Values)
            {
                if (connection.User != null && connection.User.Id == userId)
                {
                    connection.Close();
                }
            }
        }

        public void DisconnectToken(string token)
        {
            foreach (ClientConnection connection in connections.Values)
            {
                if (connection.Token == token)
                {
                    connection.Close();
                }
            }
        }

        private async Task HandleClientAsync(TcpClient tcp, CancellationToken ct)
        {
            long id = Interlocked.Increment(ref lastConnectionId);
            ClientConnection connection = new ClientConnection(id, tcp);
            connections[id] = connection;
            Log.Write("TCP", "Подключился " + connection.Remote);

            try
            {
                bool authenticated = await AuthenticateAsync(connection, ct);

                if (authenticated == false)
                {
                    return;
                }

                while (true)
                {
                    string? json = await FrameIO.ReadFrameAsync(connection.Stream, ct);

                    if (json == null)
                    {
                        break;
                    }

                    await HandlePacketAsync(connection, json);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Log.Write("TCP", "Ошибка соединения " + connection.Remote + ": " + ex.Message);
            }
            finally
            {
                connections.TryRemove(id, out _);
                connection.Close();
                string who = connection.User == null ? connection.Remote : connection.User.UserName;
                Log.Write("TCP", "Отключился " + who);
            }
        }

        private async Task<bool> AuthenticateAsync(ClientConnection connection, CancellationToken ct)
        {
            using CancellationTokenSource authTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            authTimeout.CancelAfter(TimeSpan.FromSeconds(10));

            string? json;
            try
            {
                json = await FrameIO.ReadFrameAsync(connection.Stream, authTimeout.Token);
            }
            catch (OperationCanceledException)
            {
                if (ct.IsCancellationRequested == false)
                {
                    await connection.SendAsync(Packet.Create("auth_error", new ErrorDto { Error = "Таймаут: первый пакет auth не пришёл за 10 секунд" }));
                    Log.Write("TCP", "Таймаут аутентификации " + connection.Remote);
                }

                return false;
            }

            if (json == null)
            {
                return false;
            }

            UserDto? user = null;
            string token = "";

            try
            {
                Packet packet = Packet.Parse(json);

                if (packet.Type == "auth")
                {
                    token = packet.GetData<AuthRequest>().Token;
                    user = await auth.ValidateTokenAsync(token);
                }
            }
            catch (JsonException)
            {
                user = null;
            }
            catch (InvalidDataException)
            {
                user = null;
            }

            if (user == null)
            {
                await connection.SendAsync(Packet.Create("auth_error", new ErrorDto { Error = "Первым должен быть пакет auth с действующим токеном" }));
                Log.Write("TCP", "Отказ в аутентификации " + connection.Remote);
                return false;
            }

            connection.User = user;
            connection.Token = token;

            UserDto authUser = new UserDto();
            authUser.Id = user.Id;
            authUser.UserName = user.UserName;
            authUser.IsOnline = true;
            await connection.SendAsync(Packet.Create("auth_ok", authUser));

            foreach (PresenceDto online in presence.GetOnline())
            {
                await connection.SendAsync(Packet.Create("presence", online));
            }

            Log.Write("TCP", user.UserName + " аутентифицирован (" + connection.Remote + ")");
            return true;
        }

        private async Task HandlePacketAsync(ClientConnection connection, string json)
        {
            try
            {
                Packet packet = Packet.Parse(json);
                UserDto user = connection.User!;

                if (packet.Type == "send")
                {
                    MessageDto saved = await messages.SaveAsync(user, packet.GetData<SendMessageRequest>());
                    await DeliverAsync(saved);
                }
                else if (packet.Type == "typing")
                {
                    await HandleTypingAsync(user, packet.GetData<TypingRequest>());
                }
                else if (packet.Type == "ping")
                {
                    await connection.SendAsync(Packet.Create("pong"));
                }
                else
                {
                    await connection.SendAsync(ErrorPacket("Неизвестный тип пакета: " + packet.Type));
                }
            }
            catch (ApiException ex)
            {
                await connection.SendAsync(ErrorPacket(ex.Message));
            }
            catch (JsonException)
            {
                await connection.SendAsync(ErrorPacket("Некорректный JSON"));
            }
            catch (InvalidDataException ex)
            {
                await connection.SendAsync(ErrorPacket(ex.Message));
            }
            catch (Exception ex)
            {
                Log.Write("TCP", "ОШИБКА: " + ex);
                await connection.SendAsync(ErrorPacket("Внутренняя ошибка сервера"));
            }
        }

        private async Task HandleTypingAsync(UserDto user, TypingRequest request)
        {
            TypingDto dto = new TypingDto();
            dto.UserId = user.Id;
            dto.UserName = user.UserName;
            dto.RecipientId = request.RecipientId;

            Packet packet = Packet.Create("typing", dto);
            List<Task> tasks = new List<Task>();

            foreach (ClientConnection other in connections.Values)
            {
                UserDto? otherUser = other.User;

                if (otherUser == null || otherUser.Id == user.Id)
                {
                    continue;
                }

                if (request.RecipientId == null || otherUser.Id == request.RecipientId)
                {
                    tasks.Add(other.SendAsync(packet));
                }
            }

            await Task.WhenAll(tasks);
        }

        private async Task BroadcastAsync(Packet packet, int? exceptUserId)
        {
            List<Task> tasks = new List<Task>();

            foreach (ClientConnection connection in connections.Values)
            {
                UserDto? user = connection.User;

                if (user == null || user.Id == exceptUserId)
                {
                    continue;
                }

                tasks.Add(connection.SendAsync(packet));
            }

            await Task.WhenAll(tasks);
        }

        private static Packet ErrorPacket(string message)
        {
            ErrorDto error = new ErrorDto();
            error.Error = message;
            return Packet.Create("error", error);
        }
    }
}
