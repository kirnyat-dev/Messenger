using Messenger.Server.Data;
using Messenger.Server.Services;

namespace Messenger.Server
{
    public static class MessengerServer
    {
        public static async Task RunAsync(string serverName, string httpPrefix, bool httpOnly, CancellationToken ct)
        {
            try
            {
                await DbFactory.MigrateAsync();

                string connectionString = DbFactory.ConnectionString;
                UserService users = new UserService(connectionString);
                AuthService auth = new AuthService(connectionString, users);
                MessageService messages = new MessageService(connectionString);
                PresenceService presence = new PresenceService(connectionString);

                using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
                List<Task> tasks = new List<Task>();

                if (httpOnly)
                {
                    HttpApiServer http = new HttpApiServer(serverName, auth, users, messages, presence, null);
                    tasks.Add(http.RunAsync(httpPrefix, stop.Token));
                }
                else
                {
                    TcpChatServer tcp = new TcpChatServer(auth, messages, presence, Program.MessengerTcpPort);
                    presence.Changed += tcp.OnPresenceChanged;

                    HttpApiServer http = new HttpApiServer(serverName, auth, users, messages, presence, tcp);
                    UdpServer udp = new UdpServer(auth, presence, serverName, Program.MessengerUdpPort, Program.MessengerTcpPort, Program.HttpPort);

                    tasks.Add(http.RunAsync(httpPrefix, stop.Token));
                    tasks.Add(tcp.RunAsync(stop.Token));
                    tasks.Add(udp.RunAsync(stop.Token));
                    tasks.Add(presence.RunAsync(stop.Token));
                }

                Log.Write("СЕРВЕР", "Запущен. Ctrl+C - остановка");

                Task finished = await Task.WhenAny(tasks);

                if (ct.IsCancellationRequested)
                {
                    Log.Write("СЕРВЕР", "Останавливаюсь...");
                }
                else
                {
                    Log.Write("СЕРВЕР", "Один из каналов остановился, останавливаю всё");
                }

                stop.Cancel();

                try
                {
                    await Task.WhenAll(tasks);
                }
                catch (OperationCanceledException)
                {
                }
            }
            catch (Exception ex)
            {
                Log.Write("СЕРВЕР", "Ошибка: " + ex.Message);
            }

            Log.Write("СЕРВЕР", "Остановлен");
        }
    }
}
