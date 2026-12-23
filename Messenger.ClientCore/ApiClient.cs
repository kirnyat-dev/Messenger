using System.Net.Http.Headers;
using System.Net.Http.Json;
using Messenger.Shared;

namespace Messenger.ClientCore
{
    public class ApiClient
    {
        private HttpClient http = new HttpClient();
        private string baseUrl = "";

        public string? Token { get; private set; }
        public UserDto? CurrentUser { get; private set; }

        public ApiClient()
        {
            http.Timeout = TimeSpan.FromSeconds(10);
        }

        public void SetServer(string host, int httpPort)
        {
            baseUrl = "http://" + host + ":" + httpPort + "/";
        }

        public async Task<UserDto> RegisterAsync(string userName, string password)
        {
            RegisterRequest request = new RegisterRequest();
            request.UserName = userName;
            request.Password = password;

            using HttpResponseMessage response = await SendAsync(HttpMethod.Post, "api/auth/register", request);
            return await ReadAsync<UserDto>(response);
        }

        public async Task<LoginResponse> LoginAsync(string userName, string password)
        {
            LoginRequest request = new LoginRequest();
            request.UserName = userName;
            request.Password = password;

            http.DefaultRequestHeaders.Authorization = null;

            using HttpResponseMessage response = await SendAsync(HttpMethod.Post, "api/auth/login", request);
            LoginResponse result = await ReadAsync<LoginResponse>(response);

            Token = result.Token;
            CurrentUser = result.User;
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result.Token);
            return result;
        }

        public async Task<List<UserDto>> GetUsersAsync()
        {
            using HttpResponseMessage response = await SendAsync(HttpMethod.Get, "api/users", null);
            return await ReadAsync<List<UserDto>>(response);
        }

        public async Task<List<MessageDto>> GetHistoryAsync(int? withUserId, int? beforeId, int take)
        {
            string url = "api/messages?take=" + take;

            if (withUserId != null)
            {
                url = url + "&with=" + withUserId.Value;
            }

            if (beforeId != null)
            {
                url = url + "&before=" + beforeId.Value;
            }

            using HttpResponseMessage response = await SendAsync(HttpMethod.Get, url, null);
            return await ReadAsync<List<MessageDto>>(response);
        }

        public async Task LogoutAsync()
        {
            if (Token == null)
            {
                return;
            }

            using HttpResponseMessage response = await SendAsync(HttpMethod.Post, "api/auth/logout", null);

            Token = null;
            CurrentUser = null;
            http.DefaultRequestHeaders.Authorization = null;
        }

        private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body)
        {
            using HttpRequestMessage request = new HttpRequestMessage(method, baseUrl + path);

            if (body != null)
            {
                request.Content = JsonContent.Create(body, body.GetType(), null, JsonSettings.Options);
            }

            HttpResponseMessage response;
            try
            {
                response = await http.SendAsync(request);
            }
            catch (HttpRequestException)
            {
                throw new ApiError("Сервер недоступен");
            }
            catch (TaskCanceledException)
            {
                throw new ApiError("Сервер не ответил вовремя");
            }
            catch (InvalidOperationException)
            {
                throw new ApiError("Неверный адрес сервера");
            }

            if (response.IsSuccessStatusCode == false)
            {
                int code = (int)response.StatusCode;
                string text = await ReadErrorAsync(response);
                response.Dispose();
                throw new ApiError(text, code);
            }

            return response;
        }

        private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
        {
            try
            {
                ErrorDto? error = await response.Content.ReadFromJsonAsync<ErrorDto>(JsonSettings.Options);
                if (error != null && error.Error != "")
                {
                    return error.Error;
                }
            }
            catch (Exception)
            {
            }

            return "Ошибка сервера (код " + (int)response.StatusCode + ")";
        }

        private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        {
            try
            {
                T? result = await response.Content.ReadFromJsonAsync<T>(JsonSettings.Options);

                if (result != null)
                {
                    return result;
                }
            }
            catch (Exception)
            {
            }

            throw new ApiError("Сервер вернул неверный ответ");
        }
    }
}
