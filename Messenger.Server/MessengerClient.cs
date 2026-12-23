using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Messenger.Shared;

namespace Messenger.Server
{
    public class MessengerServerInfo
    {
        public string Name = "";
        public IPAddress Address = IPAddress.None;
        public int TcpPort;
        public int HttpPort;
    }

    public static class MessengerClient
    {
        private static HttpClient http = new HttpClient();
        private static bool exiting = false;

        public static async Task RunAsync(string? hostArg)
        {
            string host = "";
            int tcpPort = Program.MessengerTcpPort;
            int httpPort = Program.HttpPort;

            if (hostArg != null)
            {
                host = hostArg;
            }
            else
            {
                Console.WriteLine("Ищу серверы мессенджера...");
                List<MessengerServerInfo> servers = await FindServersAsync();

                if (servers.Count == 0)
                {
                    Console.WriteLine("Серверы не найдены. Можно указать адрес: messenger-client <host>");
                    return;
                }

                for (int i = 0; i < servers.Count; i++)
                {
                    Console.WriteLine((i + 1) + ". " + servers[i].Name + " — " + servers[i].Address);
                }

                int choice = 0;
                while (choice < 1 || choice > servers.Count)
                {
                    Console.Write("Выберите номер: ");
                    if (int.TryParse(Console.ReadLine(), out choice) == false)
                    {
                        choice = 0;
                    }
                }

                MessengerServerInfo server = servers[choice - 1];
                host = server.Address.ToString();
                tcpPort = server.TcpPort;
                httpPort = server.HttpPort;
            }

            http.BaseAddress = new Uri("http://" + host + ":" + httpPort + "/");
            http.Timeout = TimeSpan.FromSeconds(10);

            LoginResponse? login = await AuthenticateAsync();
            if (login == null)
            {
                return;
            }

            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);

            TcpClient tcp = new TcpClient();
            try
            {
                await tcp.ConnectAsync(host, tcpPort);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("Не удалось подключиться по TCP: " + ex.Message);
                return;
            }

            NetworkStream stream = tcp.GetStream();

            AuthRequest authRequest = new AuthRequest();
            authRequest.Token = login.Token;
            await FrameIO.WriteFrameAsync(stream, Packet.Create("auth", authRequest).ToJson());

            string? answer = await FrameIO.ReadFrameAsync(stream);
            if (answer == null)
            {
                Console.WriteLine("Сервер закрыл соединение");
                return;
            }

            Packet reply = Packet.Parse(answer);
            if (reply.Type != "auth_ok")
            {
                Console.WriteLine("Аутентификация не пройдена: " + reply.GetData<ErrorDto>().Error);
                return;
            }

            Console.WriteLine("Вы в чате как " + login.User.UserName + " (id " + login.User.Id + ")");
            PrintHelp();

            using UdpClient udp = new UdpClient();
            udp.Connect(host, Program.MessengerUdpPort);

            CancellationTokenSource cts = new CancellationTokenSource();
            Task heartbeat = HeartbeatLoopAsync(udp, login.Token, cts.Token);
            Task receiving = ReceiveLoopAsync(stream);

            try
            {
                await InputLoopAsync(stream);
            }
            catch (IOException)
            {
                Console.WriteLine("Связь с сервером потеряна");
            }

            exiting = true;
            cts.Cancel();
            await heartbeat;

            using HttpResponseMessage? logout = await SendHttpAsync(HttpMethod.Post, "api/auth/logout", null);
            tcp.Close();
            Console.WriteLine("Вы вышли");
        }

        private static void PrintHelp()
        {
            Console.WriteLine("Текст - в общий чат");
            Console.WriteLine("/w <id> <текст> - личное сообщение");
            Console.WriteLine("/users - пользователи и кто в сети");
            Console.WriteLine("/history [id] - последние сообщения (общий чат или диалог)");
            Console.WriteLine("/typing [id] - сообщить, что вы печатаете");
            Console.WriteLine("/ping - проверить связь");
            Console.WriteLine("/logout или пустая строка - выход");
        }

        private static async Task InputLoopAsync(NetworkStream stream)
        {
            while (true)
            {
                string? line = await Task.Run(Console.ReadLine);

                if (string.IsNullOrEmpty(line) || line == "/logout")
                {
                    break;
                }

                if (line == "/users")
                {
                    await ShowUsersAsync();
                }
                else if (line.StartsWith("/history"))
                {
                    await ShowHistoryAsync(line);
                }
                else if (line == "/ping")
                {
                    await FrameIO.WriteFrameAsync(stream, Packet.Create("ping").ToJson());
                }
                else if (line.StartsWith("/typing"))
                {
                    TypingRequest typing = new TypingRequest();
                    string[] typingParts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    int typingId;
                    if (typingParts.Length >= 2 && int.TryParse(typingParts[1], out typingId))
                    {
                        typing.RecipientId = typingId;
                    }
                    await FrameIO.WriteFrameAsync(stream, Packet.Create("typing", typing).ToJson());
                }
                else if (line.StartsWith("/w "))
                {
                    string[] parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
                    int recipientId;

                    if (parts.Length < 3 || int.TryParse(parts[1], out recipientId) == false)
                    {
                        Console.WriteLine("Пишите так: /w <id> <текст>");
                        continue;
                    }

                    SendMessageRequest request = new SendMessageRequest();
                    request.RecipientId = recipientId;
                    request.Text = parts[2];
                    await FrameIO.WriteFrameAsync(stream, Packet.Create("send", request).ToJson());
                }
                else if (line.StartsWith("/"))
                {
                    Console.WriteLine("Неизвестная команда");
                }
                else
                {
                    SendMessageRequest request = new SendMessageRequest();
                    request.Text = line;
                    await FrameIO.WriteFrameAsync(stream, Packet.Create("send", request).ToJson());
                }
            }
        }

        private static async Task ReceiveLoopAsync(NetworkStream stream)
        {
            try
            {
                while (true)
                {
                    string? json = await FrameIO.ReadFrameAsync(stream);

                    if (json == null)
                    {
                        break;
                    }

                    ShowPacket(Packet.Parse(json));
                }
            }
            catch (Exception ex)
            {
                if (exiting == false)
                {
                    Console.WriteLine("Ошибка связи: " + ex.Message);
                }
            }

            if (exiting == false)
            {
                Console.WriteLine("Сервер закрыл соединение");
                Environment.Exit(0);
            }
        }

        private static void ShowPacket(Packet packet)
        {
            if (packet.Type == "message")
            {
                PrintMessage(packet.GetData<MessageDto>());
            }
            else if (packet.Type == "presence")
            {
                PresenceDto presence = packet.GetData<PresenceDto>();
                string status = presence.IsOnline ? "в сети" : "не в сети";
                Console.WriteLine("* " + presence.UserName + " (id " + presence.UserId + ") " + status);
            }
            else if (packet.Type == "typing")
            {
                TypingDto typing = packet.GetData<TypingDto>();
                Console.WriteLine("* " + typing.UserName + " печатает...");
            }
            else if (packet.Type == "error")
            {
                Console.WriteLine("Ошибка: " + packet.GetData<ErrorDto>().Error);
            }
            else if (packet.Type == "pong")
            {
                Console.WriteLine("pong");
            }
        }

        private static void PrintMessage(MessageDto message)
        {
            string who = message.SenderName;
            if (message.RecipientId != null)
            {
                who = who + " -> id " + message.RecipientId + " (лично)";
            }

            Console.WriteLine("#" + message.Id + " [" + message.SentAt.ToLocalTime().ToString("HH:mm") + "] " + who + ": " + message.Text);
        }

        private static async Task ShowUsersAsync()
        {
            using HttpResponseMessage? response = await SendHttpAsync(HttpMethod.Get, "api/users", null);

            if (response == null)
            {
                return;
            }

            if (response.IsSuccessStatusCode == false)
            {
                await ShowHttpErrorAsync(response);
                return;
            }

            List<UserDto>? users = await response.Content.ReadFromJsonAsync<List<UserDto>>(JsonSettings.Options);

            if (users == null)
            {
                return;
            }

            foreach (UserDto user in users)
            {
                string status = user.IsOnline ? "в сети" : "не в сети";
                Console.WriteLine(user.Id + ". " + user.UserName + " — " + status);
            }
        }

        private static async Task ShowHistoryAsync(string line)
        {
            string url = "api/messages?take=20";
            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length >= 2)
            {
                url = url + "&with=" + Uri.EscapeDataString(parts[1]);
            }

            using HttpResponseMessage? response = await SendHttpAsync(HttpMethod.Get, url, null);

            if (response == null)
            {
                return;
            }

            if (response.IsSuccessStatusCode == false)
            {
                await ShowHttpErrorAsync(response);
                return;
            }

            List<MessageDto>? list = await response.Content.ReadFromJsonAsync<List<MessageDto>>(JsonSettings.Options);

            if (list == null || list.Count == 0)
            {
                Console.WriteLine("Сообщений нет");
                return;
            }

            foreach (MessageDto message in list)
            {
                PrintMessage(message);
            }
        }

        private static async Task<LoginResponse?> AuthenticateAsync()
        {
            while (true)
            {
                Console.Write("1 - вход, 2 - регистрация, 0 - выход: ");
                string? choice = Console.ReadLine();

                if (choice == "0")
                {
                    return null;
                }

                if (choice != "1" && choice != "2")
                {
                    continue;
                }

                Console.Write("Логин: ");
                string userName = Console.ReadLine() ?? "";
                Console.Write("Пароль: ");
                string password = Console.ReadLine() ?? "";

                if (choice == "2")
                {
                    RegisterRequest register = new RegisterRequest();
                    register.UserName = userName;
                    register.Password = password;

                    using HttpResponseMessage? registered = await SendHttpAsync(HttpMethod.Post, "api/auth/register", register);

                    if (registered == null)
                    {
                        return null;
                    }

                    if (registered.IsSuccessStatusCode == false)
                    {
                        await ShowHttpErrorAsync(registered);
                        continue;
                    }

                    Console.WriteLine("Зарегистрирован");
                }

                LoginRequest request = new LoginRequest();
                request.UserName = userName;
                request.Password = password;

                using HttpResponseMessage? response = await SendHttpAsync(HttpMethod.Post, "api/auth/login", request);

                if (response == null)
                {
                    return null;
                }

                if (response.IsSuccessStatusCode == false)
                {
                    await ShowHttpErrorAsync(response);
                    continue;
                }

                LoginResponse? result = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonSettings.Options);

                if (result != null)
                {
                    return result;
                }
            }
        }

        private static async Task HeartbeatLoopAsync(UdpClient udp, string token, CancellationToken ct)
        {
            byte[] data = Encoding.UTF8.GetBytes("MINIMSG ALIVE " + token);

            while (ct.IsCancellationRequested == false)
            {
                try
                {
                    await udp.SendAsync(data, data.Length);
                }
                catch (SocketException)
                {
                }

                try
                {
                    await Task.Delay(3000, ct);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private static async Task<List<MessengerServerInfo>> FindServersAsync()
        {
            List<MessengerServerInfo> servers = new List<MessengerServerInfo>();

            using UdpClient udp = new UdpClient();
            udp.EnableBroadcast = true;

            byte[] data = Encoding.UTF8.GetBytes("MINIMSG DISCOVER");
            try
            {
                await udp.SendAsync(data, data.Length, new IPEndPoint(IPAddress.Broadcast, Program.MessengerUdpPort));
            }
            catch (SocketException)
            {
            }

            try
            {
                await udp.SendAsync(data, data.Length, new IPEndPoint(IPAddress.Loopback, Program.MessengerUdpPort));
            }
            catch (SocketException)
            {
            }

            using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

            try
            {
                while (true)
                {
                    UdpReceiveResult r;
                    try
                    {
                        r = await udp.ReceiveAsync(cts.Token);
                    }
                    catch (SocketException)
                    {
                        continue;
                    }

                    string text = Encoding.UTF8.GetString(r.Buffer).Trim();

                    if (text.StartsWith("MINIMSG HERE ") == false)
                    {
                        continue;
                    }

                    string[] parts = text.Substring("MINIMSG HERE ".Length).Split('|');

                    int tcpPort;
                    int httpPort;
                    if (parts.Length < 3 || int.TryParse(parts[parts.Length - 2], out httpPort) == false || int.TryParse(parts[parts.Length - 1], out tcpPort) == false)
                    {
                        continue;
                    }

                    bool alreadyInList = false;
                    foreach (MessengerServerInfo s in servers)
                    {
                        if (s.Address.Equals(r.RemoteEndPoint.Address))
                        {
                            alreadyInList = true;
                        }
                    }

                    if (alreadyInList == false)
                    {
                        MessengerServerInfo info = new MessengerServerInfo();
                        info.Name = parts[0];
                        info.Address = r.RemoteEndPoint.Address;
                        info.TcpPort = tcpPort;
                        info.HttpPort = httpPort;
                        servers.Add(info);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }

            return servers;
        }

        private static async Task<HttpResponseMessage?> SendHttpAsync(HttpMethod method, string url, object? body)
        {
            using HttpRequestMessage request = new HttpRequestMessage(method, url);

            if (body != null)
            {
                request.Content = JsonContent.Create(body, body.GetType(), null, JsonSettings.Options);
            }

            try
            {
                return await http.SendAsync(request);
            }
            catch (HttpRequestException)
            {
                Console.WriteLine("Не удаётся подключиться к HTTP-серверу");
                return null;
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("HTTP-сервер не ответил за 10 секунд");
                return null;
            }
        }

        private static async Task ShowHttpErrorAsync(HttpResponseMessage response)
        {
            string body = "";

            try
            {
                body = await response.Content.ReadAsStringAsync();
            }
            catch (Exception)
            {
            }

            string text = "";

            try
            {
                ErrorDto? error = JsonSerializer.Deserialize<ErrorDto>(body, JsonSettings.Options);
                if (error != null)
                {
                    text = error.Error;
                }
            }
            catch (JsonException)
            {
            }

            if (text == "")
            {
                text = body.Length > 200 ? body.Substring(0, 200) : body;
            }

            if (text == "")
            {
                text = "ошибка без описания";
            }

            Console.WriteLine("Ошибка " + (int)response.StatusCode + ": " + text);
        }
    }
}
