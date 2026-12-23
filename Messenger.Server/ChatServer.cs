using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Messenger.Shared;

namespace Messenger.Server
{
    public class Connection
    {
        public string Name = "";
        public TcpClient Tcp;
        public NetworkStream Stream;

        private SemaphoreSlim writeLock = new SemaphoreSlim(1, 1);

        public Connection(TcpClient tcp)
        {
            Tcp = tcp;
            Stream = tcp.GetStream();
        }

        public async Task SendAsync(string text)
        {
            await writeLock.WaitAsync();
            try
            {
                await FrameIO.WriteFrameAsync(Stream, text);
            }
            finally
            {
                writeLock.Release();
            }
        }
    }

    public static class ChatServer
    {
        private static ConcurrentDictionary<string, Connection> clients = new ConcurrentDictionary<string, Connection>();

        public static async Task RunAsync()
        {
            TcpListener listener = new TcpListener(IPAddress.Any, Program.Port);
            listener.Start();
            Console.WriteLine("Сервер чата запущен на порту " + Program.Port);

            while (true)
            {
                TcpClient tcp = await listener.AcceptTcpClientAsync();
                _ = HandleClientAsync(tcp);
            }
        }

        private static async Task HandleClientAsync(TcpClient tcp)
        {
            string who = tcp.Client.RemoteEndPoint?.ToString() ?? "неизвестно";
            Console.WriteLine("Подключился: " + who);

            Connection connection = new Connection(tcp);
            bool added = false;

            try
            {
                string? name = await FrameIO.ReadFrameAsync(connection.Stream);
                if (name == null)
                {
                    return;
                }

                name = name.Trim();
                if (name == "")
                {
                    await connection.SendAsync("Ошибка: пустое имя");
                    return;
                }

                connection.Name = name;

                if (clients.TryAdd(name, connection) == false)
                {
                    await connection.SendAsync("Ошибка: имя '" + name + "' уже занято");
                    return;
                }

                added = true;
                Console.WriteLine(who + " вошёл как " + name);
                await connection.SendAsync("Добро пожаловать, " + name + "! В чате: " + string.Join(", ", clients.Keys));
                await BroadcastAsync("*** " + name + " вошёл в чат", name);

                while (true)
                {
                    CancellationTokenSource timeout = new CancellationTokenSource();
                    timeout.CancelAfter(TimeSpan.FromMinutes(2));

                    string? text;
                    try
                    {
                        text = await FrameIO.ReadFrameAsync(connection.Stream, timeout.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        Console.WriteLine(name + " отключён за бездействие");
                        await connection.SendAsync("Вы отключены: 2 минуты бездействия");
                        break;
                    }
                    finally
                    {
                        timeout.Dispose();
                    }

                    if (text == null)
                    {
                        break;
                    }

                    if (text == "/list")
                    {
                        await connection.SendAsync("Участники: " + string.Join(", ", clients.Keys));
                    }
                    else if (text.StartsWith("/w "))
                    {
                        await SendPrivateAsync(connection, text);
                    }
                    else
                    {
                        Console.WriteLine(name + ": " + text);
                        await BroadcastAsync(name + ": " + text, name);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Ошибка с " + who + ": " + ex.Message);
            }
            finally
            {
                tcp.Close();

                if (added)
                {
                    clients.TryRemove(connection.Name, out _);
                    Console.WriteLine(connection.Name + " вышел");
                    await BroadcastAsync("*** " + connection.Name + " вышел из чата", connection.Name);
                }

                Console.WriteLine("Отключился: " + who);
            }
        }

        private static async Task SendPrivateAsync(Connection from, string text)
        {
            string[] parts = text.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length < 3)
            {
                await from.SendAsync("Ошибка: пишите так: /w Имя текст");
                return;
            }

            string targetName = parts[1];
            string message = parts[2];

            Connection? target;
            if (clients.TryGetValue(targetName, out target) == false)
            {
                await from.SendAsync("Ошибка: участника '" + targetName + "' нет в чате");
                return;
            }

            try
            {
                await target.SendAsync("[лично] " + from.Name + ": " + message);
                await from.SendAsync("[лично -> " + targetName + "] " + message);
            }
            catch (Exception)
            {
                await from.SendAsync("Ошибка: не удалось доставить сообщение");
            }
        }

        private static async Task BroadcastAsync(string text, string exceptName)
        {
            foreach (Connection other in clients.Values)
            {
                if (other.Name == exceptName)
                {
                    continue;
                }

                try
                {
                    await other.SendAsync(text);
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
