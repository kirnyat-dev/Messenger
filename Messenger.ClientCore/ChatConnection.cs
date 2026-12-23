using System.Net.Sockets;
using System.Text.Json;
using Messenger.Shared;

namespace Messenger.ClientCore
{
    public class ChatConnection
    {
        private class Link
        {
            public TcpClient Tcp = new TcpClient();
            public NetworkStream? Stream;
            public CancellationTokenSource Cts = new CancellationTokenSource();
            public SemaphoreSlim WriteLock = new SemaphoreSlim(1, 1);
            public bool Closed;
            public DateTime LastReceived = DateTime.UtcNow;
        }

        private Link? link;

        public event Action<MessageDto>? MessageReceived;
        public event Action<PresenceDto>? PresenceChanged;
        public event Action<TypingDto>? TypingReceived;
        public event Action<string>? ErrorReceived;
        public event Action<Exception?>? Disconnected;

        public bool IsConnected
        {
            get
            {
                Link? current = link;
                return current != null && current.Closed == false;
            }
        }

        public async Task<UserDto> ConnectAsync(string host, int port, string token)
        {
            Close();

            Link newLink = new Link();

            try
            {
                using CancellationTokenSource connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await newLink.Tcp.ConnectAsync(host, port, connectTimeout.Token);
                newLink.Stream = newLink.Tcp.GetStream();

                AuthRequest auth = new AuthRequest();
                auth.Token = token;

                using CancellationTokenSource authTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await FrameIO.WriteFrameAsync(newLink.Stream, Packet.Create("auth", auth).ToJson(), authTimeout.Token);
                string? answer = await FrameIO.ReadFrameAsync(newLink.Stream, authTimeout.Token);

                if (answer == null)
                {
                    throw new ApiError("Сервер закрыл соединение");
                }

                Packet reply = Packet.Parse(answer);

                if (reply.Type != "auth_ok")
                {
                    ErrorDto error = reply.GetData<ErrorDto>();
                    throw new ApiError(error.Error, 401);
                }

                UserDto user = reply.GetData<UserDto>();

                newLink.LastReceived = DateTime.UtcNow;
                link = newLink;

                _ = Task.Run(() => ReadLoopAsync(newLink));
                _ = Task.Run(() => PingLoopAsync(newLink));

                return user;
            }
            catch (ApiError)
            {
                CloseLink(newLink);
                throw;
            }
            catch (OperationCanceledException)
            {
                CloseLink(newLink);
                throw new ApiError("Сервер не отвечает");
            }
            catch (Exception)
            {
                CloseLink(newLink);
                throw new ApiError("Не удалось подключиться к серверу");
            }
        }

        public async Task SendMessageAsync(int? recipientId, string text)
        {
            SendMessageRequest request = new SendMessageRequest();
            request.RecipientId = recipientId;
            request.Text = text;

            await SendPacketAsync(Packet.Create("send", request));
        }

        public async Task SendTypingAsync(int? recipientId)
        {
            TypingRequest request = new TypingRequest();
            request.RecipientId = recipientId;

            try
            {
                await SendPacketAsync(Packet.Create("typing", request));
            }
            catch (ApiError)
            {
            }
        }

        public void Close()
        {
            Link? current = link;
            link = null;

            if (current != null)
            {
                current.Closed = true;
                CloseLink(current);
            }
        }

        private async Task SendPacketAsync(Packet packet)
        {
            Link? current = link;

            if (current == null || current.Closed || current.Stream == null)
            {
                throw new ApiError("Нет соединения с сервером");
            }

            await SendOnLinkAsync(current, packet);
        }

        private async Task SendOnLinkAsync(Link current, Packet packet)
        {
            using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            try
            {
                await current.WriteLock.WaitAsync(timeout.Token);

                try
                {
                    await FrameIO.WriteFrameAsync(current.Stream!, packet.ToJson(), timeout.Token);
                }
                finally
                {
                    current.WriteLock.Release();
                }
            }
            catch (Exception ex)
            {
                Fail(current, ex);
                throw new ApiError("Нет связи с сервером");
            }
        }

        private async Task ReadLoopAsync(Link current)
        {
            Exception? error = null;

            try
            {
                while (true)
                {
                    string? json = await FrameIO.ReadFrameAsync(current.Stream!, current.Cts.Token);

                    if (json == null)
                    {
                        break;
                    }

                    current.LastReceived = DateTime.UtcNow;
                    HandleJson(json);
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }

            Fail(current, error);
        }

        private async Task PingLoopAsync(Link current)
        {
            while (current.Closed == false)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(15), current.Cts.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                if (current.Closed)
                {
                    return;
                }

                if (DateTime.UtcNow - current.LastReceived > TimeSpan.FromSeconds(45))
                {
                    Fail(current, new IOException("Сервер не отвечает"));
                    return;
                }

                try
                {
                    await SendOnLinkAsync(current, Packet.Create("ping"));
                }
                catch (ApiError)
                {
                    return;
                }
            }
        }

        private void HandleJson(string json)
        {
            try
            {
                Packet packet = Packet.Parse(json);

                if (packet.Type == "message")
                {
                    Raise(MessageReceived, packet.GetData<MessageDto>());
                }
                else if (packet.Type == "presence")
                {
                    Raise(PresenceChanged, packet.GetData<PresenceDto>());
                }
                else if (packet.Type == "typing")
                {
                    Raise(TypingReceived, packet.GetData<TypingDto>());
                }
                else if (packet.Type == "error")
                {
                    Raise(ErrorReceived, packet.GetData<ErrorDto>().Error);
                }
            }
            catch (JsonException)
            {
            }
            catch (InvalidDataException)
            {
            }
        }

        private static void Raise<T>(Action<T>? handler, T value)
        {
            if (handler == null)
            {
                return;
            }

            try
            {
                handler(value);
            }
            catch (Exception)
            {
            }
        }

        private void Fail(Link current, Exception? error)
        {
            if (current.Closed)
            {
                return;
            }

            current.Closed = true;
            CloseLink(current);

            Action<Exception?>? handler = Disconnected;
            if (handler != null)
            {
                try
                {
                    handler(error);
                }
                catch (Exception)
                {
                }
            }
        }

        private static void CloseLink(Link current)
        {
            try
            {
                current.Cts.Cancel();
                current.Tcp.Close();
            }
            catch (Exception)
            {
            }
        }
    }
}
