using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Messenger.Shared;

namespace Messenger.Server
{
    public static class HttpConsoleClient
    {
        private static HttpClient http = new HttpClient();
        private static UserDto? currentUser = null;

        public static async Task RunAsync(string host)
        {
            http.BaseAddress = new Uri("http://" + host + ":" + Program.HttpPort + "/");
            http.Timeout = TimeSpan.FromSeconds(10);

            while (true)
            {
                Console.WriteLine();
                if (currentUser == null)
                {
                    Console.WriteLine("Вы не вошли");
                }
                else
                {
                    Console.WriteLine("Вы вошли как " + currentUser.UserName + " (id " + currentUser.Id + ")");
                }

                Console.WriteLine("1 - регистрация");
                Console.WriteLine("2 - вход");
                Console.WriteLine("3 - список пользователей");
                Console.WriteLine("4 - пользователь по id");
                Console.WriteLine("5 - удалить себя");
                Console.WriteLine("6 - отправить сообщение");
                Console.WriteLine("7 - последние сообщения");
                Console.WriteLine("8 - выйти из аккаунта (logout)");
                Console.WriteLine("0 - выход");
                Console.Write("> ");

                string? choice = Console.ReadLine();

                if (choice == "0")
                {
                    break;
                }

                try
                {
                    if (choice == "1")
                    {
                        await RegisterAsync();
                    }
                    else if (choice == "2")
                    {
                        await LoginAsync();
                    }
                    else if (choice == "3")
                    {
                        await ShowUsersAsync();
                    }
                    else if (choice == "4")
                    {
                        await ShowUserByIdAsync();
                    }
                    else if (choice == "5")
                    {
                        await DeleteMyselfAsync();
                    }
                    else if (choice == "6")
                    {
                        await SendMessageAsync();
                    }
                    else if (choice == "7")
                    {
                        await ShowMessagesAsync();
                    }
                    else if (choice == "8")
                    {
                        await LogoutAsync();
                    }
                    else
                    {
                        Console.WriteLine("Нет такого пункта меню");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Неожиданная ошибка: " + ex.Message);
                }
            }
        }

        private static async Task RegisterAsync()
        {
            RegisterRequest request = new RegisterRequest();
            Console.Write("Логин: ");
            request.UserName = Console.ReadLine() ?? "";
            Console.Write("Пароль: ");
            request.Password = Console.ReadLine() ?? "";

            using HttpResponseMessage? response = await SendAsync(HttpMethod.Post, "api/auth/register", request);

            if (response == null)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.Created)
            {
                UserDto? user = await response.Content.ReadFromJsonAsync<UserDto>(JsonSettings.Options);
                Console.WriteLine("Зарегистрирован: " + user?.UserName + " (id " + user?.Id + ")");
            }
            else
            {
                await ShowErrorAsync(response);
            }
        }

        private static async Task LoginAsync()
        {
            LoginRequest request = new LoginRequest();
            Console.Write("Логин: ");
            request.UserName = Console.ReadLine() ?? "";
            Console.Write("Пароль: ");
            request.Password = Console.ReadLine() ?? "";

            using HttpResponseMessage? response = await SendAsync(HttpMethod.Post, "api/auth/login", request);

            if (response == null)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.OK)
            {
                LoginResponse? result = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonSettings.Options);

                if (result == null)
                {
                    Console.WriteLine("Сервер вернул пустой ответ");
                    return;
                }

                http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result.Token);
                currentUser = result.User;
                Console.WriteLine("Вход выполнен");
            }
            else
            {
                await ShowErrorAsync(response);
            }
        }

        private static async Task ShowUsersAsync()
        {
            Console.Write("Фильтр по имени (Enter - все): ");
            string search = Console.ReadLine() ?? "";

            string url = "api/users";
            if (search != "")
            {
                url = url + "?search=" + Uri.EscapeDataString(search);
            }

            using HttpResponseMessage? response = await SendAsync(HttpMethod.Get, url, null);

            if (response == null)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.OK)
            {
                List<UserDto>? users = await response.Content.ReadFromJsonAsync<List<UserDto>>(JsonSettings.Options);

                if (users == null || users.Count == 0)
                {
                    Console.WriteLine("Пользователей нет");
                    return;
                }

                foreach (UserDto user in users)
                {
                    Console.WriteLine(user.Id + ". " + user.UserName + (user.IsOnline ? " (в сети)" : ""));
                }
            }
            else
            {
                await ShowErrorAsync(response);
            }
        }

        private static async Task ShowUserByIdAsync()
        {
            Console.Write("id: ");
            string idText = Console.ReadLine() ?? "";

            using HttpResponseMessage? response = await SendAsync(HttpMethod.Get, "api/users/" + Uri.EscapeDataString(idText), null);

            if (response == null)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.OK)
            {
                UserDto? user = await response.Content.ReadFromJsonAsync<UserDto>(JsonSettings.Options);
                Console.WriteLine(user?.Id + ". " + user?.UserName);
            }
            else
            {
                await ShowErrorAsync(response);
            }
        }

        private static async Task DeleteMyselfAsync()
        {
            if (currentUser == null)
            {
                Console.WriteLine("Сначала войдите");
                return;
            }

            using HttpResponseMessage? response = await SendAsync(HttpMethod.Delete, "api/users/" + currentUser.Id, null);

            if (response == null)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                http.DefaultRequestHeaders.Authorization = null;
                currentUser = null;
                Console.WriteLine("Аккаунт удалён");
            }
            else
            {
                await ShowErrorAsync(response);
            }
        }

        private static async Task SendMessageAsync()
        {
            SendMessageRequest request = new SendMessageRequest();

            Console.Write("id получателя (Enter - в общий чат): ");
            string recipientText = Console.ReadLine() ?? "";
            if (recipientText != "")
            {
                int recipientId;
                if (int.TryParse(recipientText, out recipientId) == false)
                {
                    Console.WriteLine("Нужно число");
                    return;
                }
                request.RecipientId = recipientId;
            }

            Console.Write("Текст: ");
            request.Text = Console.ReadLine() ?? "";

            using HttpResponseMessage? response = await SendAsync(HttpMethod.Post, "api/messages", request);

            if (response == null)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.Created)
            {
                Console.WriteLine("Отправлено");
            }
            else
            {
                await ShowErrorAsync(response);
            }
        }

        private static async Task ShowMessagesAsync()
        {
            Console.Write("id собеседника (Enter - общий чат): ");
            string withText = Console.ReadLine() ?? "";

            string url = "api/messages?take=20";
            if (withText != "")
            {
                url = url + "&with=" + Uri.EscapeDataString(withText);
            }

            using HttpResponseMessage? response = await SendAsync(HttpMethod.Get, url, null);

            if (response == null)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.OK)
            {
                List<MessageDto>? list = await response.Content.ReadFromJsonAsync<List<MessageDto>>(JsonSettings.Options);

                if (list == null || list.Count == 0)
                {
                    Console.WriteLine("Сообщений нет");
                    return;
                }

                foreach (MessageDto message in list)
                {
                    string who = message.SenderName;
                    if (message.RecipientId != null)
                    {
                        who = who + " -> id " + message.RecipientId;
                    }

                    Console.WriteLine("[" + message.SentAt.ToLocalTime().ToString("dd.MM HH:mm") + "] " + who + ": " + message.Text);
                }
            }
            else
            {
                await ShowErrorAsync(response);
            }
        }

        private static async Task LogoutAsync()
        {
            if (currentUser == null)
            {
                Console.WriteLine("Вы не вошли");
                return;
            }

            using HttpResponseMessage? response = await SendAsync(HttpMethod.Post, "api/auth/logout", null);

            if (response == null)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                http.DefaultRequestHeaders.Authorization = null;
                currentUser = null;
                Console.WriteLine("Вы вышли");
            }
            else
            {
                await ShowErrorAsync(response);
            }
        }

        private static async Task<HttpResponseMessage?> SendAsync(HttpMethod method, string url, object? body)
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
                Console.WriteLine("Не удаётся подключиться к серверу. Он запущен?");
                return null;
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("Сервер не ответил за 10 секунд");
                return null;
            }
        }

        private static async Task ShowErrorAsync(HttpResponseMessage response)
        {
            string text = "";

            try
            {
                ErrorDto? error = await response.Content.ReadFromJsonAsync<ErrorDto>(JsonSettings.Options);
                if (error != null)
                {
                    text = error.Error;
                }
            }
            catch (Exception)
            {
            }

            if (text == "")
            {
                text = "ошибка без описания";
            }

            Console.WriteLine("Ошибка " + (int)response.StatusCode + ": " + text);
        }
    }
}
