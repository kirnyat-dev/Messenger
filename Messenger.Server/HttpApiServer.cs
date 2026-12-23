using System.Net;
using System.Text.Json;
using Messenger.Server.Services;
using Messenger.Shared;

namespace Messenger.Server
{
    public class HttpApiServer
    {
        private AuthService auth;
        private UserService users;
        private MessageService messages;
        private PresenceService presence;
        private TcpChatServer? tcp;
        private string serverName;

        public HttpApiServer(string serverName, AuthService auth, UserService users, MessageService messages, PresenceService presence, TcpChatServer? tcp)
        {
            this.serverName = serverName;
            this.auth = auth;
            this.users = users;
            this.messages = messages;
            this.presence = presence;
            this.tcp = tcp;
        }

        public async Task RunAsync(string prefix, CancellationToken ct)
        {
            HttpListener listener = new HttpListener();
            listener.Prefixes.Add(prefix);

            try
            {
                listener.Start();
            }
            catch (HttpListenerException ex)
            {
                throw new InvalidOperationException("HTTP-сервер не запустился: " + ex.Message
                    + ". Для адреса http://+:" + Program.HttpPort + "/ нужны права администратора или команда: netsh http add urlacl url=http://+:" + Program.HttpPort + "/ user=Все");
            }

            Log.Write("HTTP", "Слушаю " + prefix);

            try
            {
                while (true)
                {
                    HttpListenerContext ctx = await listener.GetContextAsync().WaitAsync(ct);
                    _ = Task.Run(() => HandleAsync(ctx));
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                listener.Close();
            }
        }

        private async Task HandleAsync(HttpListenerContext ctx)
        {
            HttpListenerRequest req = ctx.Request;
            HttpListenerResponse res = ctx.Response;

            try
            {
                await RouteAsync(req, res);
            }
            catch (JsonException)
            {
                await SendErrorAsync(res, 400, "Некорректный JSON в теле запроса");
            }
            catch (ApiException ex)
            {
                await SendErrorAsync(res, ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                Log.Write("HTTP", "ОШИБКА: " + ex);
                await SendErrorAsync(res, 500, "Внутренняя ошибка сервера");
            }
            finally
            {
                Log.Write("HTTP", req.HttpMethod + " " + req.Url!.AbsolutePath + " -> " + res.StatusCode);

                try
                {
                    res.Close();
                }
                catch (Exception)
                {
                }
            }
        }

        private async Task RouteAsync(HttpListenerRequest req, HttpListenerResponse res)
        {
            string method = req.HttpMethod;
            string path = req.Url!.AbsolutePath;

            if (path.Length > 1)
            {
                path = path.TrimEnd('/');
            }

            if (path == "/api/health")
            {
                if (method != "GET")
                {
                    await SendErrorAsync(res, 405, "Метод не поддерживается");
                    return;
                }

                HealthDto health = new HealthDto();
                health.Name = serverName;
                health.HttpPort = Program.HttpPort;
                health.TcpPort = Program.MessengerTcpPort;
                health.UdpPort = Program.MessengerUdpPort;
                await SendJsonAsync(res, 200, health);
            }
            else if (path == "/api/auth/register")
            {
                if (method != "POST")
                {
                    await SendErrorAsync(res, 405, "Метод не поддерживается");
                    return;
                }

                await RegisterAsync(req, res);
            }
            else if (path == "/api/auth/login")
            {
                if (method != "POST")
                {
                    await SendErrorAsync(res, 405, "Метод не поддерживается");
                    return;
                }

                await LoginAsync(req, res);
            }
            else if (path == "/api/auth/logout")
            {
                if (method != "POST")
                {
                    await SendErrorAsync(res, 405, "Метод не поддерживается");
                    return;
                }

                await LogoutAsync(req, res);
            }
            else if (path == "/api/users")
            {
                if (method != "GET")
                {
                    await SendErrorAsync(res, 405, "Метод не поддерживается");
                    return;
                }

                await GetUsersAsync(req, res);
            }
            else if (path.StartsWith("/api/users/"))
            {
                string idText = path.Substring("/api/users/".Length);
                await UserByIdAsync(req, res, method, idText);
            }
            else if (path == "/api/messages")
            {
                if (method == "GET")
                {
                    await GetMessagesAsync(req, res);
                }
                else if (method == "POST")
                {
                    await SendMessageAsync(req, res);
                }
                else
                {
                    await SendErrorAsync(res, 405, "Метод не поддерживается");
                }
            }
            else
            {
                await SendErrorAsync(res, 404, "Путь не найден: " + path);
            }
        }

        private async Task RegisterAsync(HttpListenerRequest req, HttpListenerResponse res)
        {
            RegisterRequest? body = await JsonSerializer.DeserializeAsync<RegisterRequest>(req.InputStream, JsonSettings.Options);

            if (body == null)
            {
                await SendErrorAsync(res, 400, "Пустое тело запроса");
                return;
            }

            UserDto user = await auth.RegisterAsync(body);

            res.AddHeader("Location", "/api/users/" + user.Id);
            await SendJsonAsync(res, 201, user);
        }

        private async Task LoginAsync(HttpListenerRequest req, HttpListenerResponse res)
        {
            LoginRequest? body = await JsonSerializer.DeserializeAsync<LoginRequest>(req.InputStream, JsonSettings.Options);

            if (body == null)
            {
                await SendErrorAsync(res, 400, "Пустое тело запроса");
                return;
            }

            LoginResponse response = await auth.LoginAsync(body);
            await SendJsonAsync(res, 200, response);
        }

        private async Task LogoutAsync(HttpListenerRequest req, HttpListenerResponse res)
        {
            string? token = GetToken(req);
            UserDto? me = null;

            if (token != null)
            {
                me = await auth.ValidateTokenAsync(token);
            }

            if (token == null || me == null)
            {
                await SendErrorAsync(res, 401, "Требуется вход: заголовок Authorization: Bearer <токен>");
                return;
            }

            await auth.LogoutAsync(token);
            tcp?.DisconnectToken(token);
            await presence.SetOfflineAsync(me.Id);
            res.StatusCode = 204;
        }

        private async Task GetUsersAsync(HttpListenerRequest req, HttpListenerResponse res)
        {
            UserDto? me = await GetCurrentUserAsync(req);

            if (me == null)
            {
                await SendErrorAsync(res, 401, "Требуется вход: заголовок Authorization: Bearer <токен>");
                return;
            }

            string? search = req.QueryString["search"];
            List<UserDto> list = await users.GetAllAsync(search);

            foreach (UserDto user in list)
            {
                user.IsOnline = presence.IsOnline(user.Id);
            }

            await SendJsonAsync(res, 200, list);
        }

        private async Task UserByIdAsync(HttpListenerRequest req, HttpListenerResponse res, string method, string idText)
        {
            UserDto? me = await GetCurrentUserAsync(req);

            if (me == null)
            {
                await SendErrorAsync(res, 401, "Требуется вход: заголовок Authorization: Bearer <токен>");
                return;
            }

            int id;
            if (int.TryParse(idText, out id) == false)
            {
                await SendErrorAsync(res, 400, "Идентификатор должен быть числом");
                return;
            }

            if (method == "GET")
            {
                UserDto? user = await users.GetByIdAsync(id);

                if (user == null)
                {
                    await SendErrorAsync(res, 404, "Пользователь не найден");
                    return;
                }

                user.IsOnline = presence.IsOnline(user.Id);
                await SendJsonAsync(res, 200, user);
            }
            else if (method == "DELETE")
            {
                if (id != me.Id)
                {
                    await SendErrorAsync(res, 403, "Удалить можно только себя");
                    return;
                }

                await users.RemoveAsync(me.Id);
                auth.ForgetUser(me.Id);
                tcp?.DisconnectUser(me.Id);
                await presence.SetOfflineAsync(me.Id);
                res.StatusCode = 204;
            }
            else
            {
                await SendErrorAsync(res, 405, "Метод не поддерживается");
            }
        }

        private async Task SendMessageAsync(HttpListenerRequest req, HttpListenerResponse res)
        {
            UserDto? me = await GetCurrentUserAsync(req);

            if (me == null)
            {
                await SendErrorAsync(res, 401, "Требуется вход: заголовок Authorization: Bearer <токен>");
                return;
            }

            SendMessageRequest? body = await JsonSerializer.DeserializeAsync<SendMessageRequest>(req.InputStream, JsonSettings.Options);

            if (body == null)
            {
                await SendErrorAsync(res, 400, "Пустое тело запроса");
                return;
            }

            MessageDto message = await messages.SaveAsync(me, body);

            if (tcp != null)
            {
                await tcp.DeliverAsync(message);
            }

            await SendJsonAsync(res, 201, message);
        }

        private async Task GetMessagesAsync(HttpListenerRequest req, HttpListenerResponse res)
        {
            UserDto? me = await GetCurrentUserAsync(req);

            if (me == null)
            {
                await SendErrorAsync(res, 401, "Требуется вход: заголовок Authorization: Bearer <токен>");
                return;
            }

            int take = 50;
            string? takeText = req.QueryString["take"];

            if (takeText != null && (int.TryParse(takeText, out take) == false || take < 1))
            {
                await SendErrorAsync(res, 400, "Параметр take должен быть положительным числом");
                return;
            }

            if (take > 100)
            {
                take = 100;
            }

            string? search = req.QueryString["search"];

            if (string.IsNullOrEmpty(search) == false)
            {
                await SendJsonAsync(res, 200, await messages.SearchAsync(me.Id, search, take));
                return;
            }

            int? withUserId = null;
            string? withText = req.QueryString["with"];

            if (withText != null)
            {
                int value;
                if (int.TryParse(withText, out value) == false)
                {
                    await SendErrorAsync(res, 400, "Параметр with должен быть числом");
                    return;
                }
                withUserId = value;
            }

            int? beforeId = null;
            string? beforeText = req.QueryString["before"];

            if (beforeText != null)
            {
                int value;
                if (int.TryParse(beforeText, out value) == false)
                {
                    await SendErrorAsync(res, 400, "Параметр before должен быть числом");
                    return;
                }
                beforeId = value;
            }

            await SendJsonAsync(res, 200, await messages.GetHistoryAsync(me, withUserId, beforeId, take));
        }

        private static string? GetToken(HttpListenerRequest req)
        {
            string? header = req.Headers["Authorization"];

            if (header == null || header.StartsWith("Bearer ") == false)
            {
                return null;
            }

            return header.Substring("Bearer ".Length).Trim();
        }

        private async Task<UserDto?> GetCurrentUserAsync(HttpListenerRequest req)
        {
            string? token = GetToken(req);

            if (token == null)
            {
                return null;
            }

            return await auth.ValidateTokenAsync(token);
        }

        private static async Task SendErrorAsync(HttpListenerResponse res, int status, string message)
        {
            try
            {
                ErrorDto error = new ErrorDto();
                error.Error = message;
                await SendJsonAsync(res, status, error);
            }
            catch (Exception)
            {
            }
        }

        private static async Task SendJsonAsync(HttpListenerResponse res, int status, object data)
        {
            byte[] body = JsonSerializer.SerializeToUtf8Bytes(data, JsonSettings.Options);

            res.StatusCode = status;
            res.ContentType = "application/json; charset=utf-8";
            res.ContentLength64 = body.Length;
            await res.OutputStream.WriteAsync(body, 0, body.Length);
        }
    }
}
